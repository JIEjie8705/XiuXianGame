using System.Collections.Generic;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.Combat
{
    /// <summary>
    /// 秘境爬塔：按 秘境层数表_Abyss.csv 一层层刷怪，清空进下一层，
    /// 层数/怪物/倍率/奖励全部走 CSV。按 L 开始，再按 L 撤退。
    /// </summary>
    public class TowerSystem : MonoBehaviour
    {
        public static TowerSystem Instance { get; private set; }

        enum Phase { Idle, Fight, Gap }
        Phase phase = Phase.Idle;
        int floor;
        float timer;

        readonly List<GameObject> spawned = new List<GameObject>();
        readonly List<GameObject> minions = new List<GameObject>();

        public static int BestFloor
        {
            get => PlayerPrefs.GetInt("XiuXian_TowerBest_" + SaveSlots.Current, 0);
            private set { PlayerPrefs.SetInt("XiuXian_TowerBest_" + SaveSlots.Current, value); PlayerPrefs.Save(); }
        }

        public static bool IsRunning => Instance != null && Instance.phase != Phase.Idle;

        void Awake() { Instance = this; }

        void Start()
        {
            Log($"就绪：共 {AbyssTable.All.Count} 层，当前最深 {BestFloor} 层（按 {XiuXian.Core.KeyBindings.Label("Tower", "L")} 开始）");
        }

        void Update()
        {
            if (XiuXian.Core.KeyBindings.Down("Tower"))
            {
                if (phase == Phase.Idle) Enter();
                else Exit("主动撤退");
            }

            if (phase == Phase.Fight)
            {
                if (AliveCount() <= 0) OnFloorCleared();
                var p = PlayerTransform();
                if (p != null)
                {
                    var st = p.GetComponent<XiuXian.Character.CharacterStats>();
                    if (st != null && st.IsDead()) Exit("陨落，塔中幻境消散");
                }
            }
            else if (phase == Phase.Gap)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f) StartFloor(floor + 1);
            }
        }

        public void Enter()
        {
            if (phase != Phase.Idle) return;
            floor = 0;
            BestFloor = Mathf.Max(BestFloor, floor);
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("TOWER_Enter", "踏入门户，秘境开启（按 {0} 可随时撤退）", XiuXian.Core.KeyBindings.Label("Tower", "L")));
            StartFloor(1 + Mathf.Max(0, 0));
        }

        void StartFloor(int f)
        {
            var w = AbyssTable.Get(f);
            if (w == null)
            {
                FinishTower();
                return;
            }
            floor = f;
            phase = Phase.Fight;
            ClearSpawned();

            var player = PlayerTransform();
            if (player == null) { phase = Phase.Idle; return; }

            var row = CharacterTable.Get(w.monster, GameManager.HomeRegion);
            if (row == null) row = CharacterTable.Get(w.monster);
            if (row == null)
            {
                Log($"第 {f} 层角色表缺 {w.monster}，跳过");
                OnFloorCleared();
                return;
            }

            int total = Mathf.Max(1, w.count);
            for (int i = 0; i < total; i++)
            {
                float ang = (360f / total) * i + Random.Range(-18f, 18f);
                Vector3 pos = player.position + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, Mathf.Sin(ang * Mathf.Deg2Rad)) * w.radius;
                pos.y = player.position.y;

                var go = MonsterFactory.Create(row.name, XiuXian.Core.UITheme.C("ui.c154"), pos);
                go.name = $"Tower_F{f}_{row.name}";
                var ai = go.AddComponent<XiuXian.Character.MonsterAI>();
                ai.moveSpeed = row.moveSpeed;
                ai.detectRange = 20f;
                ai.attackRange = 2f;
                ai.attackCooldown = 2f;
                ai.attackDamage = row.atk * w.atkMul;
                ai.expReward = row.exp;
                ai.respawnDelay = 0f;

                var st = go.GetComponent<XiuXian.Character.CharacterStats>();
                if (st != null)
                {
                    if (st.profile == null) st.profile = new XiuXian.Data.CharacterProfile();
                    st.profile.characterName = row.name;
                    st.profile.level = row.level + w.levelBonus;
                    st.profile.maxHealth = Mathf.Max(10f, row.hp * w.hpMul);
                    st.profile.currentHealth = st.profile.maxHealth;
                    st.profile.attack = row.atk * w.atkMul;
                    st.profile.defense = row.def;
                    st.profile.speed = row.moveSpeed;
                    st.element = row.element;
                }

                bool isBoss = row.name.Contains("妖王");
                if (isBoss)
                {
                    XiuXian.Character.EliteAffix.Attach(go, row.level + w.levelBonus, 2);
                    go.AddComponent<BossPhaseController>();
                    go.name = $"Tower_首领_{row.name}";
                }
                else if (w.eliteChance > 0f && EliteAffixTable.All.Count > 0 && Random.value < w.eliteChance)
                {
                    XiuXian.Character.EliteAffix.Attach(go, row.level + w.levelBonus, 1);
                }

                RespawnEffect.Play(go.transform.position, XiuXian.Core.UITheme.C("ui.c155"));
                spawned.Add(go);
            }

            XiuXian.Core.AudioSystem.Play("tide_wave");
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("TOWER_FloorStart", "秘境第 {0} 层：{1}（{2} 只）", f, w.desc, total));
            Log($"进入第 {f} 层 {row.name}x{total} hpMul={w.hpMul} atkMul={w.atkMul}");
        }

        void OnFloorCleared()
        {
            var w = AbyssTable.Get(floor);
            spawned.Clear();
            if (w == null) { FinishTower(); return; }

            var player = PlayerTransform();
            var st = player != null ? player.GetComponent<XiuXian.Character.CharacterStats>() : null;
            if (st != null && st.profile != null)
            {
                st.profile.spiritStones += w.stones;
                RewardItem(player, w.itemName, w.itemCount);
                st.OnStatsChanged?.Invoke();
                XiuXian.UI.UIManager.Instance?.UpdateHUD();
                XiuXian.UI.UIManager.Instance?.RefreshInventoryUI();
            }
            XiuXian.Core.AudioSystem.Play("tide_clear");
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("TOWER_FloorClear", "第 {0} 层通过：灵石 +{1}{2}",
                floor, w.stones,
                string.IsNullOrEmpty(w.itemName) ? "" : $"、{w.itemName}×{w.itemCount}"));
            Log($"第 {floor} 层清空，奖励灵石 {w.stones}" +
                (string.IsNullOrEmpty(w.itemName) ? "" : $" 物品 {w.itemName}x{w.itemCount}"));

            BestFloor = Mathf.Max(BestFloor, floor);
            phase = Phase.Gap;
            timer = 3f;
        }

        void FinishTower()
        {
            int cleared = Mathf.Max(0, floor - 1);
            BestFloor = Mathf.Max(BestFloor, cleared);
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("TOWER_AllClear", "秘境全通！共 {0} 层，最深记录 {1} 层", cleared, BestFloor));
            Log($"全通：清 {cleared} 层，最深 {BestFloor} 层");
            phase = Phase.Idle;
            floor = 0;
            ClearSpawned();
        }

        /// <summary>GM 调试：直接判定本层清空</summary>
        public void DebugClearFloor()
        {
            if (phase != Phase.Fight) return;
            OnFloorCleared();
        }

        public void Exit(string reason)
        {
            if (phase == Phase.Idle) return;
            Log($"退出爬塔（{reason}），止步第 {floor} 层");
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("TOWER_Leave", "离开秘境（{0}），止步第 {1} 层", reason, floor));
            BestFloor = Mathf.Max(BestFloor, Mathf.Max(0, floor - 1));
            phase = Phase.Idle;
            floor = 0;
            ClearSpawned();
        }

        int AliveCount()
        {
            int n = 0;
            foreach (var go in spawned)
            {
                if (go == null) continue;
                var st = go.GetComponent<XiuXian.Character.CharacterStats>();
                if (st == null || st.profile == null) continue;
                if (st.profile.currentHealth > 0) n++;
            }
            return n;
        }

        void ClearSpawned()
        {
            foreach (var go in spawned) if (go != null) Destroy(go);
            spawned.Clear();
            foreach (var go in minions) if (go != null) Destroy(go);
            minions.Clear();
        }

        Transform PlayerTransform()
        {
            var go = GameObject.FindWithTag("Player");
            if (go == null && GameManager.Instance != null) go = GameManager.Instance.GetPlayer();
            return go != null ? go.transform : null;
        }

        void RewardItem(Transform player, string itemName, int count)
        {
            if (string.IsNullOrEmpty(itemName) || count <= 0) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.itemDatabase == null) return;
            XiuXian.Data.ItemData found = null;
            foreach (var it in gm.itemDatabase) if (it != null && it.itemName == itemName) { found = it; break; }
            if (found == null) { Log($"物品库缺 {itemName}，未发放"); return; }
            var inv = player != null ? player.GetComponent<XiuXian.Inventory.InventorySystem>() : null;
            if (inv != null) inv.AddItem(found, count);
        }

        void Log(string msg)
        {
            try
            {
                string p = System.IO.Path.Combine(Application.persistentDataPath, "tower_state.log");
                System.IO.File.AppendAllText(p, $"{System.DateTime.Now:HH:mm:ss} [Tower] {msg}\n");
            }
            catch { }
        }
    }
}
