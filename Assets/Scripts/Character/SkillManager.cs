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

        private void Awake()
        {
            stats = GetComponent<CharacterStats>();
            // 重建为10格数组（场景里可能还是旧的6格）
            equippedSkills = new SkillData[10];
            cooldownTimers = new float[equippedSkills.Length];
            BuildDefaultSkills();
        }

        /// <summary>动态创建10个技能（不用在 Editor 里手配）。</summary>
        void BuildDefaultSkills()
        {
            equippedSkills[0] = MakeSkill("剑气斩",   1.5f, 10f, 2f,  5f,  DamageType.Physical, 0, CultivationRealm.Mortal);
            equippedSkills[1] = MakeSkill("横扫千军", 1.0f, 15f, 5f,  6f,  DamageType.Physical, 0, CultivationRealm.Mortal);
            equippedSkills[2] = MakeSkill("铁甲术",   0.5f, 20f, 15f, 0f,  DamageType.Physical, 0, CultivationRealm.Mortal);
            equippedSkills[3] = MakeSkill("回春术",   0f,  15f, 10f, 0f,  DamageType.Magical, 0, CultivationRealm.QiRefining);
            equippedSkills[4] = MakeSkill("疾风步",   0.5f, 10f, 8f,  4f,  DamageType.Physical, 0, CultivationRealm.QiRefining);
            equippedSkills[5] = MakeSkill("五雷诀",   2.5f, 30f, 12f, 8f,  DamageType.Magical, 0, CultivationRealm.Foundation);
            equippedSkills[6] = MakeSkill("火凤燎原", 1.5f, 40f, 20f, 8f,  DamageType.Magical, 0, CultivationRealm.Foundation);
            equippedSkills[7] = MakeSkill("金刚不坏", 0f,  50f, 30f, 0f,  DamageType.Physical, 0, CultivationRealm.CoreFormation);
            equippedSkills[8] = MakeSkill("剑影分身", 1.0f, 35f, 25f, 6f,  DamageType.Physical, 0, CultivationRealm.NascentSoul);
            equippedSkills[9] = MakeSkill("万剑归宗", 4.0f, 80f, 60f, 10f, DamageType.Magical, 0, CultivationRealm.SpiritSevering);
        }

        SkillData MakeSkill(string name, float dmgMul, float mana, float cd, float range, DamageType type, int reqLevel, CultivationRealm reqRealm)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.skillName = name;
            s.damageMultiplier = dmgMul;
            s.manaCost = mana;
            s.cooldown = cd;
            s.range = range;
            s.damageType = type;
            s.requiredLevel = reqLevel;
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

            // 数字键 1-9 释放技能（槽0-8），0 释放大招（槽9）
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) TryCastSkill(i);
            }
            if (Input.GetKeyDown(KeyCode.Alpha0)) TryCastSkill(9);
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
                Notify($"「{skill.skillName}」需达到 {realmName} 解锁", new Color(0.6f, 0.65f, 0.75f));
                return false;
            }

            // 检查冷却：UI 上飘字提示，不再只写控制台
            if (cooldownTimers[slotIndex] > 0)
            {
                Notify($"冷却中 {cooldownTimers[slotIndex]:F1}s", new Color(0.7f, 0.75f, 0.85f));
                Debug.Log($"[技能] {skill.skillName} 冷却中，剩余 {cooldownTimers[slotIndex]:F1} 秒");
                return false;
            }

            // 检查法力
            if (!stats.ConsumeMana(skill.manaCost))
            {
                Notify("法力不足", new Color(0.45f, 0.65f, 1f));
                Debug.Log($"[技能] 法力不足！需要 {skill.manaCost}");
                return false;
            }

            // 释放技能
            int hitCount = CastSkill(skill);
            // 冷却按技能等级减少：每级-5%
            float actualCd = skill.cooldown * (1f - (skill.skillLevel - 1) * 0.05f);
            cooldownTimers[slotIndex] = actualCd;
            // 施法反馈：头顶弹技能名；命中数>0 再补一发橙色提示
            Notify(skill.skillName, new Color(1f, 0.9f, 0.5f));
            if (hitCount > 0)
                Notify($"命中 {hitCount}", new Color(1f, 0.6f, 0.3f));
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
            Debug.Log($"[释放技能] {skill.skillName}！消耗 {skill.manaCost} 法力");

            // 功能性技能：不做伤害，直接触发效果
            switch (skill.skillName)
            {
                case "回春术":
                    stats.HealPercent(0.3f);
                    Notify("回春术：恢复30%生命", new Color(0.4f, 1f, 0.5f));
                    return 0;
                case "疾风步":
                {
                    var rb = GetComponent<Rigidbody>();
                    if (rb != null) rb.velocity = transform.forward * 15f;
                    Notify("疾风步！", new Color(0.6f, 0.9f, 1f));
                    return 0;
                }
                case "铁甲术":
                    GetComponent<XiuXian.Buff.BuffSystem>()?.AddBuff("铁甲", new AttributeBonus { defense = 20f }, 10f);
                    Notify("铁甲术：防御+20 持续10秒", new Color(0.6f, 0.8f, 1f));
                    return 0;
                case "金刚不坏":
                    GetComponent<XiuXian.Buff.BuffSystem>()?.AddBuff("金刚", new AttributeBonus { defense = 999f }, 3f);
                    Notify("金刚不坏！3秒免伤", new Color(1f, 0.9f, 0.3f));
                    return 0;
                case "剑影分身":
                    GetComponent<XiuXian.Buff.BuffSystem>()?.AddBuff("剑影", new AttributeBonus { attack = stats.profile.attack * 0.5f }, 10f);
                    Notify("剑影分身：攻击+50% 持续10秒", new Color(0.8f, 0.6f, 1f));
                    return 0;
            }

            // 伤害型技能：对前方球形范围内的敌人造成伤害
            Collider[] hits = Physics.OverlapSphere(
                transform.position + transform.forward * skill.range * 0.5f,
                skill.range * 0.5f
            );

            int hitCount = 0;
            foreach (var hit in hits)
            {
                var targetStats = hit.GetComponent<CharacterStats>();
                if (targetStats != null && targetStats != stats &&
                    targetStats.profile != null && targetStats.profile.currentHealth > 0)
                {
                    bool crit;
                    float damage = skill.CalculateDamage(stats, targetStats, out crit);
                    targetStats.TakeDamage(damage, crit);
                    hitCount++;
                    Debug.Log($"  → 命中 {targetStats.profile.characterName}，造成 {damage:F0} 伤害" + (crit ? "（暴击）" : ""));
                }
            }
            return hitCount;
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
        public bool UpgradeSkill(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= equippedSkills.Length) return false;
            var skill = equippedSkills[slotIndex];
            if (skill == null) return false;
            if (skill.skillLevel >= skill.maxSkillLevel)
            {
                Debug.Log($"[技能升级] {skill.skillName} 已满级！");
                return false;
            }
            // 消耗：金币 = 当前等级*100，经验 = 当前等级*500
            int goldCost = skill.skillLevel * 100;
            long expCost = skill.skillLevel * 500;
            var p = stats.profile;
            if (p.gold < goldCost)
            {
                Debug.Log($"[技能升级] 金币不足，需 {goldCost}，当前 {p.gold}");
                return false;
            }
            if (p.realmExp < expCost)
            {
                Debug.Log($"[技能升级] 经验不足，需 {expCost}，当前 {p.realmExp}");
                return false;
            }
            p.gold -= goldCost;
            p.realmExp -= expCost;
            skill.skillLevel++;
            Debug.Log($"[技能升级] {skill.skillName} 升到 {skill.skillLevel} 级！（伤害+15%，冷却-5%）");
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
            goldCost = skill.skillLevel * 100;
            expCost = skill.skillLevel * 500;
        }
    }
}
