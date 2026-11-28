using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using XiuXian.Combat;
using XiuXian.Core;
using XiuXian.Data;

/// <summary>
/// 数值平衡模拟器（Editor 窗口）
/// 菜单：修仙工具 / 数值平衡模拟器
/// 读 角色表 / 技能表 / 装备表 / 角色表_Player，算“各等级 vs 各怪”的击杀刀数、耗时、可扛刀数，
/// 并给出偏肉 / 偏危险 / 刮痧的标记与调参建议。所有数值只读 CSV，不在代码里写死。
/// </summary>
public class BalanceSimulatorWindow : EditorWindow
{
    class SkillRow
    {
        public int id;
        public string name;
        public string cls;
        public float multiplier;
        public string damageType;
        public string effectType;
        public string element;
        public float cooldown;
    }

    class EquipTier
    {
        public string grade;
        public float atk, def, hp;
    }

    // ---- 玩家侧参数 ----
    int classIndex;              // 0剑修 1医师 2法师
    int playerLevel = 5;         // 1..9
    int skillLevel = 1;          // 1..10
    int equipTierIndex;          // 0..N
    bool useBestDamageSkill = true;

    float baseHp = 100f, baseAtk = 10f, baseDef = 5f;

    List<SkillRow> skills = new List<SkillRow>();
    List<EquipTier> tiers = new List<EquipTier>();
    List<CharacterRow> monsters = new List<CharacterRow>();

    Vector2 scroll;
    string[] classNames = { "剑修", "医师", "法师" };
    Element[] classElements = { Element.Metal, Element.Wood, Element.Fire };

    // 静态成长（与 CharacterStats.ApplyLevelGain 一致，改那边记得同步）
    float[] hpGain = { 20f, 20f, 20f };
    float[] atkGain = { 5f, 3f, 3f };
    float[] defGain = { 2f, 1f, 1f };

    const float MonsterAttackCooldown = 2.2f;   // MonsterAI 默认
    const float ExpClearHitsNice = 12;          // 12 刀内打死算手感好
    const float WarnClearHits = 25;             // 超过 25 刀算太肉

    [MenuItem("修仙工具/数值平衡模拟器")]
    public static void Open()
    {
        var w = GetWindow<BalanceSimulatorWindow>("数值平衡模拟器");
        w.minSize = new Vector2(920f, 560f);
        w.LoadAll();
    }

    void OnEnable()
    {
        if (skills.Count == 0) LoadAll();
    }

    // ================= CSV 读取 =================

    void LoadAll()
    {
        LoadPlayerBase();
        LoadSkills();
        LoadEquipTiers();
        LoadMonsters();
        Repaint();
    }

    static string StreamingPath(string file) => Path.Combine(Application.streamingAssetsPath, file);

    void LoadPlayerBase()
    {
        var path = StreamingPath("角色表_Player.csv");
        if (!File.Exists(path)) return;
        var lines = File.ReadAllLines(path);
        if (lines.Length < 2) return;
        var c = lines[1].Split(',');
        if (c.Length >= 6)
        {
            baseHp = ParseF(c[3], 100f);
            baseAtk = ParseF(c[4], 10f);
            baseDef = ParseF(c[5], 5f);
        }
    }

    void LoadSkills()
    {
        skills.Clear();
        var path = StreamingPath("技能表_Skills.csv");
        if (!File.Exists(path)) return;
        var lines = File.ReadAllLines(path);
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var c = lines[i].Split(',');
            if (c.Length < 9) continue;
            var s = new SkillRow();
            s.id = (int)ParseF(c[0], 0f);
            s.name = c[1].Trim();
            s.cls = c[2].Trim();
            s.multiplier = ParseF(c[5], 1f);
            s.damageType = c[9].Trim();
            s.effectType = c[10].Trim();
            if (c.Length > 15) s.element = c[15].Trim();
            s.cooldown = ParseF(c[7], 2f);
            skills.Add(s);
        }
    }

    void LoadEquipTiers()
    {
        tiers.Clear();
        tiers.Add(new EquipTier { grade = "无装备（裸装）" });

        var path = StreamingPath("装备表_Equipment.csv");
        if (!File.Exists(path)) return;
        var lines = File.ReadAllLines(path);

        var grades = new[] { "凡品·白", "良品·绿", "精品·蓝", "珍品·紫", "极品·橙", "仙器·金" };
        var best = new Dictionary<string, EquipTier>();
        foreach (var g in grades) best[g] = new EquipTier { grade = g };

        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var c = lines[i].Split(',');
            if (c.Length < 7) continue;
            string grade = c[3].Trim();
            if (!best.ContainsKey(grade)) continue;

            var t = best[grade];
            float atk = ParseF(c[4], 0f);
            float def = ParseF(c[5], 0f);
            float hp = ParseF(c[6], 0f);
            // 取该品级里最高的武器/防具各一件
            if (atk > t.atk) t.atk = atk;
            if (def > t.def) t.def = def;
            if (hp > t.hp) t.hp = hp;
        }

        foreach (var g in grades) tiers.Add(best[g]);
    }

    void LoadMonsters()
    {
        monsters.Clear();
        foreach (var r in CharacterTable.All)
            if (!r.IsNpc) monsters.Add(r);
    }

    // ================= 计算 =================

    CharacterRow FindRow(string nm) => CharacterTable.Get(nm);

    SkillRow PickSkill()
    {
        string cls = classNames[Mathf.Clamp(classIndex, 0, 2)];
        SkillRow best = null;
        float bestScore = -1f;
        foreach (var s in skills)
        {
            if (s.cls != cls) continue;
            if (s.effectType != "伤害") continue;
            if (useBestDamageSkill && s.multiplier <= bestScore) continue;
            if (s.multiplier > bestScore) { best = s; bestScore = s.multiplier; }
        }
        return best;
    }

    void PlayerStats(out float hp, out float atk, out float def)
    {
        int lv = Mathf.Clamp(playerLevel, 1, 9);
        int idx = Mathf.Clamp(classIndex, 0, 2);
        var tier = tiers[Mathf.Clamp(equipTierIndex, 0, tiers.Count - 1)];

        hp = baseHp + (lv - 1) * hpGain[idx] + tier.hp;
        atk = baseAtk + (lv - 1) * atkGain[idx] + tier.atk;
        def = baseDef + (lv - 1) * defGain[idx] + tier.def;
    }

    float ElementMul(Element attack, Element defend)
    {
        if (defend == Element.None || attack == Element.None) return 1f;
        return ElementSystem.GetMultiplier(attack, defend);
    }

    /// <summary>一次技能命中造成的实际伤害（含五行倍率，忽略暴击与随机）</summary>
    float HitDamage(SkillRow sk, float atk, CharacterRow m)
    {
        if (sk == null) return 1f;
        float lvMul = 1f + (skillLevel - 1) * 0.15f;
        float raw = atk * sk.multiplier * lvMul;
        if (sk.damageType == "Physical") raw = Mathf.Max(1f, raw - m.def * 0.3f);
        else if (sk.damageType == "Magical") raw = Mathf.Max(1f, raw - m.def * 0.1f);

        var atkElem = ElementSystem.Parse(sk.element);
        if (atkElem == Element.None) atkElem = classElements[Mathf.Clamp(classIndex, 0, 2)];
        return Mathf.Max(5f, raw * ElementMul(atkElem, m.element));
    }

    /// <summary>怪物打玩家一刀的实际伤害</summary>
    float MonsterHit(CharacterRow m, float playerDef)
    {
        var playerElem = classElements[Mathf.Clamp(classIndex, 0, 2)];
        return Mathf.Max(5f, (m.atk - playerDef * 0.1f) * ElementMul(m.element, playerElem));
    }

    // ================= GUI =================

    void OnGUI()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("重新读表", EditorStyles.toolbarButton, GUILayout.Width(90))) LoadAll();
        GUILayout.Label($"角色 {monsters.Count}  技能 {skills.Count}  装备档 {tiers.Count}", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("导出 CSV 报告", EditorStyles.toolbarButton, GUILayout.Width(120))) ExportCsv();
        EditorGUILayout.EndHorizontal();

        if (monsters.Count == 0 || skills.Count == 0)
        {
            EditorGUILayout.HelpBox("没读到 CSV。确认 Assets/StreamingAssets 下有 角色表_Character.csv / 技能表_Skills.csv / 装备表_Equipment.csv", MessageType.Warning);
            return;
        }

        // ---- 参数区 ----
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("模拟参数", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        classIndex = EditorGUILayout.Popup("职业", classIndex, classNames);
        playerLevel = EditorGUILayout.IntSlider("境界内等级", playerLevel, 1, 9);
        skillLevel = EditorGUILayout.IntSlider("技能等级", skillLevel, 1, 10);
        EditorGUILayout.EndHorizontal();

        var gradeNames = new string[tiers.Count];
        for (int i = 0; i < tiers.Count; i++)
        {
            var t = tiers[i];
            gradeNames[i] = t.grade + (i == 0 ? "" : $"（攻+{t.atk:F0} 防+{t.def:F0} 血+{t.hp:F0}）");
        }
        equipTierIndex = EditorGUILayout.Popup("装备档位", Mathf.Clamp(equipTierIndex, 0, tiers.Count - 1), gradeNames);

        float hp, atk, def;
        PlayerStats(out hp, out atk, out def);
        var sk = PickSkill();
        EditorGUILayout.HelpBox(
            $"{classNames[classIndex]}  Lv{playerLevel}  装备：{gradeNames[Mathf.Clamp(equipTierIndex, 0, tiers.Count - 1)]}\n" +
            $"玩家血量 {hp:F0}  攻击 {atk:F0}  防御 {def:F0}  元素 {classElements[classIndex]}\n" +
            (sk != null ? $"主伤害技能：{sk.name}（倍率 {sk.multiplier:F1}，{sk.damageType}，冷却 {sk.cooldown:F0}s）" : "该职业没有伤害技能"),
            MessageType.None);
        EditorGUILayout.EndVertical();

        if (sk == null)
        {
            EditorGUILayout.HelpBox("技能表里该职业没有“伤害”类型技能，换职业或检查 CSV。", MessageType.Error);
            return;
        }

        // ---- 表格 ----
        EditorGUILayout.LabelField("各怪物对照（刀数 = 击杀需要几次命中；耗秒按技能冷却估；可扛 = 满血能挨几刀）", EditorStyles.boldLabel);

        // 表头
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("怪物", GUILayout.Width(110));
        GUILayout.Label("区域", GUILayout.Width(80));
        GUILayout.Label("HP", GUILayout.Width(60));
        GUILayout.Label("攻", GUILayout.Width(45));
        GUILayout.Label("防", GUILayout.Width(45));
        GUILayout.Label("元素", GUILayout.Width(45));
        GUILayout.Label("每击", GUILayout.Width(65));
        GUILayout.Label("刀数", GUILayout.Width(55));
        GUILayout.Label("击杀秒", GUILayout.Width(65));
        GUILayout.Label("怪每刀", GUILayout.Width(65));
        GUILayout.Label("可扛刀", GUILayout.Width(60));
        GUILayout.Label("判定", GUILayout.Width(70));
        GUILayout.Label("建议", GUILayout.Width(170));
        EditorGUILayout.EndHorizontal();

        scroll = EditorGUILayout.BeginScrollView(scroll);

        float sumHits = 0; int cnt = 0;
        foreach (var m in monsters)
        {
            float dmg = HitDamage(sk, atk, m);
            int hits = Mathf.Max(1, Mathf.CeilToInt(m.hp / dmg));
            float clearSec = hits * Mathf.Max(0.5f, sk.cooldown);
            float taken = MonsterHit(m, def);
            int survivorHits = Mathf.FloorToInt(hp / taken);
            float surviveSec = survivorHits * MonsterAttackCooldown;

            string verdict = "OK";
            Color rowColor = Color.white;
            string advice = "—";

            if (surviveSec < clearSec)
            {
                verdict = "打不过";
                rowColor = new Color(1f, 0.5f, 0.5f);
                advice = $"建议 HP×{(clearSec / Mathf.Max(1f, surviveSec)):F2} 或 攻×{(clearSec / Mathf.Max(1f, surviveSec)):F2}";
            }
            else if (hits > WarnClearHits)
            {
                verdict = "太肉";
                rowColor = new Color(1f, 0.8f, 0.4f);
                advice = $"建议 HP×{(ExpClearHitsNice / hits):F2}（收到 {ExpClearHitsNice} 刀）";
            }
            else if (hits >= ExpClearHitsNice)
            {
                verdict = "偏肉";
                rowColor = new Color(0.95f, 0.9f, 0.6f);
                advice = $"可把 HP 降到 {Mathf.RoundToInt(m.hp * ExpClearHitsNice / hits)}";
            }
            else if (taken <= 5.5f)
            {
                verdict = "刮痧";
                rowColor = new Color(0.7f, 0.85f, 1f);
                advice = "怪攻太低，建议提到 " + Mathf.RoundToInt(def * 0.1f + 15f);
            }
            else if (survivorHits > 40)
            {
                verdict = "偏软";
                rowColor = new Color(0.8f, 1f, 0.8f);
                advice = $"可把攻提到 {Mathf.RoundToInt(taken * 2f)} 左右";
            }

            EditorGUILayout.BeginHorizontal();
            var st = new GUIStyle(EditorStyles.label);
            st.normal.textColor = rowColor;

            GUILayout.Label(m.name, st, GUILayout.Width(110));
            GUILayout.Label(m.region, st, GUILayout.Width(80));
            GUILayout.Label(m.hp.ToString("F0"), st, GUILayout.Width(60));
            GUILayout.Label(m.atk.ToString("F0"), st, GUILayout.Width(45));
            GUILayout.Label(m.def.ToString("F0"), st, GUILayout.Width(45));
            GUILayout.Label(ElementSystem.GetName(m.element), st, GUILayout.Width(45));
            GUILayout.Label(dmg.ToString("F0"), st, GUILayout.Width(65));
            GUILayout.Label(hits.ToString(), st, GUILayout.Width(55));
            GUILayout.Label(clearSec.ToString("F0") + "s", st, GUILayout.Width(65));
            GUILayout.Label(taken.ToString("F0"), st, GUILayout.Width(65));
            GUILayout.Label(survivorHits.ToString(), st, GUILayout.Width(60));
            GUILayout.Label(verdict, st, GUILayout.Width(70));
            GUILayout.Label(advice, st, GUILayout.Width(170));
            EditorGUILayout.EndHorizontal();

            sumHits += hits; cnt++;
        }

        EditorGUILayout.EndScrollView();

        if (cnt > 0)
            EditorGUILayout.HelpBox($"平均击杀刀数 {sumHits / cnt:F1}；绿色偏软 / 黄色偏肉 / 红色打不过 / 蓝色刮痧。判定规则：12 刀内为良好手感，超过 25 刀太肉；生存时间短于击杀时间即打不过。", MessageType.Info);
    }

    // ================= 导出 =================

    void ExportCsv()
    {
        float hp, atk, def;
        PlayerStats(out hp, out atk, out def);
        var sk = PickSkill();
        if (sk == null) return;

        var sb = new StringBuilder();
        sb.AppendLine("怪物,区域,类别,等级,HP,攻击,防御,元素,每击伤害,击杀刀数,击杀秒,怪每刀,可扛刀,可扛秒,判定,建议");

        foreach (var m in monsters)
        {
            float dmg = HitDamage(sk, atk, m);
            int hits = Mathf.Max(1, Mathf.CeilToInt(m.hp / dmg));
            float clearSec = hits * Mathf.Max(0.5f, sk.cooldown);
            float taken = MonsterHit(m, def);
            int survivorHits = Mathf.FloorToInt(hp / taken);
            float surviveSec = survivorHits * MonsterAttackCooldown;

            string verdict;
            string advice = "—";
            if (surviveSec < clearSec) { verdict = "打不过"; advice = $"HP×{(clearSec / Mathf.Max(1f, surviveSec)):F2}"; }
            else if (hits > WarnClearHits) { verdict = "太肉"; advice = $"HP×{(ExpClearHitsNice / hits):F2}"; }
            else if (hits >= ExpClearHitsNice) { verdict = "偏肉"; advice = $"HP→{Mathf.RoundToInt(m.hp * ExpClearHitsNice / hits)}"; }
            else if (taken <= 5.5f) { verdict = "刮痧"; advice = "提高怪攻"; }
            else { verdict = "OK"; }

            sb.AppendLine($"{m.name},{m.region},{m.category},{m.level},{m.hp:F0},{m.atk:F0},{m.def:F0},{ElementSystem.GetName(m.element)}," +
                          $"{dmg:F0},{hits},{clearSec:F0},{taken:F0},{survivorHits},{surviveSec:F0},{verdict},{advice}");
        }

        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "BalanceReport");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

        string file = Path.Combine(dir,
            $"balance_{classNames[classIndex]}_Lv{playerLevel}_skill{skillLevel}_{System.DateTime.Now:yyyyMMdd_HHmm}.csv");
        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
        Debug.Log($"[平衡模拟器] 报告已导出：{file}");
        EditorUtility.RevealInFinder(file);
    }

    static float ParseF(string s, float def)
    {
        float v;
        if (!string.IsNullOrEmpty(s) && float.TryParse(s.Trim(), out v)) return v;
        return def;
    }
}
