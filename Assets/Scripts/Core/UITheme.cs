using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// UI 主题色表：StreamingAssets/UI主题表_UITheme.csv
    /// 表结构：ID,名称,R,G,B,A,出现次数,使用位置
    /// 用法：UITheme.C("pal.gold")；缺行时回退到调用方给的 fallback（再不行给品红色，方便一眼看出漏配）。
    /// 颜色值一律 0~1（HDR 高亮允许 >1，例如 1.25）。
    /// </summary>
    public static class UITheme
    {
        static Dictionary<string, Color> colors;

        public static int Count { get { Ensure(); return colors.Count; } }

        public static Color C(string id)
        {
            return C(id, Color.magenta);
        }

        public static Color C(string id, Color fallback)
        {
            Ensure();
            Color c;
            if (colors.TryGetValue(id, out c)) return c;
            Debug.LogWarning($"[主题] 缺色 {id}，已用回退色");
            return fallback;
        }

        /// <summary>Color32 字面量替换用（内部同样按 0~1 解析）。</summary>
        public static Color32 C32(string id)
        {
            return C(id);
        }

        public static void Reload()
        {
            colors = null;
            Ensure();
        }

        static void Ensure()
        {
            if (colors == null) Load();
        }

        static void Load()
        {
            colors = new Dictionary<string, Color>(System.StringComparer.Ordinal);
            string p = Path.Combine(Application.streamingAssetsPath, "UI主题表_UITheme.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[主题] 找不到 {p}");
                return;
            }

            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            int bad = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 6) { bad++; continue; }
                float r, g, b, a;
                if (!float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out r) ||
                    !float.TryParse(c[3], NumberStyles.Float, CultureInfo.InvariantCulture, out g) ||
                    !float.TryParse(c[4], NumberStyles.Float, CultureInfo.InvariantCulture, out b))
                {
                    bad++;
                    continue;
                }
                if (!float.TryParse(c[5], NumberStyles.Float, CultureInfo.InvariantCulture, out a)) a = 1f;
                colors[c[0].Trim()] = new Color(r, g, b, a);
            }
            Debug.Log($"[主题] 加载 {colors.Count} 种颜色" + (bad > 0 ? $"，跳过 {bad} 行" : ""));
        }

        public static void Report()
        {
            Ensure();
            Debug.Log($"[主题] 主题色 {colors.Count} 种，来源 UI主题表_UITheme.csv");
        }
    }
}
