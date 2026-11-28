using UnityEngine;

namespace XiuXian.Data
{
    /// <summary>
    /// 角色的完整属性档案，可序列化为存档数据
    /// </summary>
    [System.Serializable]
    public class CharacterProfile
    {
        [Header("基本信息")]
        public string characterName = "无名修士";
        public CharacterClass characterClass = CharacterClass.Swordsman;
        public int level = 1;                 // 当前境界内等级（1-9，封顶）
        public long experience = 0;           // 历史总经验（仅记录）
        public long realmExp = 0;             // 当前境界内积攒的经验（驱动 1-9 级）

        [Header("修炼信息")]
        public CultivationRealm realm = CultivationRealm.Mortal;
        public RealmStage stage = RealmStage.Early;
        public long cultivationPoints = 0; // 修为值

        [Header("基础属性")]
        public float maxHealth = 100f;
        public float currentHealth = 100f;
        public float maxMana = 50f;
        public float currentMana = 50f;
        public float attack = 10f;
        public float defense = 5f;
        public float speed = 5f;
        public float critRate = 0.05f;
        public float critDamage = 1.5f;

        [Header("修炼属性")]
        public float cultivationSpeed = 1f;      // 修炼速度倍率
        public float breakthroughChance = 0.5f;   // 突破成功率
        public string rootId = "";                // 灵根 ID（灵根表_Root.csv，旧档为空 = 无灵根）

        [Header("货币")]
        public long spiritStones = 0;             // 灵石
        public long gold = 0;                     // 金币
        public long jade = 0;                     // 灵玉

        /// <summary>
        /// 获取当前境界的中文名
        /// </summary>
        public string GetRealmName()
        {
            string[] realmNames = {
                "凡人", "炼气期", "筑基期", "结丹期", "元婴期",
                "化神期", "炼虚期", "合体期", "大乘期", "渡劫期", "仙人"
            };
            string[] stageNames = { "初期", "中期", "后期", "大圆满" };

            int idx = (int)realm;
            string name = idx < realmNames.Length ? realmNames[idx] : "未知";
            if (realm != CultivationRealm.Mortal && realm != CultivationRealm.Immortal)
            {
                name += stageNames[(int)stage];
            }
            return name;
        }

        // ============ 境界内 1-9 级（经验驱动）============

        /// <summary>
        /// 当前境界每升 1 级所需经验（境界越高需求越大）。
        /// 曲线参数来自 成长表_Growth.csv：exp_step_base × exp_realm_mul^境界。
        /// </summary>
        public long GetRealmLevelStepExp()
        {
            float b = XiuXian.Core.GrowthTable.Value("exp_step_base", 100f);
            float m = XiuXian.Core.GrowthTable.Value("exp_realm_mul", 3f);
            return (long)(b * Mathf.Pow(m, (int)realm));
        }

        /// <summary>当前境界内的等级（1-9，由境界内累计经验推导）。</summary>
        public int GetRealmLevel()
        {
            long step = GetRealmLevelStepExp();
            if (step <= 0) return 9;
            int lv = 1 + (int)(realmExp / step);
            return Mathf.Clamp(lv, 1, 9);
        }

        /// <summary>升到下一级所需经验；已满 9 级返回 0。</summary>
        public long GetExpToNextRealmLevel()
        {
            if (GetRealmLevel() >= 9) return 0;
            long step = GetRealmLevelStepExp();
            long nextLevelExp = GetRealmLevel() * step;
            long remain = nextLevelExp - realmExp;
            return remain > 0 ? remain : 0;
        }

        /// <summary>本境界升满 9 级（可突破）所需总经验。</summary>
        public long GetRealmExpForBreakthrough()
        {
            return GetRealmLevelStepExp() * 9;
        }

        /// <summary>旧接口兼容：返回下一级需求（满级时返回 int 上限，避免除零/误升级）。</summary>
        public long GetExpForNextLevel()
        {
            long toNext = GetExpToNextRealmLevel();
            return toNext > 0 ? toNext : long.MaxValue;
        }

        /// <summary>
        /// 获取突破到下一境界所需修为
        /// </summary>
        public long GetCultivationForBreakthrough()
        {
            return (long)(1000 * Mathf.Pow(3f, (int)realm));
        }

        /// <summary>
        /// 获取职业中文名
        /// </summary>
        public string GetClassName()
        {
            // 顺序必须与 CharacterClass 枚举一致（Swordsman/Mage/Body/Alchemist/Talisman），
            // 名字要与 技能表_Skills.csv 的「职业」列对齐，否则技能按职业筛选会一个都匹配不上
            string[] names = { "剑修", "法师", "体修", "医师", "符修" };
            int idx = (int)characterClass;
            return idx < names.Length ? names[idx] : "未知";
        }
    }
}
