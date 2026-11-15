using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using XiuXian.Character;

namespace XiuXian.Core
{
    /// <summary>
    /// 掉落表注册表 —— 从 StreamingAssets 的两张掉落表 CSV 读取。
    /// key = scene + "|" + dropType(normal/elite/boss/first)。
    /// 怪身上打 sceneTag + dropType，击杀时来这里 roll。
    /// </summary>
    public static class DropTableRegistry
    {
        public class DropRow
        {
            public string itemId;     // EQxxx / ITxxx / "RANDOM"
            public float rate;        // 0~1
            public string limit;      // first=首杀
            public string randomGrade; // RANDOM 行的目标品级，如"良品·绿"
        }

        static readonly Dictionary<string, List<DropRow>> table = new Dictionary<string, List<DropRow>>();
        static bool loaded;

        public static void Reload()
        {
            table.Clear();
            LoadOne("装备掉落表_DropTable.csv");
            LoadOne("掉落表_DropTable.csv");   // 含物品掉落 DI 行
            loaded = true;
            Debug.Log($"[掉落表] 已加载 {table.Count} 组掉落规则");
        }

        static string PathOf(string f) => Path.Combine(Application.streamingAssetsPath, f);

        static void LoadOne(string file)
        {
            string p = PathOf(file);
            if (!File.Exists(p)) { Debug.LogWarning($"[掉落表] 找不到 {p}"); return; }
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                var cols = lines[i].Split(',');
                if (cols.Length < 6) continue;
                // drop_id, scene, drop_type, equip_id, equip_name, rate, limit
                string scene = cols[1].Trim();
                string type = cols[2].Trim();
                string eqId = cols[3].Trim();
                string eqName = cols[4].Trim();
                if (string.IsNullOrEmpty(eqId)) continue;
                if (!float.TryParse(cols[5].Trim(), out float rate)) continue;

                string key = scene + "|" + type;
                if (!table.TryGetValue(key, out var list))
                {
                    list = new List<DropRow>();
                    table[key] = list;
                }
                // RANDOM 行：从品级池随机选一件
                if (eqId == "RANDOM")
                {
                    list.Add(new DropRow { itemId = "RANDOM", rate = rate / 100f, randomGrade = eqName, limit = cols.Length > 6 ? cols[6].Trim() : "" });
                }
                else
                {
                    list.Add(new DropRow { itemId = eqId, rate = rate / 100f, limit = cols.Length > 6 ? cols[6].Trim() : "" });
                }
            }
        }

        /// <summary>按场景+怪类型 roll 掉落，返回怪物掉落项列表。</summary>
        public static List<MonsterAI.DropEntry> Roll(string scene, string dropType, ItemLookup lookup)
        {
            if (!loaded) Reload();
            var result = new List<MonsterAI.DropEntry>();
            if (string.IsNullOrEmpty(scene)) return result;

            // 同时查 normal/elite/boss，把命中的都 roll（一个怪只挂一个类型，这里容错）
            foreach (var dt in new[] { dropType, "normal" })
            {
                string key = scene + "|" + dt;
                if (!table.TryGetValue(key, out var rows)) continue;
                foreach (var r in rows)
                {
                    if (Random.value > r.rate) continue;

                    string name = null;
                    if (r.itemId == "RANDOM")
                    {
                        // 从品级池随机选一件
                        if (CsvDataLoader.EquipPoolByGrade.TryGetValue(r.randomGrade, out var pool) && pool.Count > 0)
                            name = pool[Random.Range(0, pool.Count)];
                    }
                    else
                    {
                        name = lookup.ResolveName(r.itemId);
                    }
                    if (string.IsNullOrEmpty(name)) continue;
                    result.Add(new MonsterAI.DropEntry { itemName = name, chance = 1f, minCount = 1, maxCount = 1 });
                }
            }
            return result;
        }
    }

    /// <summary>把 EQxxx / ITxxx 解析成游戏内物品名。</summary>
    public class ItemLookup
    {
        public static ItemLookup Instance { get; } = new ItemLookup();
        public string ResolveName(string id)
        {
            var db = GameManager.Instance != null ? GameManager.Instance.itemDatabase : null;
            if (db == null) return null;
            foreach (var it in db)
            {
                if (it == null) continue;
                // CsvDataLoader 生成的资产 .name = "CSV:EQ001"
                if (it.name == "CSV:" + id) return it.itemName;
            }
            return null;
        }
    }
}
