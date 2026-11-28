using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>洗练词条池（StreamingAssets/词条表_Polish.csv）</summary>
    public static class PolishTable
    {
        public class Row
        {
            public string id, name, stat, desc;
            public float min = 1f, max = 1f;
            public int weight = 10, minRarity;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "词条表_Polish.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[洗练] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 8) continue;
                var r = new Row
                {
                    id = c[0].Trim(),
                    name = c[1].Trim(),
                    stat = c[2].Trim().ToLowerInvariant(),
                    min = Num(c[3], 1f),
                    max = Num(c[4], 1f),
                    weight = Mathf.Max(1, (int)Num(c[5], 10)),
                    minRarity = (int)Num(c[6], 0),
                    desc = c[7].Trim(),
                };
                if (string.IsNullOrEmpty(r.id)) continue;
                if (r.max < r.min) r.max = r.min;
                rows.Add(r);
            }
            Debug.Log($"[洗练] 加载 {rows.Count} 条词条");
        }

        public static Row Get(string id)
        {
            Ensure();
            foreach (var r in rows) if (r.id == id) return r;
            return null;
        }

        /// <summary>按品质权重抽一条词条，exclude 里的 id 不再重复出现。</summary>
        public static Row RollOne(int rarity, HashSet<string> exclude)
        {
            Ensure();
            int total = 0;
            foreach (var r in rows)
            {
                if (r.minRarity > rarity) continue;
                if (exclude != null && exclude.Contains(r.id)) continue;
                total += r.weight;
            }
            if (total <= 0) return null;

            int pick = UnityEngine.Random.Range(0, total);
            foreach (var r in rows)
            {
                if (r.minRarity > rarity) continue;
                if (exclude != null && exclude.Contains(r.id)) continue;
                pick -= r.weight;
                if (pick < 0) return r;
            }
            return null;
        }

        /// <summary>把词条数值折算成属性加成。</summary>
        public static XiuXian.Data.AttributeBonus ToBonus(Row r, float value)
        {
            var b = XiuXian.Data.AttributeBonus.Zero;
            if (r == null) return b;
            switch (r.stat)
            {
                case "attack": b.attack += value; break;
                case "defense": b.defense += value; break;
                case "maxhealth": b.maxHealth += value; break;
                case "maxmana": b.maxMana += value; break;
                case "speed": b.speed += value; break;
                case "critrate": b.critRate += value; break;
                case "critdamage": b.critDamage += value; break;
                case "cultivationspeed": b.cultivationSpeed += value; break;
            }
            return b;
        }

        /// <summary>词条显示用短名（锋锐 / 会心…）。</summary>
        public static string Describe(string affixEntry)
        {
            if (string.IsNullOrEmpty(affixEntry)) return "";
            string id = affixEntry;
            float val = 0f;
            int colon = affixEntry.IndexOf(':');
            if (colon > 0)
            {
                id = affixEntry.Substring(0, colon);
                float.TryParse(affixEntry.Substring(colon + 1), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out val);
            }
            var r = Get(id);
            if (r == null) return affixEntry;
            string v = val >= 1f ? val.ToString("F0") : val.ToString("F2");
            if (r.stat == "critrate" || r.stat == "cultivationspeed") v = (val * 100f).ToString("F1") + "%";
            return $"{r.name}+{v}";
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }

    /// <summary>洗练配置（StreamingAssets/洗练配置_PolishConfig.csv）：按品质决定词条条数与灵石消耗</summary>
    public static class PolishConfigTable
    {
        public class Row
        {
            public int rarity, count, cost;
            public string desc;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "洗练配置_PolishConfig.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[洗练] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 3) continue;
                rows.Add(new Row
                {
                    rarity = (int)Num(c[0], 0),
                    count = Mathf.Max(0, (int)Num(c[1], 0)),
                    cost = Mathf.Max(0, (int)Num(c[2], 0)),
                    desc = c.Length > 3 ? c[3].Trim() : "",
                });
            }
            Debug.Log($"[洗练] 加载 {rows.Count} 档洗练配置");
        }

        public static Row Get(int rarity)
        {
            Ensure();
            foreach (var r in rows) if (r.rarity == rarity) return r;
            return null;
        }

        public static int Count(int rarity) { var r = Get(rarity); return r != null ? r.count : 0; }
        public static int Cost(int rarity) { var r = Get(rarity); return r != null ? r.cost : 0; }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }
}
