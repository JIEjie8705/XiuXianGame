using System.Collections.Generic;
using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Core
{
    /// <summary>
    /// 成就 + 图鉴系统：唯一入口，数据来自 成就表_Achievement.csv / 图鉴表_Codex.csv。
    /// 进度与已解锁状态存到 persistentDataPath/achievement_save.json。
    /// </summary>
    public class AchievementSystem : MonoBehaviour
    {
        static AchievementSystem inst;
        public static AchievementSystem Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("AchievementSystem");
                    inst = go.AddComponent<AchievementSystem>();
                }
                return inst;
            }
        }

        [System.Serializable]
        class SaveData
        {
            public long totalKills;
            public long totalSpirit;
            public long totalCrits;
            public long bestHit;
            public long bestCombo;
            public long bestEnhance;
            public int maxLevel;
            public int realmIndex;
            public List<string> discovered = new List<string>();
            public List<string> unlocked = new List<string>();
            public List<string> killNames = new List<string>();
            public List<long> killValues = new List<long>();
        }

        SaveData data = new SaveData();
        bool loaded;

        // ---- 只读查询给 UI 用 ----
        public long TotalKills => data.totalKills;
        public long TotalSpirit => data.totalSpirit;
        public long BestHit => data.bestHit;
        public int MaxLevel => data.maxLevel;
        public int DiscoveredCount => data.discovered.Count;
        public int UnlockedCount => data.unlocked.Count;
        public bool IsUnlocked(string id) => data.unlocked.Contains(id);
        public bool IsDiscovered(string id) => data.discovered.Contains(id);

        // ---- 图鉴集齐加成 ----
        readonly List<CodexBonusRow> activeBonuses = new List<CodexBonusRow>();
        /// <summary>当前已生效的图鉴加成（UI 用）</summary>
        public List<CodexBonusRow> ActiveBonuses => activeBonuses;

        /// <summary>当前图鉴加成的合计属性</summary>
        public AttributeBonus CurrentCodexBonus()
        {
            var total = AttributeBonus.Zero;
            foreach (var b in activeBonuses) total += b.bonus;
            return total;
        }

        /// <summary>条件是否满足（out 已点亮数量 / 该类总数）</summary>
        bool BonusSatisfied(CodexBonusRow r, out int got, out int total)
        {
            got = 0; total = 0;
            switch (r.condType)
            {
                case "数量":
                    got = data.discovered.Count;
                    total = CodexTable.AllCodex.Count;
                    break;
                case "类别":
                    foreach (var row in CodexTable.AllCodex)
                    {
                        if (row.category != r.condTarget) continue;
                        total++;
                        if (data.discovered.Contains(row.id)) got++;
                    }
                    break;
                case "区域":
                {
                    // 区域按角色表算总数（同名怪物跨区域只算一次），图鉴命中的算已点亮
                    var names = new HashSet<string>();
                    foreach (var cr in CharacterTable.All)
                    {
                        if (cr.IsNpc || cr.region != r.condTarget) continue;
                        names.Add(cr.name);
                    }
                    total = names.Count;
                    foreach (var nm in names)
                    {
                        var row = CodexTable.FindCodex(nm, "怪物");
                        if (row != null && data.discovered.Contains(row.id)) got++;
                    }
                    break;
                }
                case "元素":
                    foreach (var row in CodexTable.AllCodex)
                    {
                        if (row.element != r.condTarget) continue;
                        total++;
                        if (data.discovered.Contains(row.id)) got++;
                    }
                    break;
                default:
                    return false;
            }

            if (total <= 0) return false;
            int need = r.needCount > 0 ? r.needCount : total;   // 0 = 全部点亮
            return got >= Mathf.Min(need, total);
        }

        /// <summary>给 UI 用：某条加成的达成进度</summary>
        public void BonusProgress(CodexBonusRow r, out int got, out int total)
        {
            EnsureLoaded();
            BonusSatisfied(r, out got, out total);
        }

        /// <summary>
        /// 重算图鉴加成并写到玩家属性上。点亮新图鉴、进游戏、读档后都要调一次。
        /// </summary>
        public void ApplyToPlayer(XiuXian.Character.CharacterStats target = null)
        {
            EnsureLoaded();

            var oldNames = new List<string>();
            foreach (var b in activeBonuses) oldNames.Add(b.id);

            activeBonuses.Clear();
            foreach (var r in CodexTable.AllBonuses)
            {
                int got, total;
                if (BonusSatisfied(r, out got, out total)) activeBonuses.Add(r);
            }

            var player = GameManager.Instance != null ? GameManager.Instance.GetPlayer() : null;
            var st = target;
            if (st == null && player != null) st = player.GetComponent<Character.CharacterStats>();
            if (st != null)
            {
                float oldBonusHp = st.codexBonus.maxHealth;
                st.codexBonus = CurrentCodexBonus();
                float deltaHp = st.codexBonus.maxHealth - oldBonusHp;
                if (deltaHp > 0f && st.profile != null)
                    st.profile.currentHealth = Mathf.Min(st.FinalMaxHealth, st.profile.currentHealth + deltaHp);
                st.OnStatsChanged?.Invoke();

                // 新生效的加成给个提示
                foreach (var b in activeBonuses)
                {
                    if (oldNames.Contains(b.id)) continue;
                    XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CA_CodexBonus", "图鉴加成生效：{0}", b.name));
                    XiuXian.Core.AudioSystem.Play("codex_bonus");
                }
            }
        }


        /// <summary>某条成就当前进度值</summary>
        public long ProgressOf(AchievementRow r)
        {
            EnsureLoaded();
            switch (r.type)
            {
                case "击杀":
                    if (r.target == "任意") return data.totalKills;
                    return KillCount(r.target);
                case "暴击": return data.totalCrits;
                case "单次伤害": return data.bestHit;
                case "连击": return data.bestCombo;
                case "灵石": return data.totalSpirit;
                case "强化": return data.bestEnhance;
                case "等级": return data.maxLevel;
                case "境界": return data.realmIndex;
                case "收集种类": return CountDiscoveredItems();
                case "图鉴": return data.discovered.Count;
                case "累计击杀": return data.totalKills;
                default: return 0;
            }
        }

        readonly Dictionary<string, long> killCounts = new Dictionary<string, long>();

        public long KillCount(string monsterName)
        {
            long v;
            return killCounts.TryGetValue(monsterName, out v) ? v : 0;
        }

        int CountDiscoveredItems()
        {
            int n = 0;
            foreach (var row in CodexTable.AllCodex)
                if (row.category == "物品" && data.discovered.Contains(row.id)) n++;
            return n;
        }

        // ================= 事件入口 =================

        public void OnKill(string monsterName)
        {
            EnsureLoaded();
            data.totalKills++;
            long kc = KillCount(monsterName);
            killCounts[monsterName] = kc + 1;

            DiscoverMonster(monsterName);
            CheckAll();
        }

        public void OnObtain(string itemName)
        {
            EnsureLoaded();
            DiscoverItem(itemName);
            CheckAll();
        }

        public void OnSpiritEarned(long amount)
        {
            if (amount <= 0) return;
            EnsureLoaded();
            data.totalSpirit += amount;
            CheckAll();
        }

        public void OnCrit()
        {
            EnsureLoaded();
            data.totalCrits++;
            CheckAll();
        }

        public void OnHit(float damage)
        {
            EnsureLoaded();
            long d = (long)damage;
            if (d > data.bestHit) { data.bestHit = d; CheckAll(); }
        }

        public void OnCombo(int combo)
        {
            EnsureLoaded();
            if (combo > data.bestCombo) { data.bestCombo = combo; CheckAll(); }
        }

        public void OnEnhance(int level)
        {
            EnsureLoaded();
            if (level > data.bestEnhance) { data.bestEnhance = level; CheckAll(); }
        }

        public void OnLevel(int level)
        {
            EnsureLoaded();
            if (level > data.maxLevel) { data.maxLevel = level; CheckAll(); }
        }

        public void OnRealm(CultivationRealm realm)
        {
            EnsureLoaded();
            int idx = (int)realm;
            if (idx > data.realmIndex) { data.realmIndex = idx; CheckAll(); }
        }

        // ================= 图鉴点亮 =================

        void DiscoverMonster(string monsterName)
        {
            var row = CodexTable.FindCodex(monsterName, "怪物");
            if (row == null) return;
            if (data.discovered.Contains(row.id)) return;

            data.discovered.Add(row.id);
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CA_CodexOn", "图鉴点亮：{0}（{1}）", row.name, row.element));
            XiuXian.Core.AudioSystem.Play("codex_unlock");
            XiuXian.UI.FloatingTextManager.Spawn(
                GetPlayerPos() + Vector3.up * 2.2f, "图鉴 +1", XiuXian.Core.UITheme.C("ui.c042"), 20f);
            ApplyToPlayer();
        }

        void DiscoverItem(string itemName)
        {
            var row = CodexTable.FindCodex(itemName, "物品");
            if (row == null) return;
            if (data.discovered.Contains(row.id)) return;

            data.discovered.Add(row.id);
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CA_CodexOn2", "图鉴点亮：{0}", row.name));
            XiuXian.Core.AudioSystem.Play("codex_unlock");
            ApplyToPlayer();
        }

        // ================= 结算 =================

        void CheckAll()
        {
            foreach (var r in CodexTable.AllAchievements)
            {
                if (data.unlocked.Contains(r.id)) continue;

                // 收集/图鉴类成就按“等值进度”比较
                long p = r.targetValue <= 0 ? 0 : ProgressOf(r);
                if (p < r.targetValue) continue;

                data.unlocked.Add(r.id);
                GrantReward(r);
                Save();
            }
        }

        void GrantReward(AchievementRow r)
        {
            var player = GameManager.Instance != null ? GameManager.Instance.GetPlayer() : null;
            if (player != null)
            {
                var st = player.GetComponent<Character.CharacterStats>();
                if (st != null)
                {
                    if (r.rewardStones > 0) st.profile.spiritStones += r.rewardStones;
                    if (r.rewardCultivation > 0)
                    {
                        var cult = player.GetComponent<Cultivation.CultivationSystem>();
                        if (cult != null) cult.AddCultivationPoints(r.rewardCultivation);
                    }
                }
            }

            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CA_Achieve", "成就达成：{0}　灵石+{1} 修为+{2}", r.name, r.rewardStones, r.rewardCultivation));
            XiuXian.Core.AudioSystem.Play("achieve");
            XiuXian.UI.FloatingTextManager.Spawn(
                GetPlayerPos() + Vector3.up * 2.4f, $"成就达成：{r.name}", XiuXian.Core.UITheme.C("pal.fx_damage"), 22f);
        }

        Vector3 GetPlayerPos()
        {
            var p = GameObject.FindWithTag("Player");
            return p != null ? p.transform.position : Vector3.zero;
        }

        // ================= 存档 =================

        void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            Load();
        }

        string SavePath => SaveSlots.PathFor("achievement_save.json");

        void Load()
        {
            try
            {
                if (System.IO.File.Exists(SavePath))
                {
                    string json = System.IO.File.ReadAllText(SavePath);
                    var d = JsonUtility.FromJson<SaveData>(json);
                    if (d != null)
                    {
                        data = d;
                        if (data.discovered == null) data.discovered = new List<string>();
                        if (data.unlocked == null) data.unlocked = new List<string>();
                        if (data.killNames == null) data.killNames = new List<string>();
                        if (data.killValues == null) data.killValues = new List<long>();
                        // 还原按怪物细分的击杀计数
                        killCounts.Clear();
                        for (int i = 0; i < data.killNames.Count && i < data.killValues.Count; i++)
                            killCounts[data.killNames[i]] = data.killValues[i];
                        Debug.Log($"[成就] 已读取存档：解锁 {data.unlocked.Count}，图鉴 {data.discovered.Count}");
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[成就] 读取存档失败: {e.Message}");
            }
        }

        public void Save()
        {
            try
            {
                // 击杀计数转成两个列表再序列化
                data.killNames.Clear();
                data.killValues.Clear();
                foreach (var kv in killCounts)
                {
                    data.killNames.Add(kv.Key);
                    data.killValues.Add(kv.Value);
                }
                System.IO.File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[成就] 写存档失败: {e.Message}");
            }
        }

        void OnApplicationQuit() { Save(); }
        void OnDestroy() { if (inst == this) Save(); }
    }
}
