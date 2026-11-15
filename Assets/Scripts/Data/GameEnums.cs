using UnityEngine;

/// <summary>
/// 游戏中所有枚举类型的统一定义
/// </summary>
namespace XiuXian.Data
{
    // ====== 修仙境界 ======
    public enum CultivationRealm
    {
        Mortal = 0,         // 凡人
        QiRefining = 1,     // 炼气期
        Foundation = 2,     // 筑基期
        CoreFormation = 3,  // 结丹期
        NascentSoul = 4,    // 元婴期
        SpiritSevering = 5, // 化神期
        VoidRefining = 6,   // 炼虚期
        BodyIntegration = 7,// 合体期
        Mahayana = 8,       // 大乘期
        Tribulation = 9,    // 渡劫期
        Immortal = 10       // 仙人
    }

    // 每个境界内的小阶段
    public enum RealmStage
    {
        Early = 0,      // 初期
        Middle = 1,     // 中期
        Late = 2,       // 后期
        Peak = 3        // 大圆满
    }

    // ====== 装备系统 ======
    public enum EquipmentSlot
    {
        Weapon,     // 武器
        Helmet,     // 头盔
        Armor,      // 铠甲
        Boots,      // 鞋子
        Necklace,   // 项链
        Ring,       // 戒指
        Accessory   // 法宝/饰品
    }

    /// <summary>
    /// 装备槽位中文文案（运行时代码可用）
    /// </summary>
    public static class EquipmentSlotExtensions
    {
        private static readonly string[] Names = { "武器", "头盔", "铠甲", "鞋子", "项链", "戒指", "法宝" };

        public static string GetName(this EquipmentSlot slot)
        {
            int i = (int)slot;
            return i >= 0 && i < Names.Length ? Names[i] : "未知";
        }
    }

    public enum EquipmentRarity
    {
        Common,     // 凡品（白色）
        Uncommon,   // 良品（绿色）
        Rare,       // 精品（蓝色）
        Epic,       // 极品（紫色）
        Legendary,  // 仙品（金色）
        Mythic      // 神品（红色）
    }

    // ====== 物品系统 ======
    public enum ItemType
    {
        Consumable,     // 消耗品（丹药、食物）
        Equipment,      // 装备
        Material,       // 材料
        QuestItem,      // 任务物品
        CultivationItem // 修炼用品（功法书、灵石）
    }

    public enum ConsumableType
    {
        HealthPotion,       // 回血丹
        ManaPotion,         // 回蓝丹
        ExperiencePill,     // 经验丹
        BreakthroughPill,   // 突破丹
        CultivationPill     // 修为丹
    }

    // ====== 角色职业 ======
    public enum CharacterClass
    {
        Swordsman,  // 剑修
        Mage,       // 法修
        Body,       // 体修
        Alchemist,  // 丹修
        Talisman    // 符修
    }

    // ====== 技能系统 ======
    public enum SkillType
    {
        Active,     // 主动技能
        Passive,    // 被动技能
        Ultimate    // 大招/绝技
    }

    public enum DamageType
    {
        Physical,   // 物理伤害
        Magical,    // 法术伤害
        True        // 真实伤害
    }

    public enum Element
    {
        None,       // 无属性
        Metal,      // 金
        Wood,       // 木
        Water,      // 水
        Fire,       // 火
        Earth,      // 土
        Lightning,  // 雷
        Wind,       // 风
        Ice         // 冰
    }

    // ====== 辅助结构体 ======
    [System.Serializable]
    public struct AttributeBonus
    {
        public float maxHealth;
        public float maxMana;
        public float attack;
        public float defense;
        public float speed;
        public float critRate;       // 暴击率
        public float critDamage;     // 暴击伤害
        public float cultivationSpeed; // 修炼速度加成

        public static AttributeBonus Zero => new AttributeBonus();

        public static AttributeBonus operator +(AttributeBonus a, AttributeBonus b)
        {
            return new AttributeBonus
            {
                maxHealth = a.maxHealth + b.maxHealth,
                maxMana = a.maxMana + b.maxMana,
                attack = a.attack + b.attack,
                defense = a.defense + b.defense,
                speed = a.speed + b.speed,
                critRate = a.critRate + b.critRate,
                critDamage = a.critDamage + b.critDamage,
                cultivationSpeed = a.cultivationSpeed + b.cultivationSpeed
            };
        }
    }

    // ====== 货币类型 ======
    public enum CurrencyType
    {
        Gold,       // 金币
        SpiritStone // 灵石
    }

    public static class CurrencyTypeExtensions
    {
        public static string GetName(this CurrencyType c)
        {
            return c == CurrencyType.Gold ? "金币" : "灵石";
        }
    }

    // ====== 境界中文文案（运行时代码可用） ======
    /// <summary>
    /// 境界中文文案（运行时代码可用）
    /// </summary>
    public static class RealmEnumExtensions
    {
        private static readonly string[] Names =
        {
            "凡人", "炼气期", "筑基期", "结丹期", "元婴期",
            "化神期", "炼虚期", "合体期", "大乘期", "渡劫期", "仙人"
        };

        private static readonly string[] Descriptions =
        {
            "尚未踏入修行之门的普通人", "引气入体，初窥门径", "筑就道基，仙路初成",
            "凝结金丹，寿元大增", "元婴出窍，夺舍重生", "神识化形，可斩鬼神",
            "触摸虚空法则之力", "法体合一，圆融无碍", "大乘圆满，只欠一步",
            "天劫加身，九死一生", "飞升成仙，逍遥天地"
        };

        public static string GetName(this CultivationRealm realm)
        {
            int i = (int)realm;
            return i >= 0 && i < Names.Length ? Names[i] : "未知境界";
        }

        public static string GetDescription(this CultivationRealm realm)
        {
            int i = (int)realm;
            return i >= 0 && i < Descriptions.Length ? Descriptions[i] : "神秘境界";
        }
    }
}
