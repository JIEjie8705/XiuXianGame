using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    static class CsvMini
    {
        public static string[] Lines(string file)
        {
            string p = Path.Combine(Application.streamingAssetsPath, file);
            if (!File.Exists(p))
            {
                Debug.LogWarning("[抽奖] 找不到 " + file);
                return null;
            }
            return File.ReadAllLines(p, System.Text.Encoding.UTF8);
        }

        public static float F(string s, float fb)
        {
            float v;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fb;
        }

        public static int I(string s, int fb)
        {
            int v;
            return int.TryParse(s, out v) ? v : fb;
        }

        public static long L(string s, long fb)
        {
            long v;
            return long.TryParse(s, out v) ? v : fb;
        }
    }

    /// <summary>抽奖/仙缘/档位 全部配置的读取入口（改 CSV 重进 Play 生效）。</summary>
    public static class GachaConfig
    {
        static Dictionary<string, float> vals;

        public static int Count { get { Ensure(); return vals.Count; } }

        public static float Value(string id, float fb)
        {
            Ensure();
            float v;
            return vals.TryGetValue(id, out v) ? v : fb;
        }

        public static int Int(string id, int fb) { return Mathf.RoundToInt(Value(id, fb)); }

        public static void Reload() { vals = null; Ensure(); }

        static void Ensure() { if (vals == null) Load(); }

        static void Load()
        {
            vals = new Dictionary<string, float>();
            var lines = CsvMini.Lines("抽奖配置_GachaConfig.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 3) continue;
                vals[c[0].Trim()] = CsvMini.F(c[2], 0f);
            }
            Debug.Log($"[抽奖] 配置 {vals.Count} 项");
        }
    }

    /// <summary>抽奖池_GachaPool.csv：pool_id,item_id,item_name,rarity,weight,is_limited,limit_per_player</summary>
    public static class GachaPoolTable
    {
        public class Row
        {
            public string poolId, itemId, itemName, rarity;
            public float weight;
            public bool limited;
            public int limit;
        }

        static List<Row> rows;

        public static int Count { get { Ensure(); return rows.Count; } }

        public static List<Row> Pool(string poolId)
        {
            Ensure();
            var list = new List<Row>();
            foreach (var r in rows) if (r.poolId == poolId) list.Add(r);
            return list;
        }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<Row>();
            var lines = CsvMini.Lines("抽奖池_GachaPool.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 7) continue;
                rows.Add(new Row
                {
                    poolId = c[0].Trim(),
                    itemId = c[1].Trim(),
                    itemName = c[2].Trim(),
                    rarity = c[3].Trim(),
                    weight = CsvMini.F(c[4], 0f),
                    limited = CsvMini.I(c[5], 0) == 1,
                    limit = CsvMini.I(c[6], 0),
                });
            }
            Debug.Log($"[抽奖] 奖池 {rows.Count} 条");
        }
    }

    /// <summary>仙缘等级_VipLevel.csv</summary>
    public static class VipLevelTable
    {
        public class Row
        {
            public int level;
            public long rechargeCny;          // 累计充值门槛（元）
            public int freeDraw;
            public float discount;
            public float offlineBonus, meditationBonus, buyBonus, pickupBonus;
            public int bagSlots;
            public int reviveFree;
            public string title;
        }

        static List<Row> rows;

        public static List<Row> All { get { Ensure(); return rows; } }

        public static int Count { get { Ensure(); return rows.Count; } }

        public static Row At(int level)
        {
            Ensure();
            Row best = rows.Count > 0 ? rows[0] : null;
            foreach (var r in rows)
            {
                if (r.level <= level) best = r;
                else break;
            }
            return best;
        }

        public static Row MaxLevelRow { get { Ensure(); return rows.Count > 0 ? rows[rows.Count - 1] : null; } }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<Row>();
            var lines = CsvMini.Lines("仙缘等级_VipLevel.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 11) continue;
                rows.Add(new Row
                {
                    level = CsvMini.I(c[0], 1),
                    rechargeCny = CsvMini.L(c[1], 0),
                    freeDraw = CsvMini.I(c[2], 0),
                    discount = CsvMini.F(c[3], 1f),
                    offlineBonus = CsvMini.F(c[4], 0f),
                    bagSlots = CsvMini.I(c[5], 0),
                    meditationBonus = CsvMini.F(c[6], 0f),
                    buyBonus = CsvMini.F(c[7], 0f),
                    pickupBonus = CsvMini.F(c[8], 0f),
                    reviveFree = CsvMini.I(c[9], 0),
                    title = c.Length > 10 ? c[10].Trim() : "",
                });
            }
            Debug.Log($"[仙缘] 充值等级表 {rows.Count} 档（按累计充值门槛升级）");
        }
    }

    /// <summary>仙缘礼包_VipGift.csv：level,lingyu,ticket,item_id,item_count</summary>
    public static class VipGiftTable
    {
        public class Row
        {
            public int level;
            public int lingyu, ticket, itemCount;
            public string itemId;
        }

        static List<Row> rows;

        public static Row At(int level)
        {
            Ensure();
            foreach (var r in rows) if (r.level == level) return r;
            return null;
        }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<Row>();
            var lines = CsvMini.Lines("仙缘礼包_VipGift.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 5) continue;
                rows.Add(new Row
                {
                    level = CsvMini.I(c[0], 1),
                    lingyu = CsvMini.I(c[1], 0),
                    ticket = CsvMini.I(c[2], 0),
                    itemId = c[3].Trim(),
                    itemCount = CsvMini.I(c[4], 0),
                });
            }
            Debug.Log($"[仙缘] 礼包 {rows.Count} 档");
        }
    }

    /// <summary>充值档位_ShopTier.csv</summary>
    public static class ShopTierTable
    {
        public class Row
        {
            public string id, label;
            public int priceCny, baseLingyu;
            public float bonusRate;
            public bool firstDouble;
        }

        static List<Row> rows;

        public static List<Row> All { get { Ensure(); return rows; } }

        public static int Count { get { Ensure(); return rows.Count; } }

        public static int Arrive(Row r) { return Mathf.RoundToInt(r.baseLingyu * (1f + r.bonusRate)); }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<Row>();
            var lines = CsvMini.Lines("充值档位_ShopTier.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 6) continue;
                rows.Add(new Row
                {
                    id = c[0].Trim(),
                    priceCny = CsvMini.I(c[1], 0),
                    baseLingyu = CsvMini.I(c[2], 0),
                    bonusRate = CsvMini.F(c[3], 0f),
                    firstDouble = CsvMini.I(c[4], 0) == 1,
                    label = c[5].Trim(),
                });
            }
            Debug.Log($"[仙缘] 充值档位 {rows.Count} 档");
        }
    }

    /// <summary>碎片兑换_Exchange.csv</summary>
    public static class ExchangeTable
    {
        public class Row
        {
            public string id, grantType, itemId, itemName, cycle;
            public int cost, limit;
            public bool IsCurrency { get { return grantType == "currency"; } }
        }

        static List<Row> rows;

        public static List<Row> All { get { Ensure(); return rows; } }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<Row>();
            var lines = CsvMini.Lines("碎片兑换_Exchange.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 6) continue;
                // 新格式 id,grant_type,grant_id,item_name,cost,limit,cycle；兼容旧格式 id,item_id,item_name,cost,limit,cycle
                bool newFormat = c.Length >= 7;
                rows.Add(new Row
                {
                    id = c[0].Trim(),
                    grantType = newFormat ? c[1].Trim().ToLowerInvariant() : "item",
                    itemId = c[newFormat ? 2 : 1].Trim(),
                    itemName = c[newFormat ? 3 : 2].Trim(),
                    cost = CsvMini.I(c[newFormat ? 4 : 3], 0),
                    limit = CsvMini.I(c[newFormat ? 5 : 4], 0),
                    cycle = c[newFormat ? 6 : 5].Trim(),
                });
            }
            Debug.Log($"[仙缘] 兑换表 {rows.Count} 条");
        }
    }

    /// <summary>抽奖产出_GachaIncome.csv：缘签/灵玉的游戏内产出触发点</summary>
    public static class GachaIncomeTable
    {
        public class Row
        {
            public string id, trigger, currency, cycle, desc;
            public int amount, cap;
        }

        static List<Row> rows;

        public static List<Row> All { get { Ensure(); return rows; } }

        public static int Count { get { Ensure(); return rows.Count; } }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<Row>();
            var lines = CsvMini.Lines("抽奖产出_GachaIncome.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 6) continue;
                rows.Add(new Row
                {
                    id = c[0].Trim(),
                    trigger = c[1].Trim(),
                    currency = c[2].Trim().ToUpperInvariant(),
                    amount = CsvMini.I(c[3], 0),
                    cycle = c[4].Trim(),
                    cap = CsvMini.I(c[5], 0),
                    desc = c.Length > 6 ? c[6].Trim() : "",
                });
            }
            Debug.Log($"[抽奖] 产出表 {rows.Count} 条");
        }
    }

    /// <summary>抽奖活动_Activity.csv：限定池开放时间窗</summary>
    public static class ActivityTable
    {
        public class Row
        {
            public string id, poolId, name, start, end, desc;
            public System.DateTime StartDt, EndDt;
        }

        static List<Row> rows;

        public static List<Row> All { get { Ensure(); return rows; } }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<Row>();
            var lines = CsvMini.Lines("抽奖活动_Activity.csv");
            if (lines == null) return;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 5) continue;
                var r = new Row
                {
                    id = c[0].Trim(),
                    poolId = c[1].Trim(),
                    name = c[2].Trim(),
                    start = c[3].Trim(),
                    end = c[4].Trim(),
                    desc = c.Length > 5 ? c[5].Trim() : "",
                };
                r.StartDt = ParseDate(r.start);
                r.EndDt = ParseDate(r.end);
                rows.Add(r);
            }
            Debug.Log($"[仙缘] 活动表 {rows.Count} 条");
        }

        public static System.DateTime ParseDate(string s)
        {
            System.DateTime d;
            if (System.DateTime.TryParse(s, out d)) return d.Date;
            return System.DateTime.MinValue;
        }

        /// <summary>该池当前是否有活动开启；返回开启中的活动行。</summary>
        public static Row OpenFor(string poolId)
        {
            Ensure();
            var now = System.DateTime.Now.Date;
            foreach (var r in rows)
            {
                if (r.poolId != poolId) continue;
                if (r.StartDt == System.DateTime.MinValue || r.EndDt == System.DateTime.MinValue) continue;
                if (now >= r.StartDt && now <= r.EndDt) return r;
            }
            return null;
        }

        /// <summary>该池下一场尚未开始的活动（用于显示倒计时）。</summary>
        public static Row NextFor(string poolId)
        {
            Ensure();
            var now = System.DateTime.Now.Date;
            Row best = null;
            foreach (var r in rows)
            {
                if (r.poolId != poolId) continue;
                if (r.StartDt <= now) continue;
                if (best == null || r.StartDt < best.StartDt) best = r;
            }
            return best;
        }

        public static int DaysLeft(Row r)
        {
            if (r == null) return 0;
            return Mathf.Max(0, (int)(r.EndDt - System.DateTime.Now.Date).TotalDays);
        }
    }
}
