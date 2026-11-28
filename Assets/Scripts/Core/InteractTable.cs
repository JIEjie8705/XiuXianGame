using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 交互距离表：StreamingAssets/交互表_Interact.csv
    /// 表结构：ID,说明,距离
    /// 用法：InteractTable.Dist("dungeon_gate", 3f)；缺行时用调用方给的默认值。
    /// </summary>
    public static class InteractTable
    {
        static Dictionary<string, float> dists;

        public static int Count { get { Ensure(); return dists.Count; } }

        public static float Dist(string id, float fallback)
        {
            Ensure();
            float v;
            if (dists.TryGetValue(id, out v)) return v;
            Debug.LogWarning($"[交互] 缺行 {id}，用默认 {fallback}");
            return fallback;
        }

        public static void Reload()
        {
            dists = null;
            Ensure();
        }

        static void Ensure()
        {
            if (dists == null) Load();
        }

        static void Load()
        {
            dists = new Dictionary<string, float>(System.StringComparer.Ordinal);
            string p = Path.Combine(Application.streamingAssetsPath, "交互表_Interact.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[交互] 找不到 {p}");
                return;
            }

            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            int bad = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 3) { bad++; continue; }
                float d;
                if (!float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { bad++; continue; }
                dists[c[0].Trim()] = d;
            }
            Debug.Log($"[交互] 加载 {dists.Count} 条距离" + (bad > 0 ? $"，跳过 {bad} 行" : ""));
        }

        public static void Report()
        {
            Ensure();
            Debug.Log($"[交互] 交互距离 {dists.Count} 条，来源 交互表_Interact.csv");
        }
    }
}
