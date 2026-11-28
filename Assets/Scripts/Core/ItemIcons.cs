using System.Collections.Generic;
using System.Text;
using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Core
{
    /// <summary>
    /// 物品图标表：StreamingAssets/物品图标_ItemIcon.csv
    /// 表结构：物品ID,图标路径,说明
    /// 说明列只给人看，程序不用。
    /// </summary>
    public static class ItemIconTable
    {
        public class Row
        {
            public string itemId;
            public string path;
            public string desc;
        }

        static Dictionary<string, Row> rows;

        public static int Count { get { Ensure(); return rows.Count; } }

        public static void Reload() { rows = null; }

        static void Ensure()
        {
            if (rows != null) return;
            rows = new Dictionary<string, Row>();
            var ls = CsvMini.Lines("物品图标_ItemIcon.csv");
            if (ls == null || ls.Length < 2) return;
            for (int i = 1; i < ls.Length; i++)
            {
                var line = ls[i];
                if (string.IsNullOrEmpty(line) || line.Trim().Length == 0) continue;
                var c = line.Split(',');
                if (c.Length < 2) continue;
                var r = new Row
                {
                    itemId = c[0].Trim(),
                    path = c[1].Trim(),
                    desc = c.Length > 2 ? c[2].Trim() : "",
                };
                if (r.itemId.Length == 0) continue;
                rows[r.itemId] = r;
            }
        }

        public static Row Get(string itemId)
        {
            Ensure();
            Row r;
            return (!string.IsNullOrEmpty(itemId) && rows.TryGetValue(itemId, out r)) ? r : null;
        }

        public static IEnumerable<Row> All { get { Ensure(); return rows.Values; } }
    }

    /// <summary>
    /// 物品图标解析（表驱动，改表/放图重进 Play 即生效）：
    ///   1) 物品图标_ItemIcon.csv 里配了路径 → 用配置的
    ///   2) 约定目录 Resources/Art/GachaItems/&lt;物品ID&gt; → 自动认领（丢图进去就行，不用改表）
    ///   3) 按装备部位回退到 Resources/Art/Icons/weapon|helmet|armor|boots|necklace|ring
    ///   4) 都没有 → 返回 null，调用方自行隐藏图标
    /// </summary>
    public static class ItemIcons
    {
        public const string CustomDir = "Art/GachaItems/";
        public const string FallbackDir = "Art/Icons/";

        const int SrcNone = 0, SrcCustom = 1, SrcSlot = 2;

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, int> srcOf = new Dictionary<string, int>();

        public static void Reload()
        {
            cache.Clear();
            srcOf.Clear();
            ItemIconTable.Reload();
        }

        /// <summary>取图标；找不到返回 null。</summary>
        public static Sprite Get(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            Sprite s;
            if (cache.TryGetValue(itemId, out s)) return s;

            string path = ExclusivePath(itemId);
            if (!string.IsNullOrEmpty(path))
            {
                s = LoadSprite(path);
                if (s != null)
                {
                    cache[itemId] = s; srcOf[itemId] = SrcCustom;
                    return s;
                }
            }

            path = SlotFallbackPath(itemId);
            if (!string.IsNullOrEmpty(path))
            {
                s = LoadSprite(path);
                if (s != null)
                {
                    cache[itemId] = s; srcOf[itemId] = SrcSlot;
                    return s;
                }
            }

            cache[itemId] = null; srcOf[itemId] = SrcNone;
            return null;
        }

        /// <summary>按装备部位直接取通用图（给名字不带 CSV: 前缀的老资产兜底）。</summary>
        public static Sprite BySlot(EquipmentSlot slot)
        {
            string name;
            switch (slot)
            {
                case EquipmentSlot.Weapon: name = "weapon"; break;
                case EquipmentSlot.Helmet: name = "helmet"; break;
                case EquipmentSlot.Armor: name = "armor"; break;
                case EquipmentSlot.Boots: name = "boots"; break;
                case EquipmentSlot.Necklace: name = "necklace"; break;
                case EquipmentSlot.Ring: name = "ring"; break;
                default: return null;
            }
            string key = "#slot:" + name;
            Sprite s;
            if (cache.TryGetValue(key, out s)) return s;
            s = LoadSprite(FallbackDir + name);
            cache[key] = s;
            return s;
        }

        /// <summary>物品名 → 物品ID（物品清单优先，其次装备表；老资产名字带 _装备物品 后缀也能对上）。</summary>
        public static string FindIdByName(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return "";
            string clean = itemName.Replace("_装备物品", "").Trim();

            string[] itemLines = CsvMini.Lines("物品清单_Item.csv");
            if (itemLines != null)
            {
                for (int i = 1; i < itemLines.Length; i++)
                {
                    var c = itemLines[i].Split(',');
                    if (c.Length < 2) continue;
                    if (c[1].Trim() == clean) return c[0].Trim();
                }
            }

            string[] eqLines = CsvMini.Lines("装备表_Equipment.csv");
            if (eqLines != null)
            {
                for (int i = 1; i < eqLines.Length; i++)
                {
                    var c = eqLines[i].Split(',');
                    if (c.Length < 2) continue;
                    if (c[1].Trim() == clean) return c[0].Trim();
                }
            }
            return "";
        }

        /// <summary>这件物品是否有专属图（表配的或约定目录里的）。</summary>
        public static bool HasExclusive(string itemId)
        {
            string path = ExclusivePath(itemId);
            return !string.IsNullOrEmpty(path) && Resources.Load<Texture2D>(path) != null;
        }

        /// <summary>1=专属 2=部位通用 0=无（走缓存，先 Get 一次）。</summary>
        public static int SourceOf(string itemId)
        {
            int v;
            return srcOf.TryGetValue(itemId, out v) ? v : 0;
        }

        public static string SourceLabel(string itemId)
        {
            Get(itemId);
            switch (SourceOf(itemId))
            {
                case SrcCustom: return "专属图";
                case SrcSlot: return "部位通用图";
                default: return "缺图";
            }
        }

        static string ExclusivePath(string itemId)
        {
            var r = ItemIconTable.Get(itemId);
            if (r != null && !string.IsNullOrEmpty(r.path)) return r.path;
            return CustomDir + itemId;
        }

        static string SlotFallbackPath(string itemId)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.itemDatabase == null) return "";
            for (int i = 0; i < gm.itemDatabase.Count; i++)
            {
                var it = gm.itemDatabase[i];
                if (it == null || it.name != "CSV:" + itemId) continue;
                var eq = it.linkedEquipment;
                if (eq == null) return "";
                switch (eq.slot)
                {
                    case EquipmentSlot.Weapon: return FallbackDir + "weapon";
                    case EquipmentSlot.Helmet: return FallbackDir + "helmet";
                    case EquipmentSlot.Armor: return FallbackDir + "armor";
                    case EquipmentSlot.Boots: return FallbackDir + "boots";
                    case EquipmentSlot.Necklace: return FallbackDir + "necklace";
                    case EquipmentSlot.Ring: return FallbackDir + "ring";
                    default: return "";
                }
            }
            return "";
        }

        static Sprite LoadSprite(string path)
        {
            var sp = Resources.Load<Sprite>(path);
            if (sp != null) return sp;
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>奖池物品的配图体检：哪些已有专属图、哪些还在用通用图、哪些彻底没图。</summary>
        public static string Report()
        {
            var ls = CsvMini.Lines("抽奖池_GachaPool.csv");
            if (ls == null || ls.Length < 2) return "[图标] 读不到 抽奖池_GachaPool.csv";

            var ids = new Dictionary<string, string>();
            for (int i = 1; i < ls.Length; i++)
            {
                var c = ls[i].Split(',');
                if (c.Length < 3) continue;
                var id = c[1].Trim();
                if (id.Length == 0 || ids.ContainsKey(id)) continue;
                ids[id] = c[2].Trim();
            }

            int custom = 0, slot = 0, none = 0;
            var missing = new List<string>();
            foreach (var kv in ids)
            {
                Get(kv.Key);
                switch (SourceOf(kv.Key))
                {
                    case SrcCustom: custom++; break;
                    case SrcSlot: slot++; break;
                    default: none++; missing.Add(kv.Key + " " + kv.Value); break;
                }
            }

            var sb = new StringBuilder();
            sb.Append($"[图标] 奖池 {ids.Count} 件：专属图 {custom} · 部位通用图 {slot} · 缺图 {none}");
            sb.Append($"\n放图位置：Resources/{CustomDir}<物品ID>.png（丢进去即生效，也可在 物品图标_ItemIcon.csv 指定路径）");
            if (missing.Count > 0)
            {
                int show = Mathf.Min(10, missing.Count);
                sb.Append("\n缺图示例：" + string.Join("、", missing.GetRange(0, show).ToArray()));
            }
            return sb.ToString();
        }
    }
}
