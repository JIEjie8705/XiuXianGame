using UnityEngine;

namespace XiuXian.Data
{
    /// <summary>
    /// 装备数据模板（ScriptableObject），在 Unity 编辑器中创建具体装备资产
    /// 使用方法：Assets 右键 → Create → XiuXian → Equipment
    /// </summary>
    [CreateAssetMenu(fileName = "NewEquipment", menuName = "XiuXian/Equipment")]
    public class EquipmentData : ScriptableObject
    {
        [Header("基本信息")]
        public string equipmentName = "新装备";
        public string description = "";
        public Sprite icon;
        public EquipmentSlot slot;
        public EquipmentRarity rarity = EquipmentRarity.Common;

        [Header("基础属性加成")]
        public AttributeBonus baseBonus;

        [Header("境界要求")]
        public CultivationRealm requiredRealm = CultivationRealm.Mortal;
        public int requiredLevel = 1;

        [Header("经济")]
        public int sellPrice = 10;

        /// <summary>
        /// 获取品质颜色
        /// </summary>
        public Color GetRarityColor()
        {
            switch (rarity)
            {
                case EquipmentRarity.Common:    return Color.white;
                case EquipmentRarity.Uncommon:  return Color.green;
                case EquipmentRarity.Rare:      return Color.cyan;
                case EquipmentRarity.Epic:      return new Color(0.6f, 0.2f, 1f); // 紫色
                case EquipmentRarity.Legendary: return new Color(1f, 0.8f, 0f);   // 金色
                case EquipmentRarity.Mythic:    return Color.red;
                default: return Color.gray;
            }
        }

        /// <summary>
        /// 获取槽位中文名
        /// </summary>
        public string GetSlotName()
        {
            string[] names = { "武器", "头盔", "铠甲", "鞋子", "项链", "戒指", "法宝" };
            int idx = (int)slot;
            return idx < names.Length ? names[idx] : "未知";
        }

        /// <summary>
        /// 检查角色是否满足穿戴条件
        /// </summary>
        public bool CanEquip(CharacterProfile profile)
        {
            return profile.level >= requiredLevel && profile.realm >= requiredRealm;
        }
    }
}
