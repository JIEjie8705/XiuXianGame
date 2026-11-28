using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Combat
{
    /// <summary>
    /// 五行相克：金克木、木克土、土克水、水克火、火克金。
    /// 克制 ×1.5，被克 ×0.7，同属性/无属性 ×1.0。
    /// 雷/风/冰作为延伸属性：只对各自弱点加成 ×1.2，不参与五行循环。
    /// </summary>
    public static class ElementSystem
    {
        // 倍率不再写死：读 战斗表_Combat.csv（缺表时用下面的兜底值）
        public static float AdvantageMul { get { return XiuXian.Core.CombatTable.Value("elem_advantage", 1.5f); } }
        public static float DisadvantageMul { get { return XiuXian.Core.CombatTable.Value("elem_disadvantage", 0.7f); } }
        public static float ExtensionMul { get { return XiuXian.Core.CombatTable.Value("elem_extension", 1.2f); } }

        /// <summary>CSV 里的中文/英文元素名 → 枚举</summary>
        public static Element Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return Element.None;
            switch (s.Trim())
            {
                case "金": case "Metal": return Element.Metal;
                case "木": case "Wood": return Element.Wood;
                case "水": case "Water": return Element.Water;
                case "火": case "Fire": return Element.Fire;
                case "土": case "Earth": return Element.Earth;
                case "雷": case "Lightning": return Element.Lightning;
                case "风": case "Wind": return Element.Wind;
                case "冰": case "Ice": return Element.Ice;
                default: return Element.None;
            }
        }

        /// <summary>枚举 → 中文名（UI / 日志用）</summary>
        public static string GetName(Element e)
        {
            switch (e)
            {
                case Element.Metal: return "金";
                case Element.Wood: return "木";
                case Element.Water: return "水";
                case Element.Fire: return "火";
                case Element.Earth: return "土";
                case Element.Lightning: return "雷";
                case Element.Wind: return "风";
                case Element.Ice: return "冰";
                default: return "无";
            }
        }

        /// <summary>元素代表色（飘字/光效用）</summary>
        public static Color GetColor(Element e)
        {
            switch (e)
            {
                case Element.Metal: return XiuXian.Core.UITheme.C("ui.c035");   // 金黄
                case Element.Wood: return XiuXian.Core.UITheme.C("pal.fx_green");    // 草绿
                case Element.Water: return XiuXian.Core.UITheme.C("pal.fx_blue");  // 水蓝
                case Element.Fire: return XiuXian.Core.UITheme.C("ui.c020");       // 橙红
                case Element.Earth: return XiuXian.Core.UITheme.C("ui.c036");    // 土黄
                case Element.Lightning: return XiuXian.Core.UITheme.C("ui.c139");   // 电紫
                case Element.Wind: return XiuXian.Core.UITheme.C("ui.c140");    // 青白
                case Element.Ice: return XiuXian.Core.UITheme.C("pal.fx_ice");        // 冰蓝
                default: return Color.white;
            }
        }

        /// <summary>a 是否克制 b（五行循环）</summary>
        public static bool Beats(Element a, Element b)
        {
            if (a == Element.Metal) return b == Element.Wood;
            if (a == Element.Wood) return b == Element.Earth;
            if (a == Element.Earth) return b == Element.Water;
            if (a == Element.Water) return b == Element.Fire;
            if (a == Element.Fire) return b == Element.Metal;
            return false;
        }

        /// <summary>延伸属性对弱点的加成</summary>
        static bool ExtensionBeats(Element a, Element b)
        {
            if (a == Element.Lightning) return b == Element.Wood;
            if (a == Element.Wind) return b == Element.Earth;
            if (a == Element.Ice) return b == Element.Fire;
            return false;
        }

        /// <summary>
        /// 攻击元素 × 防御方元素 → 伤害倍率
        /// </summary>
        public static float GetMultiplier(Element attack, Element defend)
        {
            if (attack == Element.None || defend == Element.None) return 1f;
            if (attack == defend) return 1f;

            if (Beats(attack, defend)) return AdvantageMul;
            if (Beats(defend, attack)) return DisadvantageMul;
            if (ExtensionBeats(attack, defend)) return ExtensionMul;
            if (ExtensionBeats(defend, attack)) return Mathf.Lerp(1f, DisadvantageMul, 0.4f); // 轻微不利
            return 1f;
        }

        /// <summary>倍率对应的飘字文案（1.0 时返回空）</summary>
        public static string GetHint(float mul)
        {
            if (mul >= AdvantageMul) return "克制";
            if (mul >= ExtensionMul) return "压制";
            if (mul < 1f) return "抵抗";
            return null;
        }
    }
}
