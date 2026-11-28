using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Character
{
    /// <summary>
    /// 技能管理器 —— 挂在主角上，管理已学技能和冷却
    /// 注意：MonoBehaviour 必须与类名同名存放，否则预制体引用会解析失败
    /// </summary>
    public class SkillManager : MonoBehaviour
    {
        [Header("已装备技能（最多10个：1-9 + 0）")]
        public SkillData[] equippedSkills = new SkillData[10];

        private float[] cooldownTimers;
        private CharacterStats stats;
        // 当前锁定的攻击目标，打死之前不会换目标
        private CharacterStats currentLockTarget;

        private void Awake()
        {
            stats = GetComponent<CharacterStats>();
            RebuildForClass();
        }

        /// <summary>
        /// 按当前 profile 的职业重建技能槽（换职业/读档/创角选职业后都要调一次）。
        /// 职业名从 profile.GetClassName() 拿，和 技能表_Skills.csv 的「职业」列对齐。
        /// </summary>
        public void RebuildForClass()
        {
            // 重建为10格数组（场景里可能还是旧的6格）
            equippedSkills = new SkillData[10];
            cooldownTimers = new float[equippedSkills.Length];
            // 先试CSV加载，失败再用默认硬编码
            if (!LoadSkillsFromCsv())
            {
                BuildDefaultSkills();
            }
        }

        /// <summary>从CSV加载技能表</summary>
        bool LoadSkillsFromCsv()
        {
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "技能表_Skills.csv");
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning("[技能] 找不到技能表_Skills.csv，用默认技能");
                    return false;
                }

                string[] lines = System.IO.File.ReadAllLines(path, System.Text.Encoding.UTF8);
                if (lines.Length < 2) return false;

                // 解析表头
                string[] header = lines[0].Split(',');
                Debug.Log($"[技能] CSV列数: {header.Length}, 行数: {lines.Length - 1}");

                int slot = 0;
                string playerClass = stats.profile.GetClassName();
                Debug.Log($"[技能] 玩家职业: {playerClass}");

                for (int i = 1; i < lines.Length && slot < 10; i++)
                {
                    string[] cols = lines[i].Split(',');
                    if (cols.Length < 13) continue;

                    int skillId = int.Parse(cols[0].Trim());
                    string skillName = cols[1].Trim();
                    string classType = cols[2].Trim();
                    string iconPath = cols[3].Trim();
                    string desc = cols[4].Trim();
                    float dmgMul = float.Parse(cols[5].Trim());
                    float mana = float.Parse(cols[6].Trim());
                    float cd = float.Parse(cols[7].Trim());
                    float range = float.Parse(cols[8].Trim());
                    string dmgType = cols[9].Trim();
                    string effectType = cols[10].Trim();
                    string realmStr = cols[11].Trim();
                    float val1 = cols.Length > 12 ? float.Parse(cols[12].Trim()) : 0;
                    float val2 = cols.Length > 13 ? float.Parse(cols[13].Trim()) : 0;

                    // 职业匹配：剑修/医师/法师，或者"通用"
                    if (classType != playerClass && classType != "通用")
                    {
                        continue; // 不是本职业的技能，跳过
                    }

                    var s = ScriptableObject.CreateInstance<SkillData>();
                    s.skillId = skillId;
                    s.skillName = skillName;
                    s.description = desc;
                    s.iconPath = iconPath;
                    s.damageMultiplier = dmgMul;
                    s.manaCost = mana;
                    s.cooldown = cd;
                    s.range = range;
                    s.damageType = dmgType == "Magical" ? DamageType.Magical : DamageType.Physical;
                    s.effectType = effectType;
                    s.effectValue1 = val1;
                    s.effectValue2 = val2;
                    s.requiredRealm = ParseRealm(realmStr);
                    // 元素（技能表第16列）：金/木/水/火/土/雷/风/冰/无
                    s.element = XiuXian.Combat.ElementSystem.Parse(cols.Length > 15 ? cols[15].Trim() : "无");
                    // 等级成长统一由 技能升级表_SkillUpgrade.csv 决定，避免两处叠加
                    s.damageBonusPerLevel = 0f;

                    // 加载图标
                    if (!string.IsNullOrEmpty(iconPath))
                    {
                        var tex = Resources.Load<Texture2D>(iconPath);
                        if (tex != null)
                        {
                            s.icon = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                            Debug.Log($"[技能] 图标加载成功: {iconPath}");
                        }
                        else
                        {
                            Debug.LogWarning($"[技能] 图标找不到: {iconPath}");
                        }
                    }

                    equippedSkills[slot] = s;
                    Debug.Log($"[技能] 加载槽位{slot}: {skillName} (ID={skillId}, 职业={classType})");
                    slot++;
                }

                Debug.Log($"[技能] CSV加载完成，共 {slot} 个技能");
                return slot > 0;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[技能] CSV加载失败: {e.Message}");
                return false;
            }
        }

        CultivationRealm ParseRealm(string s)
        {
            switch (s)
            {
                case "凡人": return CultivationRealm.Mortal;
                case "炼气": return CultivationRealm.QiRefining;
                case "筑基": return CultivationRealm.Foundation;
                case "结丹": return CultivationRealm.CoreFormation;
                case "元婴": return CultivationRealm.NascentSoul;
                case "化神": return CultivationRealm.SpiritSevering;
                case "炼虚": return CultivationRealm.VoidRefining;
                case "合体": return CultivationRealm.BodyIntegration;
                case "大乘": return CultivationRealm.Mahayana;
                default: return CultivationRealm.Mortal;
            }
        }

        /// <summary>动态创建10个技能（CSV失败时的备用方案）。</summary>
        void BuildDefaultSkills()
        {
            equippedSkills[0] = MakeSkill(1, "剑气斩",   1.5f, 10f, 2f,  5f,  DamageType.Physical, "伤害", 0, 0, CultivationRealm.Mortal);
            equippedSkills[1] = MakeSkill(2, "横扫千军", 1.0f, 15f, 5f,  6f,  DamageType.Physical, "伤害", 0, 0, CultivationRealm.Mortal);
            equippedSkills[2] = MakeSkill(3, "铁甲术",   0.5f, 20f, 15f, 0f,  DamageType.Physical, "加防御", 20, 10, CultivationRealm.Mortal);
            equippedSkills[3] = MakeSkill(4, "回春术",   0f,  15f, 10f, 0f,  DamageType.Magical, "治疗", 30, 0, CultivationRealm.QiRefining);
            equippedSkills[4] = MakeSkill(5, "疾风步",   0.5f, 10f, 8f,  4f,  DamageType.Physical, "加速", 15, 0, CultivationRealm.QiRefining);
            equippedSkills[5] = MakeSkill(6, "五雷诀",   2.5f, 30f, 12f, 8f,  DamageType.Magical, "伤害", 0, 0, CultivationRealm.Foundation);
            equippedSkills[6] = MakeSkill(7, "火凤燎原", 1.5f, 40f, 20f, 8f,  DamageType.Magical, "伤害", 0, 0, CultivationRealm.Foundation);
            equippedSkills[7] = MakeSkill(8, "金刚不坏", 0f,  50f, 30f, 0f,  DamageType.Physical, "免伤", 999, 3, CultivationRealm.CoreFormation);
            equippedSkills[8] = MakeSkill(9, "剑影分身", 1.0f, 35f, 25f, 6f,  DamageType.Physical, "加攻击", 50, 10, CultivationRealm.NascentSoul);
            equippedSkills[9] = MakeSkill(10, "万剑归宗", 4.0f, 80f, 60f, 10f, DamageType.Magical, "伤害", 0, 0, CultivationRealm.SpiritSevering);
        }

        SkillData MakeSkill(int id, string name, float dmgMul, float mana, float cd, float range, DamageType type, string effectType, float val1, float val2, CultivationRealm reqRealm)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.skillId = id;
            s.skillName = name;
            s.damageMultiplier = dmgMul;
            s.manaCost = mana;
            s.cooldown = cd;
            s.range = range;
            s.damageType = type;
            s.effectType = effectType;
            s.effectValue1 = val1;
            s.effectValue2 = val2;
            s.requiredRealm = reqRealm;
            return s;
        }

        private void Update()
        {
            // 更新冷却计时器
            for (int i = 0; i < cooldownTimers.Length; i++)
            {
                if (cooldownTimers[i] > 0)
                    cooldownTimers[i] -= Time.deltaTime;
            }

            // 数字键 1-9 释放技能（槽0-8），0 释放大招（槽9）；按键来自 按键表_KeyBindings.csv 的 Skill1..Skill9 / Skill0
            for (int i = 0; i < 9; i++)
            {
                if (XiuXian.Core.KeyBindings.Down("Skill" + (i + 1))) TryCastSkill(i);
            }
            if (XiuXian.Core.KeyBindings.Down("Skill0")) TryCastSkill(9);
        }

        /// <summary>
        /// 尝试释放指定槽位的技能
        /// </summary>
        public bool TryCastSkill(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= equippedSkills.Length) return false;

            SkillData skill = equippedSkills[slotIndex];
            if (skill == null)
            {
                Debug.Log($"[技能] 槽位 {slotIndex + 1} 没有装备技能");
                return false;
            }

            // 境界解锁检查（用大境界：凡人/炼气/筑基/结丹...）
            if (stats.profile.realm < skill.requiredRealm)
            {
                string realmName = skill.requiredRealm.GetName();
                Notify($"「{skill.skillName}」需达到 {realmName} 解锁", XiuXian.Core.UITheme.C("ui.c039"));
                return false;
            }

            // 检查冷却：UI 上飘字提示，不再只写控制台
            if (cooldownTimers[slotIndex] > 0)
            {
                Notify($"冷却中 {cooldownTimers[slotIndex]:F1}s", XiuXian.Core.UITheme.C("ui.c173"));
                Debug.Log($"[技能] {skill.skillName} 冷却中，剩余 {cooldownTimers[slotIndex]:F1} 秒");
                return false;
            }

            // 检查法力
            if (!stats.ConsumeMana(skill.manaCost))
            {
                Notify("法力不足", XiuXian.Core.UITheme.C("ui.c044"));
                Debug.Log($"[技能] 法力不足！需要 {skill.manaCost}");
                return false;
            }

            // 释放技能
            XiuXian.Core.AudioSystem.Play("skill_cast");
            int hitCount = CastSkill(skill);
            XiuXian.Core.TutorialSystem.NotifySkillCast();
            // 冷却按技能等级减少：倍率来自 技能升级表_SkillUpgrade.csv
            float actualCd = skill.cooldown * XiuXian.Core.SkillUpgradeTable.CdMul(skill.skillLevel);
            cooldownTimers[slotIndex] = actualCd;
            // 施法反馈：头顶弹技能名；命中数>0 再补一发橙色提示
            Notify(skill.skillName, XiuXian.Core.UITheme.C("ui.c038"));
            if (hitCount > 0)
                Notify($"命中 {hitCount}", XiuXian.Core.UITheme.C("ui.c174"));
            return true;
        }

        private void Notify(string text, Color color)
        {
            if (Application.isPlaying)
                XiuXian.UI.FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 2.4f, text, color, 22f);
        }

        private int CastSkill(SkillData skill)
        {
            Debug.Log($"[释放技能] {skill.skillName}！消耗 {skill.manaCost} 法力，效果类型={skill.effectType}");
            // 等级系数：伤害倍率/冷却倍率全部来自 技能升级表_SkillUpgrade.csv
            float levelMult = XiuXian.Core.SkillUpgradeTable.DamageMul(skill.skillLevel);
            float cooldownMult = XiuXian.Core.SkillUpgradeTable.CdMul(skill.skillLevel);
            float eff1 = skill.effectValue1 * levelMult;
            float eff2 = skill.effectValue2 * levelMult;
            // 实际冷却时间跟着等级减少
            float actualCooldown = skill.cooldown * cooldownMult;

            // 功能性技能：根据effectType判断效果，而不是硬编码技能名
            switch (skill.effectType)
            {
                case "治疗":
                    stats.HealPercent(eff1 / 100f);
                    Notify($"{skill.skillName}：恢复{eff1:F0}%生命", XiuXian.Core.UITheme.C("ui.c175"));
                    return 0;

                case "加速":
                {
                    var rb = GetComponent<Rigidbody>();
                    if (rb != null) rb.velocity = transform.forward * eff1;
                    Notify($"{skill.skillName}！", XiuXian.Core.UITheme.C("ui.c042"));
                    return 0;
                }

                case "加防御":
                    GetComponent<XiuXian.Buff.BuffSystem>()?.AddBuff(skill.skillName, new AttributeBonus { defense = eff1 }, eff2);
                    Notify($"{skill.skillName}：防御+{eff1:F0} 持续{eff2:F0}秒", XiuXian.Core.UITheme.C("ui.c176"));
                    return 0;

                case "免伤":
                    GetComponent<XiuXian.Buff.BuffSystem>()?.AddBuff(skill.skillName, new AttributeBonus { defense = eff1 }, eff2);
                    Notify($"{skill.skillName}！{eff2:F0}秒免伤", XiuXian.Core.UITheme.C("ui.c177"));
                    return 0;

                case "加攻击":
                    GetComponent<XiuXian.Buff.BuffSystem>()?.AddBuff(skill.skillName, new AttributeBonus { attack = stats.profile.attack * eff1 / 100f }, eff2);
                    Notify($"{skill.skillName}：攻击+{eff1:F0}% 持续{eff2:F0}秒", XiuXian.Core.UITheme.C("ui.c178"));
                    return 0;

                case "护盾":
                    GetComponent<XiuXian.Buff.BuffSystem>()?.AddBuff(skill.skillName, new AttributeBonus { maxHealth = eff1 }, eff2);
                    Notify($"{skill.skillName}：获得{eff1:F0}点护盾", XiuXian.Core.UITheme.C("ui.c179"));
                    return 0;
            }

            // 单目标锁定模式：优先攻击当前锁定的怪物，打死才自动选最近的新目标
            CharacterStats target = null;
            // 如果当前锁定的怪物还活着，就继续打它
            if (currentLockTarget != null && !currentLockTarget.IsDead())
            {
                target = currentLockTarget;
            }
            else
            {
                // 锁定的怪死了，找场景里离玩家最近的活着的怪物作为新目标
                target = FindNearestMonster();
                currentLockTarget = target;
            }

            // 附近没有怪物了：交给血条自己判断（传null它会自动找下一只，找不到才隐藏）
            if (target == null || target.IsDead())
            {
                if (XiuXian.UI.TargetHpBarUI.Instance != null)
                    XiuXian.UI.TargetHpBarUI.Instance.SetTarget(null);
                return 0;
            }

            // 对锁定的目标造成伤害
            bool crit;
            float damage = skill.CalculateDamage(stats, target, out crit) * levelMult;
            // 灵根加成：技能元素与灵根同系时按灵根表加成（天灵根为全系小幅加成）
            if (stats != null && stats.profile != null)
                damage *= 1f + XiuXian.Core.RootTable.ElementBonus(stats.profile.rootId, skill.element);
            float hpBefore = target.profile.currentHealth;
            target.TakeDamage(damage, crit, skill.element);
            float realDamage = Mathf.Max(0f, hpBefore - target.profile.currentHealth);
            if (stats != null && stats.CompareTag("Player"))
                XiuXian.Combat.CombatStats.Instance.AddDamage(realDamage, crit, skill.skillName, target.profile.characterName);
            Debug.Log($"  → 攻击 {target.profile.characterName}，造成 {damage:F0} 伤害" + (crit ? "（暴击）" : ""));

            // 显示目标血条在屏幕顶部，显示剩余血量/总血量
            if (XiuXian.UI.TargetHpBarUI.Instance != null)
            {
                XiuXian.UI.TargetHpBarUI.Instance.SetTarget(target);
            }

            // 如果当前目标被打死了，清空锁定，下次自动找新的最近的怪
            if (target.IsDead())
            {
                currentLockTarget = null;
            }

            return 1;
        }

        /// <summary>找场景里离玩家最近的活着的怪物（只认带 MonsterAI 的真怪物，排除NPC）</summary>
        CharacterStats FindNearestMonster()
        {
            var allEnemies = FindObjectsOfType<CharacterStats>();
            CharacterStats nearest = null;
            float minDist = float.MaxValue;
            foreach (var e in allEnemies)
            {
                if (e == null || e == stats || e.IsDead() || e.profile == null) continue;
                // 必须是挂了 MonsterAI 的，NPC 没有这个组件
                if (e.GetComponent<MonsterAI>() == null) continue;
                float dist = Vector3.Distance(transform.position, e.transform.position);
                if (dist < minDist)
                {
                    minDist = dist;
                    nearest = e;
                }
            }
            return nearest;
        }

        /// <summary>
        /// 获取指定槽位的冷却进度（0~1，0=可用，1=刚释放）
        /// </summary>
        public float GetCooldownProgress(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= equippedSkills.Length) return 0;
            SkillData skill = equippedSkills[slotIndex];
            if (skill == null) return 0;
            return Mathf.Clamp01(cooldownTimers[slotIndex] / skill.cooldown);
        }

        /// <summary>
        /// 学习新技能到指定槽位
        /// </summary>
        public bool LearnSkill(SkillData skill, int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= equippedSkills.Length) return false;
            equippedSkills[slotIndex] = skill;
            Debug.Log($"[学习技能] {skill.skillName} 装备到槽位 {slotIndex + 1}");
            return true;
        }

        /// <summary>
        /// 升级技能：消耗灵石+经验，每级伤害+15%，冷却-5%
        /// </summary>
        /// <summary>最近一次升级失败的原因</summary>
        public string lastUpgradeFailReason = "";

        public bool UpgradeSkill(int slotIndex)
        {
            lastUpgradeFailReason = "";
            if (slotIndex < 0 || slotIndex >= equippedSkills.Length) return false;
            var skill = equippedSkills[slotIndex];
            if (skill == null) return false;
            if (skill.skillLevel >= skill.maxSkillLevel)
            {
                lastUpgradeFailReason = "技能已满级";
                Debug.Log($"[技能升级] {skill.skillName} 已满级！");
                return false;
            }
            // 消耗/成长读 技能升级表_SkillUpgrade.csv（按“升到下一级”那一行）
            int targetLevel = skill.skillLevel + 1;
            var costRow = XiuXian.Core.SkillUpgradeTable.Get(targetLevel);
            int goldCost = costRow != null ? costRow.gold : skill.skillLevel * 100;
            long expCost = costRow != null ? costRow.exp : skill.skillLevel * 500;
            var p = stats.profile;
            if (p.gold < goldCost)
            {
                lastUpgradeFailReason = $"金币不足，需要{goldCost}金，当前只有{p.gold}金";
                Debug.Log($"[技能升级] 金币不足，需 {goldCost}，当前 {p.gold}");
                return false;
            }
            if (p.realmExp < expCost)
            {
                lastUpgradeFailReason = $"修为经验不足，需要{expCost}经验，当前只有{p.realmExp}经验";
                Debug.Log($"[技能升级] 经验不足，需 {expCost}，当前 {p.realmExp}");
                return false;
            }
            p.gold -= goldCost;
            p.realmExp -= expCost;
            skill.skillLevel++;
            // 升级成功直接永久加对应基础属性，角色面板能看到数值上涨
            if (skill.effectType == "加攻击")
            {
                // 攻击技能：每级永久加8点攻击
                p.attack += 8;
            }
            else if (skill.effectType == "加防御" || skill.effectType == "免伤")
            {
                // 防御技能：每级永久加5点防御
                p.defense += 5;
            }
            else if (skill.effectType == "治疗" || skill.effectType == "护盾")
            {
                // 生存技能：每级永久加30点生命上限
                p.maxHealth += 30;
            }
            else if (skill.effectType == "伤害" || skill.effectType == "AOE伤害")
            {
                // 伤害技能：每级永久加8点攻击
                p.attack += 8;
            }
            // 触发角色属性重新计算，让最终攻击/防御/血量实时刷新，实际伤害跟着涨
            stats.RefreshStats();
            var nxt = XiuXian.Core.SkillUpgradeTable.Get(skill.skillLevel);
            Debug.Log($"[技能升级] {skill.skillName} 升到 {skill.skillLevel} 级！"
                + (nxt != null ? $"伤害×{nxt.damageMul:F2} 冷却×{nxt.cdMul:F2}" : ""));
            return true;
        }

        /// <summary>
        /// 获取技能升级所需消耗
        /// </summary>
        public void GetUpgradeCost(int slotIndex, out int goldCost, out long expCost)
        {
            goldCost = 0; expCost = 0;
            if (slotIndex < 0 || slotIndex >= equippedSkills.Length) return;
            var skill = equippedSkills[slotIndex];
            if (skill == null) return;
            var row = XiuXian.Core.SkillUpgradeTable.Get(skill.skillLevel + 1);
            if (row != null)
            {
                goldCost = row.gold;
                expCost = row.exp;
                return;
            }
            goldCost = skill.skillLevel * 100;
            expCost = skill.skillLevel * 500;
        }
    }
}
