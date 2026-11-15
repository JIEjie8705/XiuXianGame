using System;
using UnityEngine;

namespace XiuXian.Craft
{
    /// <summary>工作台类型：丹炉炼丹，器台炼器。</summary>
    public enum CraftStation { Furnace, Forge }

    /// <summary>一条配方所需的材料（物品名 + 数量，按名从物品库解析）。</summary>
    [Serializable]
    public class CraftMaterial
    {
        public string itemName;
        public int count = 1;

        public CraftMaterial() { }
        public CraftMaterial(string itemName, int count)
        {
            this.itemName = itemName;
            this.count = count;
        }

        public string Describe()
        {
            return itemName + " x" + Mathf.Max(1, count);
        }
    }

    /// <summary>一条炼制配方。</summary>
    [Serializable]
    public class CraftRecipe
    {
        public string recipeId;
        public string title;
        public CraftStation station;
        public CraftMaterial[] materials;
        public string resultItemName;
        public int resultCount = 1;
        [Range(0.05f, 1f)]
        public float successChance = 0.8f;
        public string description;

        /// <summary>材料合计所需灵石数（失败时按一半返还）。</summary>
        public int SpiritStoneCost()
        {
            int total = 0;
            if (materials != null)
                foreach (var m in materials)
                    if (m != null && m.itemName == "灵石") total += Mathf.Max(1, m.count);
            return total;
        }

        public string MaterialsText()
        {
            if (materials == null || materials.Length == 0) return "无";
            var parts = new string[materials.Length];
            for (int i = 0; i < materials.Length; i++) parts[i] = materials[i].Describe();
            return string.Join("　", parts);
        }
    }
}
