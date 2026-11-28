using System.Collections.Generic;
using System.Globalization;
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
        /// <summary>所属套装 ID（套装表_Set.csv 的 SAxx，空 = 不属于任何套装）</summary>
        public string setId = "";

        // ===== 运行时实例化（洗练用）=====
        // 装备模板是共享 ScriptableObject，直接改 baseBonus 会污染全部同类装备。
        // 因此穿戴/洗练时会克隆出一个不落盘的实例，实例指回模板，词条只写在实例上。
        [System.NonSerialized] public EquipmentData template;
        [System.NonSerialized] public List<string> polishAffixIds = new List<string>();

        public bool IsInstance => template != null;
        public EquipmentData TemplateOrSelf => template != null ? template : this;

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
                case EquipmentRarity.Epic:      return XiuXian.Core.UITheme.C("ui.c190"); // 紫色
                case EquipmentRarity.Legendary: return XiuXian.Core.UITheme.C("ui.c191");   // 金色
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

        /// <summary>洗练词条折算出的属性加成（模板上永远为空，只有实例才有）。</summary>
        public AttributeBonus GetPolishBonus()
        {
            var b = AttributeBonus.Zero;
            if (polishAffixIds == null) return b;
            foreach (var entry in polishAffixIds)
            {
                if (string.IsNullOrEmpty(entry)) continue;
                string id = entry;
                float val = 0f;
                int colon = entry.IndexOf(':');
                if (colon > 0)
                {
                    id = entry.Substring(0, colon);
                    float.TryParse(entry.Substring(colon + 1), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out val);
                }
                var row = XiuXian.Core.PolishTable.Get(id);
                if (row == null) continue;
                b = b + XiuXian.Core.PolishTable.ToBonus(row, val);
            }
            return b;
        }

        /// <summary>词条文本，如「锋锐+9 厚生+42」，供面板与 GM 显示。</summary>
        public string GetPolishText()
        {
            if (polishAffixIds == null || polishAffixIds.Count == 0) return "";
            var parts = new List<string>();
            foreach (var e in polishAffixIds)
            {
                var s = XiuXian.Core.PolishTable.Describe(e);
                if (!string.IsNullOrEmpty(s)) parts.Add(s);
            }
            return string.Join(" ", parts);
        }
    }
}
