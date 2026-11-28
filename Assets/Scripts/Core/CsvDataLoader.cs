using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using XiuXian.Data;
using XiuXian.Quest;

namespace XiuXian.Core
{
    /// <summary>
    /// CSV 配置加载器 —— 游戏启动时从 StreamingAssets 读装备表/物品清单，
    /// 动态生成 EquipmentData + ItemData 加入 GameManager.itemDatabase。
    /// 改 CSV 后重启游戏即生效，无需打开 Unity。
    ///
    /// 文件：
    ///   StreamingAssets/装备表_Equipment.csv   列：id,name,slot,grade,attack,defense,hp,realm,source
    ///   StreamingAssets/物品清单_Item.csv       列：id,name,category,grade,effect,realm,source
    /// </summary>
    public static class CsvDataLoader
    {
        const string EquipFile = "装备表_Equipment.csv";
        const string ItemFile = "物品清单_Item.csv";

        // 品级映射
        static EquipmentRarity ParseRarity(string g)
        {
            switch (g != null ? g.Trim() : "")
            {
                case "凡品·白": return EquipmentRarity.Common;
                case "良品·绿": return EquipmentRarity.Uncommon;
                case "精品·蓝": return EquipmentRarity.Rare;
                case "珍品·紫": return EquipmentRarity.Epic;
                case "极品·橙": return EquipmentRarity.Legendary;
                case "仙器·金": return EquipmentRarity.Mythic;
                default: return EquipmentRarity.Common;
            }
        }

        public static string RarityCn(EquipmentRarity r)
        {
            switch (r)
            {
                case EquipmentRarity.Common: return "凡品";
                case EquipmentRarity.Uncommon: return "良品";
                case EquipmentRarity.Rare: return "精品";
                case EquipmentRarity.Epic: return "珍品";
                case EquipmentRarity.Legendary: return "极品";
                case EquipmentRarity.Mythic: return "仙器";
                default: return "凡品";
            }
        }

        static EquipmentSlot ParseSlot(string s)
        {
            switch (s != null ? s.Trim() : "")
            {
                case "武器": return EquipmentSlot.Weapon;
                case "头盔": return EquipmentSlot.Helmet;
                case "铠甲": return EquipmentSlot.Armor;
                case "鞋子": return EquipmentSlot.Boots;
                case "项链": return EquipmentSlot.Necklace;
                case "戒指": return EquipmentSlot.Ring;
                default: return EquipmentSlot.Accessory;
            }
        }

        static CultivationRealm ParseRealm(string r)
        {
            switch (r != null ? r.Trim() : "")
            {
                case "炼气": return CultivationRealm.QiRefining;
                case "筑基": return CultivationRealm.Foundation;
                case "结丹": return CultivationRealm.CoreFormation;
                case "元婴": return CultivationRealm.NascentSoul;
                case "化神": return CultivationRealm.SpiritSevering;
                case "炼虚": return CultivationRealm.VoidRefining;
                case "合体": return CultivationRealm.BodyIntegration;
                case "大乘": return CultivationRealm.Mahayana;
                default: return CultivationRealm.Mortal;
            }
        }

        /// <summary>从 effect 文本里提取第一个数字。</summary>
        static float FirstNumber(string text, float dft = 0f)
        {
            if (string.IsNullOrEmpty(text)) return dft;
            var m = Regex.Match(text, @"-?\d+(\.\d+)?");
            return m.Success ? float.Parse(m.Value, CultureInfo.InvariantCulture) : dft;
        }

        static int FirstInt(string text, int dft = 0) => (int)FirstNumber(text, dft);

        /// <summary>
        /// 加载两张 CSV 并追加到 itemDatabase。返回新增条目数。
        /// 重复加载会先移除上一次 CSV 生成的条目，避免叠加。
        /// </summary>
        public static int LoadAll(List<ItemData> db)
        {
            if (db == null) return 0;
            int added = 0;

            // 移除上一次 CSV 生成的条目（标记名以 CSV: 开头）
            for (int i = db.Count - 1; i >= 0; i--)
                if (db[i] != null && db[i].name != null && db[i].name.StartsWith("CSV:"))
                    db.RemoveAt(i);

            try
            {
                added += LoadEquipments(db);
                added += LoadItems(db);
                Debug.Log($"[CSV] 加载完成，新增 {added} 条（物品库共 {db.Count} 条）");
            }
            catch (Exception e)
            {
                Debug.LogError($"[CSV] 加载失败: {e.Message}");
            }
            return added;
        }

        static string PathOf(string file) => Path.Combine(Application.streamingAssetsPath, file);

        static string[] ReadLinesSafe(string file)
        {
            string p = PathOf(file);
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[CSV] 找不到 {p}");
                return Array.Empty<string>();
            }
            return File.ReadAllLines(p, System.Text.Encoding.UTF8);
        }

        // 品级装备池：供掉落表 RANDOM 行随机选装备
        public static readonly Dictionary<string, List<string>> EquipPoolByGrade = new Dictionary<string, List<string>>();

        // ================= 装备表 =================
        static int LoadEquipments(List<ItemData> db)
        {
            var lines = ReadLinesSafe(EquipFile);
            if (lines.Length < 2) return 0;
            int n = 0;
            EquipPoolByGrade.Clear();
            // 列：id,name,slot,grade,attack,defense,hp,realm,source
            for (int i = 1; i < lines.Length; i++)
            {
                var cols = lines[i].Split(',');
                if (cols.Length < 8) continue;
                string id = cols[0].Trim();
                string name = cols[1].Trim();
                string grade = cols[3].Trim();
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name)) continue;

                // 加入品级池
                if (!EquipPoolByGrade.TryGetValue(grade, out var pool))
                {
                    pool = new List<string>();
                    EquipPoolByGrade[grade] = pool;
                }
                pool.Add(name);

                var eq = ScriptableObject.CreateInstance<EquipmentData>();
                eq.name = "CSV_EQ_" + id;
                eq.equipmentName = name;
                eq.slot = ParseSlot(cols[2]);
                eq.rarity = ParseRarity(cols[3]);
                eq.baseBonus = new AttributeBonus
                {
                    attack = FirstNumber(cols[4]),
                    defense = FirstNumber(cols[5]),
                    maxHealth = FirstNumber(cols[6]),
                };
                eq.requiredRealm = ParseRealm(cols[7]);
                eq.requiredLevel = 1;
                // 第10列：套装ID（套装表_Set.csv），空表示不属于套装
                if (cols.Length > 9) eq.setId = cols[9].Trim();
                eq.description = $"品级 {cols[3]}　出处 {cols[8]}";

                // 同时生成一个"装备物品"，让玩家能在背包里穿戴
                var item = ScriptableObject.CreateInstance<ItemData>();
                item.name = "CSV:" + id;          // 存档反查 ID
                item.itemName = name;
                item.itemType = ItemType.Equipment;
                item.linkedEquipment = eq;
                item.maxStack = 99;   // 同种装备可堆叠，穿在身上的那件占装备槽不占背包格
                item.description = eq.description;
                // 装备定价：公式系数在 经济表_Economy.csv（price_atk_ratio / price_def_ratio / price_min）
                float atkR = EconomyTable.Value("price_atk_ratio", 20f);
                float defR = EconomyTable.Value("price_def_ratio", 10f);
                int minPrice = EconomyTable.Int("price_min", 10);
                item.buyPrice = Mathf.Max(minPrice, Mathf.RoundToInt(eq.baseBonus.attack * atkR + eq.baseBonus.defense * defR));

                db.Add(item);
                n++;
            }
            return n;
        }

        // ================= 任务表 =================
        /// <summary>从 StreamingAssets/任务表_Quests.csv 读任务，追加到 QuestSystem.CsvQuests。</summary>
        public static void LoadQuests()
        {
            string p = Path.Combine(Application.streamingAssetsPath, "任务表_Quests.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[任务] 找不到 {p}，跳过"); return; }

            QuestSystem.CsvQuests.Clear();
            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            int n = 0;
            // 列：questId,title,description,type,prereq,objType,targetName,requiredCount,gold,stones,exp,item,itemCount,objType2,targetName2,requiredCount2
            for (int i = 1; i < lines.Length; i++)
            {
                var cols = lines[i].Split(',');
                if (cols.Length < 8) continue;
                string id = cols[0].Trim();
                if (string.IsNullOrEmpty(id)) continue;

                var objectives = new System.Collections.Generic.List<QuestObjective>
                {
                    new QuestObjective
                    {
                        type = ParseObjectiveType(cols[5].Trim()),
                        targetName = cols[6].Trim(),
                        requiredCount = int.Parse(cols[7].Trim()),
                    }
                };
                // 第二组目标（可选）
                if (cols.Length > 15 && !string.IsNullOrEmpty(cols[13].Trim()) && !string.IsNullOrEmpty(cols[14].Trim()))
                {
                    objectives.Add(new QuestObjective
                    {
                        type = ParseObjectiveType(cols[13].Trim()),
                        targetName = cols[14].Trim(),
                        requiredCount = int.Parse(cols[15].Trim()),
                    });
                }

                var q = new QuestData
                {
                    questId = id,
                    title = cols[1].Trim(),
                    description = cols[2].Trim(),
                    questType = cols[3].Trim().ToLower() == "main" ? QuestType.Main : QuestType.Side,
                    prerequisiteId = string.IsNullOrEmpty(cols[4]) ? null : cols[4].Trim(),
                    objectives = objectives.ToArray(),
                    reward = new QuestReward
                    {
                        gold = cols.Length > 8 ? int.Parse(cols[8].Trim()) : 0,
                        spiritStones = cols.Length > 9 ? int.Parse(cols[9].Trim()) : 0,
                        exp = cols.Length > 10 ? int.Parse(cols[10].Trim()) : 0,
                        itemName = cols.Length > 11 ? cols[11].Trim() : null,
                        itemCount = cols.Length > 12 ? int.Parse(cols[12].Trim()) : 0,
                    }
                };
                QuestSystem.CsvQuests.Add(q);
                n++;
            }
            Debug.Log($"[任务] CSV 任务 {n} 条已加载");
        }

        static ObjectiveType ParseObjectiveType(string t)
        {
            switch (t.ToLower())
            {
                case "kill": case "killmonster": return ObjectiveType.KillMonster;
                case "collect": case "collectitem": return ObjectiveType.CollectItem;
                case "level": case "reachlevel": return ObjectiveType.ReachLevel;
                case "realm": case "reachrealm": return ObjectiveType.ReachRealm;
                default: return ObjectiveType.KillMonster;
            }
        }

        // ================= 商店商品表 =================
        /// <summary>从 StreamingAssets/商店商品表_Shop.csv 读商品，追加到商店 stock。</summary>
        public static void LoadShop(List<XiuXian.Shop.ShopEntry> stock, List<ItemData> db)
        {
            if (stock == null || db == null) return;
            string p = Path.Combine(Application.streamingAssetsPath, "商店商品表_Shop.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[商店] 找不到 {p}，跳过"); return; }

            try
            {
                var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
                int n = 0;
                for (int i = 1; i < lines.Length; i++)
                {
                    var cols = lines[i].Split(',');
                    if (cols.Length < 2) continue;
                    string id = cols[0].Trim();
                    if (!int.TryParse(cols[1].Trim(), out int price) || price <= 0) continue;
                    string cur = cols.Length > 2 ? cols[2].Trim().ToLower() : "gold";

                    ItemData found = null;
                    foreach (var it in db)
                    {
                        if (it != null && it.name == "CSV:" + id) { found = it; break; }
                    }
                    if (found == null) continue;

                    var clone = UnityEngine.Object.Instantiate(found);
                    clone.buyPrice = price;
                    stock.Add(new XiuXian.Shop.ShopEntry
                    {
                        item = clone,
                        currency = cur == "spiritstone" ? XiuXian.Data.CurrencyType.SpiritStone : XiuXian.Data.CurrencyType.Gold,
                    });
                    n++;
                }
                Debug.Log($"[商店] CSV 商品 {n} 件已上架");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[商店] CSV 加载失败: {e.Message}");
            }
        }

        // ================= 物品清单 =================
        static int LoadItems(List<ItemData> db)
        {
            var lines = ReadLinesSafe(ItemFile);
            if (lines.Length < 2) return 0;
            int n = 0;
            // 列：id,name,category,grade,effect,realm,source
            for (int i = 1; i < lines.Length; i++)
            {
                var cols = lines[i].Split(',');
                if (cols.Length < 6) continue;
                string id = cols[0].Trim();
                string name = cols[1].Trim();
                string cat = cols[2].Trim();
                string grade = cols[3].Trim();
                string effect = cols[4].Trim();
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name)) continue;

                var item = ScriptableObject.CreateInstance<ItemData>();
                item.name = "CSV:" + id;
                item.itemName = name;
                item.description = effect;
                item.maxStack = 99;
                item.buyPrice = EconomyTable.Int("price_default_buy", 100);

                // 按分类映射
                switch (cat)
                {
                    case "材料":
                        item.itemType = ItemType.Material;
                        if (name == "灵石") { item.buyPrice = EconomyTable.Int("price_spirit_stone", 50); }
                        break;
                    case "任务":
                        item.itemType = ItemType.QuestItem;
                        break;
                    case "法宝":
                        // 法宝简化为 Accessory 装备
                        var acc = ScriptableObject.CreateInstance<EquipmentData>();
                        acc.name = "CSV_ACC_" + id;
                        acc.equipmentName = name;
                        acc.slot = EquipmentSlot.Accessory;
                        acc.rarity = ParseRarity(grade);
                        acc.baseBonus = new AttributeBonus { attack = 5f, maxHealth = 30f };
                        acc.requiredRealm = ParseRealm(cols[5]);
                        acc.description = effect;
                        item.itemType = ItemType.Equipment;
                        item.linkedEquipment = acc;
                        item.maxStack = 99;   // 同种装备可堆叠，穿在身上的那件占装备槽不占背包格
                        break;
                    case "符箓":
                        item.itemType = ItemType.Consumable;
                        item.consumableType = ConsumableType.ExperiencePill;
                        item.cultivationExpGain = FirstInt(effect, 50);
                        break;
                    default:
                        // 丹药 / 丹 / 修炼丹 / 突破丹
                        item.itemType = ItemType.Consumable;
                        FillPillEffect(item, name, effect);
                        break;
                }

                db.Add(item);
                n++;
            }
            return n;
        }

        /// <summary>按丹药名识别实际效果（兼容现有聚灵丹/悟道丹等）。</summary>
        static void FillPillEffect(ItemData item, string name, string effect)
        {
            if (name.Contains("聚灵丹"))
            {
                item.consumableType = ConsumableType.CultivationPill;
                item.cultivationExpGain = 800;
            }
            else if (name.Contains("悟道丹"))
            {
                item.consumableType = ConsumableType.CultivationPill;
                item.cultivationExpGain = 5000;
            }
            else if (name.Contains("破境丹"))
            {
                item.consumableType = ConsumableType.BreakthroughPill;
                item.breakthroughBonus = 0.3f;
            }
            else if (name.Contains("升仙丹"))
            {
                item.consumableType = ConsumableType.BreakthroughPill;
                item.breakthroughBonus = 0.6f;
            }
            else if (name.Contains("回血") || name.Contains("回气") || name.Contains("还丹") || name.Contains("金"))
            {
                item.consumableType = ConsumableType.HealthPotion;
                item.restoreAmount = FirstNumber(effect, 100f);
            }
            else if (name.Contains("回灵") || name.Contains("聚气") || name.Contains("凝元"))
            {
                item.consumableType = ConsumableType.ManaPotion;
                item.restoreAmount = FirstNumber(effect, 80f);
            }
            else
            {
                item.consumableType = ConsumableType.ExperiencePill;
                item.cultivationExpGain = FirstInt(effect, 50);
            }
        }
    }
}
