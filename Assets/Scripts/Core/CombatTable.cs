using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 战斗数值表：StreamingAssets/战斗表_Combat.csv
    /// 表结构：ID,说明,值
    /// 覆盖：伤害公式、五行倍率、移动/转身、怪物 AI 基础参数、打击顿帧。
    /// </summary>
    public static class CombatTable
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
            string p = Path.Combine(Application.streamingAssetsPath, "战斗表_Combat.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[战斗] 找不到 {p}，全部按代码兜底值");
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
            Debug.Log($"[战斗] 加载 {vals.Count} 项" + (bad > 0 ? $"，跳过 {bad} 行" : ""));
        }

        public static void Report()
        {
            Ensure();
            Debug.Log($"[战斗] 战斗数值 {vals.Count} 项，来源 战斗表_Combat.csv");
        }
    }
}
