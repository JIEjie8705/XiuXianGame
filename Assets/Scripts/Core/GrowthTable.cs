using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 成长数值表：StreamingAssets/成长表_Growth.csv
    /// 表结构：ID,说明,值
    /// 覆盖：境界内每级经验曲线、打坐修炼速度、渡劫成功率、死亡修为惩罚。
    /// </summary>
    public static class GrowthTable
    {
        static Dictionary<string, float> vals;

        public static int Count { get { Ensure(); return vals.Count; } }

        public static float Value(string id, float fallback)
        {
            Ensure();
            float v;
            if (vals.TryGetValue(id, out v)) return v;
            return fallback;
        }

        public static long Long(string id, long fallback)
        {
            return (long)Value(id, (float)fallback);
        }

        public static void Reload()
        {
            vals = null;
            Ensure();
        }

        static void Ensure()
        {
            if (vals == null) Load();
        }

        static void Load()
        {
            vals = new Dictionary<string, float>(System.StringComparer.Ordinal);
            string p = Path.Combine(Application.streamingAssetsPath, "成长表_Growth.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[成长] 找不到 {p}，全部按代码兜底值");
                return;
            }

            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            int bad = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 3) { bad++; continue; }
                float v;
                if (!float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { bad++; continue; }
                vals[c[0].Trim()] = v;
            }
            Debug.Log($"[成长] 加载 {vals.Count} 项" + (bad > 0 ? $"，跳过 {bad} 行" : ""));
        }

        public static void Report()
        {
            Ensure();
            Debug.Log($"[成长] 成长数值 {vals.Count} 项，来源 成长表_Growth.csv");
        }
    }
}
