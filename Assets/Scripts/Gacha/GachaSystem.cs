using System.Collections.Generic;
using UnityEngine;
using XiuXian.Core;
using XiuXian.Data;
using XiuXian.Inventory;
using XiuXian.Vip;

namespace XiuXian.Gacha
{
    /// <summary>
    /// 仙缘阁抽奖：常驻池 wanbao。
    /// 价格/保底/换算全部走 抽奖配置_GachaConfig.csv，奖池走 抽奖池_GachaPool.csv。
    /// 抽完立刻落盘（AutoSave），避免回档改命。
    /// </summary>
    public static class GachaSystem
    {
        public static string DefaultPool = "wanbao";

        /// <summary>最近一次抽奖失败的原因，供 UI 直接展示。</summary>
        public static string LastError = "";

        public struct Result
        {
            public string itemId;   // 配图/查表用
            public string name;
            public string rarity;
            public bool isNew;      // 图鉴里第一次拿到
            public bool toBag;      // 这次真的进了背包
            public int fragments;   // 背包满、只能转器魂的数量
            public bool pitySoftHit;
            public bool pityHardHit;
        }

        static GachaState St
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm == null) return null;
                if (gm.gacha == null) gm.gacha = new GachaState();
                return gm.gacha;
            }
        }

        public static int SingleCost { get { return GachaConfig.Int("single_cost_lingyu", 30); } }

        public static int TenCost
        {
            get
            {
                int raw = GachaConfig.Int("ten_cost_lingyu", 270);
                return Mathf.RoundToInt(raw * VipSystem.TenDiscount);
            }
        }

        /// <summary>按池取价：限定池用独立定价，且不享仙缘十连折扣。</summary>
        public static int SingleCostFor(string poolId)
        {
            return string.IsNullOrEmpty(poolId) || poolId == DefaultPool
                ? SingleCost
                : GachaConfig.Int(poolId + "_single_cost", 45);
        }

        public static int TenCostFor(string poolId)
        {
            if (string.IsNullOrEmpty(poolId) || poolId == DefaultPool) return TenCost;
            return GachaConfig.Int(poolId + "_ten_cost", 400);
        }

        public static int HardPity { get { return Mathf.Max(1, GachaConfig.Int("hard_pity", 80)); } }
        public static int SoftPity { get { return Mathf.Max(1, GachaConfig.Int("soft_pity", 10)); } }

        /// <summary>取某池的保底计数对象，没有就建一个。旧档只有 pitySoft/pityHard，迁移到常驻池。</summary>
        public static PoolPity Pity(string poolId)
        {
            var st = St;
            if (st == null) return new PoolPity();
            if (st.pities == null) st.pities = new List<PoolPity>();
            if (st.pities.Count == 0)
                st.pities.Add(new PoolPity { poolId = DefaultPool, soft = st.pitySoft, hard = st.pityHard });

            string id = string.IsNullOrEmpty(poolId) ? DefaultPool : poolId;
            foreach (var p in st.pities)
                if (p.poolId == id) return p;

            var np = new PoolPity { poolId = id };
            st.pities.Add(np);
            if (id != DefaultPool && Application.isPlaying) SyncActivity(np);
            return np;
        }

        /// <summary>存档/读档后补齐分池保底，保证 wanbao 一条一定存在。</summary>
        public static void EnsurePity()
        {
            Pity(DefaultPool);
            var st = St;
            if (st == null || st.pities == null) return;
            foreach (var p in st.pities)
                if (p.poolId != DefaultPool) SyncActivity(p);
        }

        /// <summary>
        /// 限定池换期处理：默认继承上一期计数（刚开的新池不该让玩家白攒 80 抽作废）；
        /// 配置 池id+"_pity_carry"=0 时改为换期清零。
        /// </summary>
        public static void SyncActivity(PoolPity p)
        {
            if (p == null) return;
            var act = ActivityTable.OpenFor(p.poolId);
            string cur = act != null ? act.id : "";
            if (p.activityId == cur) return;
            bool carry = GachaConfig.Int(p.poolId + "_pity_carry", 1) != 0;
            bool fresh = string.IsNullOrEmpty(p.activityId);
            if (!carry && !string.IsNullOrEmpty(cur)) { p.soft = 0; p.hard = 0; }
            Debug.Log($"[抽奖] 池 {p.poolId} 期次切换 {(fresh ? "首次" : p.activityId)} → {cur}：" +
                      (carry || fresh ? $"保底继承 {p.soft}/{p.hard}" : "按配置清零"));
            p.activityId = cur;
        }

        /// <summary>限定池当前保底是否跨期继承（供面板/后台展示）。</summary>
        public static bool PityCarry(string poolId)
        {
            return GachaConfig.Int((string.IsNullOrEmpty(poolId) ? DefaultPool : poolId) + "_pity_carry", 1) != 0;
        }

        public static int PityHardLeftFor(string poolId)
        {
            var p = Pity(poolId);
            return Mathf.Max(0, HardPity - (p != null ? p.hard : 0));
        }

        public static int PitySoftLeftFor(string poolId)
        {
            var p = Pity(poolId);
            return Mathf.Max(0, SoftPity - (p != null ? p.soft : 0));
        }

        public static int PityHardLeft { get { return PityHardLeftFor(DefaultPool); } }
        public static int PitySoftLeft { get { return PitySoftLeftFor(DefaultPool); } }

        static int Rank(string rarity)
        {
            switch (rarity)
            {
                case "Mythic": return 6;
                case "Legendary": return 5;
                case "Epic": return 4;
                case "Rare": return 3;
                case "Uncommon": return 2;
                default: return 1;
            }
        }

        static int DupFragments(string rarity)
        {
            switch (rarity)
            {
                case "Mythic": return GachaConfig.Int("dup_mythic", 200);
                case "Legendary": return GachaConfig.Int("dup_legendary", 120);
                case "Epic": return GachaConfig.Int("dup_epic", 40);
                case "Rare": return GachaConfig.Int("dup_rare", 15);
                case "Uncommon": return GachaConfig.Int("dup_uncommon", 5);
                default: return GachaConfig.Int("dup_common", 2);
            }
        }

        /// <summary>抽常驻池 count 次（只支持 1 或 10）。</summary>
        public static List<Result> Pull(int count) { return Pull(count, DefaultPool); }

        /// <summary>抽指定池 count 次（只支持 1 或 10）。返回 null 表示失败（Console 里有原因）。</summary>
        public static List<Result> Pull(int count, string poolId)
        {
            var gm = GameManager.Instance;
            if (gm == null) { Debug.LogWarning("[抽奖] GameManager 未就绪"); return null; }
            var st = St;
            if (st == null) return null;
            LastError = "";
            if (count != 1 && count != 10) { Debug.LogWarning("[抽奖] 只支持 1 抽或 10 抽"); return null; }

            // 限定池必须处于活动期
            if (!string.IsNullOrEmpty(poolId) && poolId != DefaultPool && ActivityTable.OpenFor(poolId) == null)
            {
                LastError = "限定池当前未开启";
                Debug.LogWarning($"[抽奖] 池 {poolId} 当前没有开启的活动");
                return null;
            }

            VipSystem.RefreshDaily();

            var player = gm.GetPlayer();
            if (player == null) { Debug.LogWarning("[抽奖] 玩家未生成"); return null; }
            var stats = player.GetComponent<Character.CharacterStats>();
            var inv = player.GetComponent<InventorySystem>();
            if (stats == null || inv == null) { Debug.LogWarning("[抽奖] 玩家组件缺失"); return null; }

            // ---------- 选池：限定件按"每件限得一次"先过滤掉已拥有的 ----------
            var basePool = GachaPoolTable.Pool(string.IsNullOrEmpty(poolId) ? DefaultPool : poolId);
            if (basePool.Count == 0)
            {
                LastError = $"{poolId} 奖池为空，请检查 抽奖池_GachaPool.csv";
                Debug.LogWarning("[抽奖] " + LastError);
                return null;
            }
            var pool = AvailablePool(string.IsNullOrEmpty(poolId) ? DefaultPool : poolId);
            if (pool.Count == 0)
            {
                LastError = "本期限定件已全部获得，不再扣费";
                Debug.LogWarning("[抽奖] " + LastError);
                return null;
            }
            if (count == 10 && pool.Count < 10)
            {
                LastError = $"本池只剩 {pool.Count} 件未拥有，十连凑不满，请改单抽";
                Debug.LogWarning("[抽奖] " + LastError);
                return null;
            }

            // ---------- 付费 ----------
            string payDesc;
            if (count == 1)
            {
                int cost = SingleCostFor(poolId);
                if (VipSystem.FreeDrawLeft > 0 && VipSystem.ConsumeFreeDraw())
                {
                    payDesc = "免费抽";
                }
                else if (st.tickets > 0)
                {
                    st.tickets--;
                    payDesc = "缘签×1";
                }
                else if (stats.profile.jade >= cost)
                {
                    stats.profile.jade -= cost;
                    payDesc = $"灵玉×{cost}";
                }
                else
                {
                    LastError = $"缘签与灵玉都不够：单抽需 {cost} 灵玉或 1 缘签";
                    Debug.LogWarning($"[抽奖] 余额不足：需要灵玉 {cost}（或 1 缘签），当前灵玉 {stats.profile.jade}");
                    return null;
                }
            }
            else
            {
                int cost = TenCostFor(poolId);
                if (stats.profile.jade < cost)
                {
                    LastError = $"灵玉不足：十连需 {cost} 灵玉";
                    Debug.LogWarning($"[抽奖] 余额不足：十连需要灵玉 {cost}，当前灵玉 {stats.profile.jade}");
                    return null;
                }
                stats.profile.jade -= cost;
                payDesc = $"灵玉×{cost}" + (poolId == DefaultPool ? $"（折扣 {VipSystem.TenDiscount:F2}）" : "");
            }

            // ---------- 抽 ----------
            var pt = Pity(poolId);
            var results = new List<Result>(count);
            bool softForceNext = false;

            for (int i = 0; i < count; i++)
            {
                // 同一发十连里也要保证限定件不重复：抽到即从候选里摘掉
                pool.RemoveAll(r => r.limited && r.limit > 0 && OwnedCount(st, inv, r.itemId, r.itemName) >= r.limit);
                if (pool.Count == 0)
                {
                    Debug.Log($"[抽奖] 池 {poolId} 的限定件已抽空，剩余 {count - i} 抽未执行");
                    break;
                }

                int minRank = 1;
                bool softHit = false, hardHit = false;

                if (pt.hard >= HardPity - 1) { minRank = 5; hardHit = true; }
                else if (pt.soft >= SoftPity - 1) { minRank = 3; softHit = true; }
                else if (softForceNext) { minRank = 3; softHit = true; }

                var pick = Pick(pool, minRank);
                if (pick == null)
                {
                    // 受限购挡住时降级再试一次
                    pick = Pick(pool, 1);
                    if (pick == null) break;
                }

                st.totalPulls++;
                pt.hard++;
                pt.soft++;
                if (Rank(pick.rarity) >= 3) pt.soft = 0;
                if (Rank(pick.rarity) >= 5) pt.hard = 0;
                if (poolId == DefaultPool) { st.pitySoft = pt.soft; st.pityHard = pt.hard; }

                // ---------- 发奖：抽到的东西一律进背包，只有背包满了才转器魂 ----------
                var itemData = FindItem(gm, pick.itemId);
                bool firstInBook = !st.collection.Contains(pick.itemId);
                bool toBag = false;
                int frag = 0;
                if (itemData == null)
                {
                    Debug.LogWarning($"[抽奖] 物品库里没有 {pick.itemId}（{pick.itemName}），按器魂兜底");
                    frag = DupFragments(pick.rarity);
                    st.fragments += frag;
                }
                else
                {
                    // 限定件按"每期限得一次"处理：已达上限才转器魂
                    bool limitedFull = pick.limited && pick.limit > 0
                                       && OwnedCount(st, inv, pick.itemId, pick.itemName) >= pick.limit;
                    if (limitedFull)
                    {
                        frag = DupFragments(pick.rarity);
                        st.fragments += frag;
                    }
                    else
                    {
                        int leftover = inv.AddItem(itemData, 1);
                        if (leftover == 0)
                        {
                            toBag = true;
                            if (firstInBook) st.collection.Add(pick.itemId);
                        }
                        else
                        {
                            // 背包格数满了：转器魂，避免"抽到了却什么都没拿到"
                            frag = DupFragments(pick.rarity);
                            st.fragments += frag;
                            Debug.LogWarning($"[抽奖] 背包已满，{pick.itemName} 转器魂 +{frag}");
                        }
                    }
                }

                var r = new Result
                {
                    itemId = pick.itemId,
                    name = pick.itemName,
                    rarity = pick.rarity,
                    isNew = toBag && firstInBook,
                    toBag = toBag,
                    fragments = frag,
                    pitySoftHit = softHit,
                    pityHardHit = hardHit,
                };
                results.Add(r);
                Debug.Log($"[抽奖] {count}连 第{i + 1}抽：{pick.itemName}（{pick.rarity}）" +
                          (toBag ? (firstInBook ? " 新获得 → 已入背包" : " 重复 → 已入背包 +1")
                                 : $" 转入器魂+{frag}") +
                          (hardHit ? "【硬保底】" : softHit ? "【软保底】" : ""));
            }

            inv.OnInventoryChanged?.Invoke();

            // 仙缘等级改由累计充值金额决定，抽奖不再加等级经验

            // ---------- 落盘 ----------
            gm.AutoSave();

            var poolIdUsed = string.IsNullOrEmpty(poolId) ? DefaultPool : poolId;
            Debug.Log($"[抽奖] 完成 {results.Count} 抽（池 {poolIdUsed} · {payDesc}）· 碎片 {st.fragments} · 累计 {st.totalPulls} 抽 · 本池硬保底剩余 {PityHardLeftFor(poolIdUsed)}");
            return results;
        }

        static bool HasItem(InventorySystem inv, string itemName)        {
            foreach (var slot in inv.inventory)
                if (slot != null && slot.itemData != null && slot.itemData.itemName == itemName) return true;
            return false;
        }

        /// <summary>某池还抽得出的条目（限定件已拥有的会被摘掉）。</summary>
        public static List<GachaPoolTable.Row> AvailablePool(string poolId)
        {
            var gm = GameManager.Instance;
            var st = gm != null ? gm.gacha : null;
            InventorySystem inv = null;
            if (gm != null)
            {
                var pl = gm.GetPlayer();
                if (pl != null) inv = pl.GetComponent<InventorySystem>();
            }
            var list = new List<GachaPoolTable.Row>();
            foreach (var row in GachaPoolTable.Pool(poolId))
            {
                if (row.limited && row.limit > 0 && OwnedCount(st, inv, row.itemId, row.itemName) >= row.limit) continue;
                list.Add(row);
            }
            return list;
        }

        public static int AvailableCount(string poolId) { return AvailablePool(poolId).Count; }

        /// <summary>已拥有次数：图鉴记过的 + 背包/装备里正拿着的。</summary>
        static int OwnedCount(GachaState st, InventorySystem inv, string itemId, string itemName)
        {
            int n = 0;
            if (st != null && st.collection != null)
                foreach (var id in st.collection)
                    if (id == itemId) n++;
            if (inv != null && HasItem(inv, itemName)) n++;
            return n;
        }

        static ItemData FindItem(GameManager gm, string itemId)
        {
            foreach (var it in gm.itemDatabase)
                if (it != null && it.name == "CSV:" + itemId) return it;
            return null;
        }

        /// <summary>先按品级权重随机，再在同品级内按条目权重挑一件。</summary>
        static GachaPoolTable.Row Pick(List<GachaPoolTable.Row> pool, int minRank)
        {
            var eligible = new List<GachaPoolTable.Row>();
            var rarityTotals = new Dictionary<string, float>();
            float total = 0f;
            foreach (var row in pool)
            {
                if (Rank(row.rarity) < minRank) continue;
                if (row.weight <= 0f) continue;
                eligible.Add(row);
                float cur = rarityTotals.ContainsKey(row.rarity) ? rarityTotals[row.rarity] : 0f;
                rarityTotals[row.rarity] = cur + row.weight;
                total += row.weight;
            }
            if (eligible.Count == 0) return null;

            // 按品级权重抽一次
            float r = Random.value * total;
            string targetRarity = null;
            foreach (var kv in rarityTotals)
            {
                if (r <= kv.Value) { targetRarity = kv.Key; break; }
                r -= kv.Value;
            }
            if (targetRarity == null) targetRarity = eligible[eligible.Count - 1].rarity;

            // 同品级内再按条目权重挑
            var same = new List<GachaPoolTable.Row>();
            float sameTotal = 0f;
            foreach (var row in eligible)
            {
                if (row.rarity != targetRarity) continue;
                same.Add(row);
                sameTotal += row.weight;
            }
            if (same.Count == 0) return eligible[0];

            float rr = Random.value * sameTotal;
            foreach (var row in same)
            {
                if (rr <= row.weight) return row;
                rr -= row.weight;
            }
            return same[same.Count - 1];
        }

        public static void Report()
        {
            var st = St;
            Debug.Log($"[抽奖] 奖池 {GachaPoolTable.Count} 条 · 常驻 {SingleCost}/{TenCost} · 限定 {SingleCostFor("xianqi")}/{TenCostFor("xianqi")} 灵玉（常驻折扣 {VipSystem.TenDiscount:F2}）· 软保底 {SoftPity} 抽 / 硬保底 {HardPity} 抽 · 分池保底 常驻 {PitySoftLeftFor(DefaultPool)}/{PityHardLeftFor(DefaultPool)} · xianqi {PitySoftLeftFor("xianqi")}/{PityHardLeftFor("xianqi")}" +
                      (st != null ? $" · 累计 {st.totalPulls} 抽 · 硬保底剩余 {PityHardLeft}" : ""));
        }
    }
}
