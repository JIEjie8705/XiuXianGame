using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 经济数值表：StreamingAssets/经济表_Economy.csv（ID,说明,值）
    /// 覆盖：灵石强化的花费曲线、成功率曲线、降级门槛，以及分解返还（分解返还_Dismantle.csv）。
    /// </summary>
    public static class EconomyTable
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

        public static int Int(string id, int fallback)
        {
            return Mathf.RoundToInt(Value(id, fallback));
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
            string p = Path.Combine(Application.streamingAssetsPath, "经济表_Economy.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[经济] 找不到 {p}，全部按代码兜底值");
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
            Debug.Log($"[经济] 加载 {vals.Count} 项" + (bad > 0 ? $"，跳过 {bad} 行" : ""));
        }

        public static void Report()
        {
            Ensure();
            Debug.Log($"[经济] 经济数值 {vals.Count} 项、分解返还 {DismantleTable.Count} 档，来源 经济表_Economy.csv / 分解返还_Dismantle.csv");
        }
    }

    /// <summary>
    /// 分解返还表：StreamingAssets/分解返还_Dismantle.csv（品级,灵石,铁矿,铜矿）
    /// 品级用枚举名：Common / Uncommon / Rare / Epic / Legendary。
    /// </summary>
    public static class DismantleTable
    {
        public struct Yield
        {
            public int stone;
            public int iron;
            public int copper;
        }

        static Dictionary<string, Yield> table;

        public static int Count { get { Ensure(); return table.Count; } }

        public static Yield Get(string rarity, int stone, int iron, int copper)
        {
            Ensure();
            Yield y;
            if (!string.IsNullOrEmpty(rarity) && table.TryGetValue(rarity.Trim(), out y)) return y;
            return new Yield { stone = stone, iron = iron, copper = copper };
        }

        public static void Reload()
        {
            table = null;
            Ensure();
        }

        static void Ensure()
        {
            if (table == null) Load();
        }

        static void Load()
        {
            table = new Dictionary<string, Yield>(System.StringComparer.OrdinalIgnoreCase);
            string p = Path.Combine(Application.streamingAssetsPath, "分解返还_Dismantle.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[经济] 找不到 {p}，分解返还按代码兜底");
                return;
            }

            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 4) continue;
                int st, ir, co;
                if (!int.TryParse(c[1].Trim(), out st)) continue;
                if (!int.TryParse(c[2].Trim(), out ir)) continue;
                if (!int.TryParse(c[3].Trim(), out co)) continue;
                table[c[0].Trim()] = new Yield { stone = st, iron = ir, copper = co };
            }
            Debug.Log($"[经济] 加载 {table.Count} 档分解返还");
        }
    }
}
