using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 掉落权重表：StreamingAssets/掉落权重表_DropWeight.csv（ID,说明,值）
    /// 掉落明细（哪件装备、多少概率）在 装备掉落表_DropTable.csv / 掉落表_DropTable.csv；
    /// 这里放的是"全局权重"：精英化概率、双词缀概率、装备数值随机浮动区间。
    /// </summary>
    public static class DropWeightTable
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
            string p = Path.Combine(Application.streamingAssetsPath, "掉落权重表_DropWeight.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[掉落权重] 找不到 {p}，按代码兜底值");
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
            Debug.Log($"[掉落权重] 加载 {vals.Count} 项" + (bad > 0 ? $"，跳过 {bad} 行" : ""));
        }

        public static void Report()
        {
            Ensure();
            Debug.Log($"[掉落权重] 精英化 {(Value("elite_chance", 0.15f) * 100f):F0}%、双词缀 {(Value("elite_double_affix_chance", 0.22f) * 100f):F0}%、装备浮动 {Value("equip_roll_min", 0.9f):F2}~{Value("equip_roll_max", 1.1f):F2}，来源 掉落权重表_DropWeight.csv");
        }
    }
}
