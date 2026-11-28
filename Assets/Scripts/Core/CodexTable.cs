using System.Collections.Generic;
using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Core
{
    /// <summary>成就表一行（成就表_Achievement.csv）</summary>
    public class AchievementRow
    {
        public string id = "";
        public string name = "";
        public string type = "";        // 击杀 / 境界 / 收集种类 / 灵石 / 暴击 / 单次伤害 / 强化 / 图鉴 / 连击
        public string target = "任意";  // 怪物名 / 境界枚举名 / 任意
        public long targetValue = 1;
        public int rewardStones;
        public long rewardCultivation;
        public string desc = "";

        public string ProgressKey => type + "|" + target;
    }

    /// <summary>图鉴表一行（图鉴表_Codex.csv）</summary>
    public class CodexRow
    {
        public string id = "";
        public string name = "";
        public string category = "";    // 怪物 / 物品
        public string element = "无";
        public int level;
        public float hp, atk, def;
        public string desc = "";
        public string hint = "";
    }

    /// <summary>图鉴集齐加成一行（图鉴加成表_CodexBonus.csv）</summary>
    public class CodexBonusRow
    {
        public string id = "";
        public string name = "";
        public string condType = "";     // 数量 / 类别 / 区域 / 元素
        public string condTarget = "任意";
        public int needCount;            // 0 = 该类全部点亮
        public AttributeBonus bonus;     // Data 里的属性结构
        public string desc = "";
    }

    /// <summary>
    /// 成就表 / 图鉴表加载器。改 CSV 重启即生效。
    /// </summary>
    public static class CodexTable
    {
        public const string AchievementFile = "成就表_Achievement.csv";
        public const string CodexFile = "图鉴表_Codex.csv";
        public const string BonusFile = "图鉴加成表_CodexBonus.csv";

        static List<AchievementRow> achievements;
        static List<CodexRow> codex;
        static List<CodexBonusRow> bonuses;
        static bool loaded;

        static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            achievements = new List<AchievementRow>();
            codex = new List<CodexRow>();
            bonuses = new List<CodexBonusRow>();

            LoadAchievements();
            LoadCodex();
            LoadBonuses();
        }

        static void LoadBonuses()
        {
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, BonusFile);
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning($"[图鉴加成] 找不到 {BonusFile}");
                    return;
                }
                var lines = System.IO.File.ReadAllLines(path);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var c = lines[i].Split(',');
                    if (c.Length < 9) continue;

                    var r = new CodexBonusRow();
                    r.id = c[0].Trim();
                    r.name = c[1].Trim();
                    r.condType = c[2].Trim();
                    r.condTarget = Safe(c[3], "任意");
                    r.needCount = (int)ParseF(c[4], 0f);
                    r.bonus = new AttributeBonus
                    {
                        attack = ParseF(c[5], 0f),
                        defense = ParseF(c[6], 0f),
                        maxHealth = ParseF(c[7], 0f),
                        critRate = ParseF(c[8], 0f),
                    };
                    if (c.Length > 9) r.desc = c[9].Trim();

                    if (!string.IsNullOrEmpty(r.id)) bonuses.Add(r);
                }
                Debug.Log($"[图鉴加成] 已载入 {bonuses.Count} 条加成");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[图鉴加成] 读取失败: {e.Message}");
            }
        }

        static void LoadAchievements()
        {
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, AchievementFile);
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning($"[成就表] 找不到 {AchievementFile}");
                    return;
                }
                var lines = System.IO.File.ReadAllLines(path);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var c = lines[i].Split(',');
                    if (c.Length < 7) continue;

                    var r = new AchievementRow();
                    r.id = c[0].Trim();
                    r.name = c[1].Trim();
                    r.type = c[2].Trim();
                    r.target = Safe(c[3], "任意");
                    r.targetValue = (long)ParseF(c[4], 1f);
                    r.rewardStones = (int)ParseF(c[5], 0f);
                    r.rewardCultivation = (long)ParseF(c[6], 0f);
                    if (c.Length > 7) r.desc = c[7].Trim();

                    if (!string.IsNullOrEmpty(r.id)) achievements.Add(r);
                }
                Debug.Log($"[成就表] 已载入 {achievements.Count} 条成就");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[成就表] 读取失败: {e.Message}");
            }
        }

        static void LoadCodex()
        {
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, CodexFile);
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning($"[图鉴表] 找不到 {CodexFile}");
                    return;
                }
                var lines = System.IO.File.ReadAllLines(path);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var c = lines[i].Split(',');
                    if (c.Length < 9) continue;

                    var r = new CodexRow();
                    r.id = c[0].Trim();
                    r.name = c[1].Trim();
                    r.category = c[2].Trim();
                    r.element = Safe(c[3], "无");
                    r.level = (int)ParseF(c[4], 0f);
                    r.hp = ParseF(c[5], 0f);
                    r.atk = ParseF(c[6], 0f);
                    r.def = ParseF(c[7], 0f);
                    r.desc = c[8].Trim();
                    if (c.Length > 9) r.hint = c[9].Trim();

                    if (!string.IsNullOrEmpty(r.id)) codex.Add(r);
                }
                Debug.Log($"[图鉴表] 已载入 {codex.Count} 个条目");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[图鉴表] 读取失败: {e.Message}");
            }
        }

        public static List<AchievementRow> AllAchievements { get { Ensure(); return achievements; } }
        public static List<CodexRow> AllCodex { get { Ensure(); return codex; } }
        public static List<CodexBonusRow> AllBonuses { get { Ensure(); return bonuses; } }

        /// <summary>按名字+类别找图鉴条目（kill 时找不到名字就忽略，不报错）</summary>
        public static CodexRow FindCodex(string name, string category)
        {
            Ensure();
            foreach (var r in codex)
                if (r.name == name && r.category == category) return r;
            // 名字完全不一致时退回只看名字
            foreach (var r in codex)
                if (r.name == name) return r;
            return null;
        }

        static string Safe(string s, string def)
        {
            s = (s ?? "").Trim();
            return string.IsNullOrEmpty(s) ? def : s;
        }

        static float ParseF(string s, float def)
        {
            float v;
            if (!string.IsNullOrEmpty(s) && float.TryParse(s.Trim(), out v)) return v;
            return def;
        }
    }
}
