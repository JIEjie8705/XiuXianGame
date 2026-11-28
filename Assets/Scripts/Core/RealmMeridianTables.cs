using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>境界演出参数表（StreamingAssets/境界演出表_RealmFx.csv），按境界索引取一套演出参数。</summary>
    public static class RealmFxTable
    {
        public class Row
        {
            public int realm;
            public string name = "", sound = "breakthrough", desc = "";
            public float zoom = 0.8f, zoomIn = 0.25f;
            public int bolts = 3;
            public float interval = 0.16f, shake = 0.35f, flash = 0.4f, stop = 0.05f, pillar = 1.2f;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "境界演出表_RealmFx.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[境界演出] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 11) continue;
                var r = new Row
                {
                    realm = (int)Num(c[0], 0),
                    name = c[1].Trim(),
                    zoom = Num(c[2], 0.8f),
                    zoomIn = Num(c[3], 0.25f),
                    bolts = Mathf.Max(1, (int)Num(c[4], 3)),
                    interval = Num(c[5], 0.16f),
                    shake = Num(c[6], 0.35f),
                    flash = Num(c[7], 0.4f),
                    stop = Num(c[8], 0.05f),
                    pillar = Num(c[9], 1.2f),
                    sound = c[10].Trim(),
                    desc = c.Length > 11 ? c[11].Trim() : "",
                };
                rows.Add(r);
            }
            Debug.Log($"[境界演出] 加载 {rows.Count} 档境界演出");
        }

        /// <summary>取该境界的参数；表里没有就退到不高于它且最接近的一档，再不行用默认。</summary>
        public static Row Get(int realm)
        {
            Ensure();
            Row best = null;
            foreach (var r in rows)
            {
                if (r.realm == realm) return r;
                if (r.realm <= realm && (best == null || r.realm > best.realm)) best = r;
            }
            if (best != null) return best;
            if (rows.Count > 0) return rows[0];
            return new Row();
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }

    /// <summary>经脉穴位表（StreamingAssets/经脉表_Meridian.csv）：前置链 + 境界门槛 + 修为/灵石消耗 + 属性加成。</summary>
    public static class MeridianTable
    {
        public class Row
        {
            public string id, name, meridian, prev, stat, desc;
            public int realm;
            public long expCost, stoneCost;
            public float value;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "经脉表_Meridian.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[经脉] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 9) continue;
                rows.Add(new Row
                {
                    id = c[0].Trim(),
                    name = c[1].Trim(),
                    meridian = c[2].Trim(),
                    prev = c[3].Trim(),
                    realm = (int)Num(c[4], 0),
                    expCost = (long)Num(c[5], 0),
                    stoneCost = (long)Num(c[6], 0),
                    stat = c[7].Trim().ToLowerInvariant(),
                    value = Num(c[8], 1f),
                    desc = c.Length > 9 ? c[9].Trim() : "",
                });
            }
            Debug.Log($"[经脉] 加载 {rows.Count} 个穴位");
        }

        public static Row Get(string id)
        {
            Ensure();
            foreach (var r in rows) if (r.id == id) return r;
            return null;
        }

        public static XiuXian.Data.AttributeBonus ToBonus(Row r)
        {
            var b = XiuXian.Data.AttributeBonus.Zero;
            if (r == null) return b;
            switch (r.stat)
            {
                case "attack": b.attack += r.value; break;
                case "defense": b.defense += r.value; break;
                case "maxhealth": b.maxHealth += r.value; break;
                case "maxmana": b.maxMana += r.value; break;
                case "speed": b.speed += r.value; break;
                case "critrate": b.critRate += r.value; break;
                case "critdamage": b.critDamage += r.value; break;
                case "cultivationspeed": b.cultivationSpeed += r.value; break;
            }
            return b;
        }

        public static string StatText(Row r)
        {
            if (r == null) return "";
            string v = r.stat == "critrate" || r.stat == "cultivationspeed"
                ? (r.value * 100f).ToString("F1") + "%"
                : r.value.ToString("F0");
            switch (r.stat)
            {
                case "attack": return "攻击+" + v;
                case "defense": return "防御+" + v;
                case "maxhealth": return "气血+" + v;
                case "maxmana": return "法力+" + v;
                case "speed": return "移速+" + v;
                case "critrate": return "暴击+" + v;
                case "critdamage": return "暴伤+" + v;
                case "cultivationspeed": return "修炼+" + v;
            }
            return r.stat + "+" + v;
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }
}
