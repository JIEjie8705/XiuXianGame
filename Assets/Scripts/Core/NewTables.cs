using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>天候表（StreamingAssets/天候表_Weather.csv）</summary>
    public static class WeatherTable
    {
        public class Row
        {
            public string id, name, desc;
            public int weight = 10;
            public float duration = 90f;
            public float cultMul = 1f;
            public float detectMul = 1f;
            public float lightIntensity = 1f;
            public float fogDensity = 0f;
            public Color fogColor = Color.white;
            public int tideWaveBonus = 0;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "天候表_Weather.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[天候] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 10) continue;
                var r = new Row
                {
                    id = c[0].Trim(), name = c[1].Trim(),
                    weight = Mathf.Max(1, (int)Num(c[2], 10)),
                    duration = Mathf.Max(10f, Num(c[3], 90)),
                    cultMul = Num(c[4], 1f), detectMul = Num(c[5], 1f),
                    lightIntensity = Num(c[6], 1f), fogDensity = Num(c[7], 0f),
                    fogColor = ParseColor(c[8]),
                    tideWaveBonus = (int)Num(c[9], 0),
                    desc = c.Length > 10 ? c[10].Trim() : "",
                };
                if (string.IsNullOrEmpty(r.id)) continue;
                rows.Add(r);
            }
            Debug.Log($"[天候] 加载 {rows.Count} 种天候");
        }

        public static Row RollRandom(string excludeId)
        {
            Ensure();
            if (rows.Count == 0) return null;
            int total = 0;
            foreach (var r in rows) if (r.id != excludeId) total += r.weight;
            if (total <= 0) return rows[0];
            int pick = UnityEngine.Random.Range(0, total);
            foreach (var r in rows)
            {
                if (r.id == excludeId) continue;
                pick -= r.weight;
                if (pick < 0) return r;
            }
            return rows[rows.Count - 1];
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }

        static Color ParseColor(string hex)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c)) return c;
            return Color.white;
        }
    }

    /// <summary>Boss 阶段表（StreamingAssets/Boss阶段表_BossPhase.csv）</summary>
    public static class BossPhaseTable
    {
        public class Row
        {
            public string id, name, type, monster, desc;
            public float hpPercent = 50f;
            public float val1, val2;
            public int count;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "Boss阶段表_BossPhase.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[Boss阶段] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 8) continue;
                var r = new Row
                {
                    id = c[0].Trim(), name = c[1].Trim(),
                    hpPercent = Num(c[2], 50f), type = c[3].Trim(),
                    val1 = Num(c[4], 0f), val2 = Num(c[5], 0f),
                    monster = c[6].Trim(),
                    count = (int)Num(c[7], 0f),
                    desc = c.Length > 8 ? c[8].Trim() : "",
                };
                rows.Add(r);
            }
            rows.Sort((a, b) => b.hpPercent.CompareTo(a.hpPercent));
            Debug.Log($"[Boss阶段] 加载 {rows.Count} 个阶段");
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }

    /// <summary>套装表（StreamingAssets/套装表_Set.csv），同一套装按件数阈值多行</summary>
    public static class SetTable
    {
        public class Row
        {
            public string setId, setName, desc;
            public int pieces = 2;
            public float attack, defense, hp, crit, cult;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "套装表_Set.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[套装] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 8) continue;
                rows.Add(new Row
                {
                    setId = c[0].Trim(), setName = c[1].Trim(),
                    pieces = (int)Num(c[2], 2),
                    attack = Num(c[3], 0f), defense = Num(c[4], 0f),
                    hp = Num(c[5], 0f), crit = Num(c[6], 0f), cult = Num(c[7], 0f),
                    desc = c.Length > 8 ? c[8].Trim() : "",
                });
            }
            Debug.Log($"[套装] 加载 {rows.Count} 条套装效果");
        }

        /// <summary>按已穿戴件数汇总套装加成，并输出已激活的套装说明</summary>
        public static XiuXian.Data.AttributeBonus Collect(Dictionary<string, int> counts, List<string> activated)
        {
            var total = XiuXian.Data.AttributeBonus.Zero;
            Ensure();
            if (counts == null) return total;
            foreach (var r in rows)
            {
                if (!counts.TryGetValue(r.setId, out var have) || have < r.pieces) continue;
                total.attack += r.attack;
                total.defense += r.defense;
                total.maxHealth += r.hp;
                total.critRate += r.crit;
                total.cultivationSpeed += r.cult;
                if (activated != null) activated.Add($"{r.setName}{r.pieces}件：{r.desc}");
            }
            return total;
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }

    /// <summary>秘境爬塔层数表（StreamingAssets/秘境层数表_Abyss.csv）</summary>
    public static class AbyssTable
    {
        public class Row
        {
            public int floor;
            public string monster, itemName, desc;
            public int count = 1, levelBonus, stones, itemCount;
            public float hpMul = 0.3f, atkMul = 0.8f, radius = 8f, eliteChance;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "秘境层数表_Abyss.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[爬塔] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 11) continue;
                rows.Add(new Row
                {
                    floor = (int)Num(c[0], 0), monster = c[1].Trim(),
                    count = Mathf.Max(1, (int)Num(c[2], 1)),
                    hpMul = Num(c[3], 0.3f), atkMul = Num(c[4], 0.8f),
                    radius = Num(c[5], 8f), eliteChance = Num(c[6], 0f),
                    levelBonus = (int)Num(c[7], 0),
                    stones = (int)Num(c[8], 0),
                    itemName = c[9].Trim(), itemCount = (int)Num(c[10], 0),
                    desc = c.Length > 11 ? c[11].Trim() : "",
                });
            }
            rows.Sort((a, b) => a.floor.CompareTo(b.floor));
            Debug.Log($"[爬塔] 加载 {rows.Count} 层");
        }

        public static Row Get(int floor)
        {
            Ensure();
            foreach (var r in rows) if (r.floor == floor) return r;
            return null;
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }

    /// <summary>离线收益表（StreamingAssets/离线收益表_Offline.csv）</summary>
    public static class OfflineTable
    {
        public static long CultPerHour = 600;
        public static int StonesPerHour = 120;
        public static float CapHours = 8f;
        public static float MinMinutes = 5f;
        public static string Desc = "";

        static bool loaded;
        public static void Reload() { loaded = false; }
        public static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            string p = Path.Combine(Application.streamingAssetsPath, "离线收益表_Offline.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[离线] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            if (lines.Length < 2) return;
            var c = lines[1].Split(',');
            if (c.Length < 4) return;
            long.TryParse(c[0].Trim(), out CultPerHour);
            int.TryParse(c[1].Trim(), out StonesPerHour);
            float.TryParse(c[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out CapHours);
            float.TryParse(c[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out MinMinutes);
            Desc = c.Length > 4 ? c[4].Trim() : "";
        }
    }

    /// <summary>技能升级表（StreamingAssets/技能升级表_SkillUpgrade.csv）</summary>
    public static class SkillUpgradeTable
    {
        public class Row
        {
            public int level;
            public int gold, exp;
            public float damageMul = 1f, cdMul = 1f;
            public string desc;
        }

        static List<Row> rows;
        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "技能升级表_SkillUpgrade.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[技能升级] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 5) continue;
                rows.Add(new Row
                {
                    level = (int)Num(c[0], 2),
                    gold = (int)Num(c[1], 0), exp = (int)Num(c[2], 0),
                    damageMul = Num(c[3], 1f), cdMul = Num(c[4], 1f),
                    desc = c.Length > 5 ? c[5].Trim() : "",
                });
            }
            rows.Sort((a, b) => a.level.CompareTo(b.level));
            Debug.Log($"[技能升级] 加载 {rows.Count} 级配置");
        }

        public static Row Get(int level)
        {
            Ensure();
            foreach (var r in rows) if (r.level == level) return r;
            return null;
        }

        public static float DamageMul(int level)
        {
            var r = Get(level);
            return r != null ? r.damageMul : 1f + (level - 1) * 0.3f;
        }

        public static float CdMul(int level)
        {
            var r = Get(level);
            return r != null ? r.cdMul : Mathf.Max(0.5f, 1f - (level - 1) * 0.05f);
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }
    }
}
