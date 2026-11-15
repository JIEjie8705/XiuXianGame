using UnityEngine;

namespace XiuXian.Data
{
    /// <summary>
    /// 通用物品数据模板（ScriptableObject）
    /// 使用方法：Assets 右键 → Create → XiuXian → Item
    /// </summary>
    [CreateAssetMenu(fileName = "NewItem", menuName = "XiuXian/Item")]
    public class ItemData : ScriptableObject
    {
        [Header("基本信息")]
        public string itemName = "新物品";
        public string description = "";
        public Sprite icon;
        public ItemType itemType = ItemType.Consumable;
        public int maxStack = 99;

        [Header("消耗品属性")]
        public ConsumableType consumableType;
        public float restoreAmount = 50f;       // 恢复量（血/蓝）
        public float effectDuration = 0f;       // 效果持续时间（0=瞬间）

        [Header("修炼属性")]
        public long cultivationExpGain = 0;     // 使用获得的修为
        public float breakthroughBonus = 0f;    // 突破成功率加成

        [Header("经济")]
        public int buyPrice = 100;
        public int sellPrice = 10;

        [Header("装备物品专用")]
        public EquipmentData linkedEquipment; // itemType 为 Equipment 时指向对应装备模板

        /// <summary>
        /// 是否为可堆叠物品
        /// </summary>
        public bool IsStackable => itemType != ItemType.Equipment;
    }
}
