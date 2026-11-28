using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;
using XiuXian.Data;

namespace XiuXian.Dungeon
{
    /// <summary>
    /// 副本运行时系统 —— 挂在场景独立 GameObject 上。
    /// 主世界动态生成「秘境入口」，靠近按 G 打开副本选择面板；
    /// 进入后在远处动态生成独立竞技场与怪物（含 Boss 波），Boss 全灭即通关发奖；
    /// 玩家倒下或按 G 撤退则无奖励返回。通关/首通记录写入独立存档 dungeon_save.json。
    /// UI 运行时用纯色+文字动态生成。快捷键 G（上下文：门口=选择面板，副本内=撤退面板）。
    /// </summary>
    public class DungeonSystem : MonoBehaviour
    {
        public static DungeonSystem Instance { get; private set; }

        // ---------- 内置副本表 ----------
        static readonly DungeonData[] Dungeons =
        {
            new DungeonData
            {
                dungeonId = "d_cave",
                title = "妖兽洞窟",
                description = "山中妖王率妖兵盘踞洞窟，除之可得其藏金。推荐 4 级以上前往。",
                waves = new[]
                {
                    new SpawnGroup { monsterName = "妖兵", count = 4, level = 4, hp = 70f, attack = 12f, defense = 3f,
                        moveSpeed = 3.5f, scale = 0.9f, expReward = 80, spiritStoneReward = 40,
                        color = XiuXian.Core.UITheme.C("pal.danger_soft"),
                        drops = new[] { D("回血丹", 0.3f, 1, 1), D("灵石", 0.3f, 2, 5) } },
                    new SpawnGroup { monsterName = "妖王·青狼", count = 1, level = 6, hp = 320f, attack = 22f, defense = 8f,
                        moveSpeed = 3.2f, scale = 1.8f, expReward = 400, spiritStoneReward = 200,
                        color = XiuXian.Core.UITheme.C("pal.fx_pink"), isBoss = true,
                        minionName = "狼崽", summonCount = 2, minionHp = 45f, minionAtk = 8f, minionExp = 40,
                        drops = new[]
                        {
                            D("铁剑", 0.35f, 1, 1),
                            D("布鞋", 0.3f, 1, 1),
                            D("聚灵丹", 0.5f, 1, 2),
                            D("灵石", 1f, 10, 20),
                        } },
                },
                reward = new DungeonReward { gold = 1500, spiritStones = 400, exp = 800 },
                firstClearBonus = new DungeonReward { gold = 1000, spiritStones = 500, exp = 500 },
            },
            new DungeonData
            {
                dungeonId = "d_ghost",
                title = "幽冥地宫",
                description = "地宫阴气森森，鬼王率阴兵镇守，凶险非常。推荐 8 级以上前往。",
                waves = new[]
                {
                    new SpawnGroup { monsterName = "阴兵", count = 6, level = 8, hp = 130f, attack = 20f, defense = 6f,
                        moveSpeed = 3.6f, scale = 0.95f, expReward = 150, spiritStoneReward = 80,
                        color = XiuXian.Core.UITheme.C("ui.c135"),
                        drops = new[] { D("回灵丹", 0.3f, 1, 1), D("灵石", 0.35f, 4, 8) } },
                    new SpawnGroup { monsterName = "鬼王", count = 1, level = 10, hp = 900f, attack = 38f, defense = 14f,
                        moveSpeed = 3.0f, scale = 2.2f, expReward = 800, spiritStoneReward = 500,
                        color = XiuXian.Core.UITheme.C("ui.c194"), isBoss = true,
                        minionName = "鬼仆", summonCount = 3, minionHp = 80f, minionAtk = 14f, minionExp = 90,
                        drops = new[]
                        {
                            D("青锋剑", 0.4f, 1, 1),
                            D("青铜盔", 0.4f, 1, 1),
                            D("灵玉坠", 0.3f, 1, 1),
                            D("纳戒", 0.2f, 1, 1),
                            D("悟道丹", 0.5f, 1, 1),
                            D("破境丹", 0.35f, 1, 1),
                            D("升仙丹", 0.12f, 1, 1),
                            D("灵石", 1f, 30, 60),
                        } },
                },
                reward = new DungeonReward { gold = 4000, spiritStones = 1200, exp = 2000 },
                firstClearBonus = new DungeonReward { gold = 2500, spiritStones = 1500, exp = 1000 },
            },
        };

        /// <summary>掉落表快捷构造。</summary>
        static XiuXian.Character.MonsterAI.DropEntry D(string itemName, float chance, int min, int max)
        {
            var d = new XiuXian.Character.MonsterAI.DropEntry();
            d.itemName = itemName; d.chance = chance; d.minCount = min; d.maxCount = max;
            return d;
        }

        // ---------- 世界布局 ----------
        static readonly Vector3 GatePosition = new Vector3(0f, 1f, -8f);   // 主世界入口
        static readonly Vector3 ArenaCenter = new Vector3(500f, 0f, 500f); // 副本竞技场（远离主世界）
        const float GateRange = 6f;
        const float ArenaSize = 40f;

        // ---------- 运行时状态 ----------
        class MonsterRuntime { public CharacterStats stats; public bool isBoss; }
        readonly List<MonsterRuntime> monsters = new List<MonsterRuntime>();
        GameObject arenaRoot;
        GameObject gateGO;
        DungeonData current;
        bool inDungeon;
        readonly HashSet<string> firstCleared = new HashSet<string>();

        CharacterStats playerStats;
        PlayerController playerController;
        GameObject playerGO;

        // ---------- UI ----------
        Font uiFont;
        GameObject panel;
        Text panelBody;
        Button primaryButton;
        Text primaryLabel;
        readonly List<GameObject> panelRows = new List<GameObject>();
        Transform panelRowParent;
        Text trackerText;
        TextMesh gateTextMesh;
        float pollTimer;

        static readonly Color PanelBg = XiuXian.Core.UITheme.C("pal.panel_bg");
        static readonly Color RowBg = XiuXian.Core.UITheme.C("pal.row_bg");
        static readonly Color Gold = XiuXian.Core.UITheme.C("pal.gold");
        static readonly Color TextMain = XiuXian.Core.UITheme.C("pal.text_main");
        static readonly Color CReady = XiuXian.Core.UITheme.C("ui.c041");
        static readonly Color CDone = XiuXian.Core.UITheme.C("pal.text_dim");

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            SyncWavesFromTable();
        }

        /// <summary>
        /// 用角色表（区域 = 副本名）覆盖代码里的波次数值。
        /// 表里没配该副本就保留内置默认，保证不会因为缺行而入不了副本。
        /// </summary>
        void SyncWavesFromTable()
        {
            foreach (var d in Dungeons)
            {
                var rows = XiuXian.Core.CharacterTable.InRegion(d.title);
                if (rows.Count == 0) continue;

                var minions = new System.Collections.Generic.List<XiuXian.Core.CharacterRow>();
                var waves = new System.Collections.Generic.List<SpawnGroup>();
                XiuXian.Core.CharacterRow bossRow = null;

                foreach (var r in rows)
                {
                    if (r.category.Contains("副本小怪")) { minions.Add(r); continue; }
                    if (r.IsBoss) { bossRow = r; continue; }

                    waves.Add(new SpawnGroup
                    {
                        monsterName = r.name,
                        count = r.count,
                        level = r.level,
                        hp = r.hp, attack = r.atk, defense = r.def,
                        moveSpeed = r.moveSpeed, scale = r.bodyScale,
                        expReward = r.exp, spiritStoneReward = r.exp / 2,
                        color = XiuXian.Core.UITheme.C("pal.danger_soft"),
                        isBoss = false,
                    });
                }

                if (bossRow != null)
                {
                    var g = new SpawnGroup
                    {
                        monsterName = bossRow.name,
                        count = 1,
                        level = bossRow.level,
                        hp = bossRow.hp, attack = bossRow.atk, defense = bossRow.def,
                        moveSpeed = bossRow.moveSpeed, scale = bossRow.bodyScale,
                        expReward = bossRow.exp, spiritStoneReward = bossRow.exp * 2,
                        color = XiuXian.Core.UITheme.C("pal.fx_pink"),
                        isBoss = true,
                    };
                    if (minions.Count > 0)
                    {
                        var mi = minions[0];
                        g.minionName = mi.name;
                        g.summonCount = mi.count;
                        g.minionHp = mi.hp;
                        g.minionAtk = mi.atk;
                        g.minionExp = (int)mi.exp;
                    }
                    waves.Add(g);
                }

                if (waves.Count > 0)
                {
                    d.waves = waves.ToArray();
                    Debug.Log($"[副本] {d.title} 波次已按角色表刷新：{waves.Count} 组");
                }
            }
        }

        void Start()
        {
            Load();
            EnsurePlayer();
            BuildGate();
            BuildUI();
            RefreshUI();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            pollTimer += Time.deltaTime;
            if (pollTimer >= 0.4f)
            {
                pollTimer = 0f;
                EnsurePlayer();
                if (inDungeon) TickDungeon();
            }

            if (XiuXian.Core.KeyBindings.Down("PanelDungeon"))
            {
                if (inDungeon) TogglePanel();          // 副本内：撤退面板
                else if (NearGate()) TogglePanel();    // 门口：副本选择面板
                else XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("DUNGEON_NeedEntrance", "走近「秘境入口」后按 {0} 挑战副本", XiuXian.Core.KeyBindings.Label("PanelDungeon", "G")));
            }
        }

        bool NearGate()
        {
            return playerGO != null && gateGO != null &&
                Vector3.Distance(playerGO.transform.position, gateGO.transform.position) <= GateRange;
        }

        /// <summary>读档重建玩家后旧引用失效（Unity 假 null），惰性重新绑定。</summary>
        void EnsurePlayer()
        {
            if (playerGO != null && playerStats != null) return;
            var po = GameObject.FindGameObjectWithTag("Player");
            if (po == null) return;
            playerGO = po;
            playerStats = po.GetComponent<CharacterStats>();
            playerController = po.GetComponent<PlayerController>();
        }

        // ================= 主世界入口 =================
        void BuildGate()
        {
            if (gateGO != null) return;
            gateGO = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            gateGO.name = "DungeonGate";
            gateGO.transform.position = GatePosition;
            gateGO.transform.localScale = new Vector3(1.6f, 0.6f, 1.6f);
            var rend = gateGO.GetComponent<Renderer>();
            var mat = new Material(Shader.Find("Standard"));
            mat.color = XiuXian.Core.UITheme.C("ui.c204");
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", XiuXian.Core.UITheme.C("ui.c195"));
            rend.sharedMaterial = mat;

            var promptGO = new GameObject("GatePrompt");
            promptGO.transform.SetParent(gateGO.transform, false);
            promptGO.transform.localPosition = new Vector3(0f, 5.0f, 0f);   // 抬到石门上沿，别被门美术挡住
            promptGO.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var text = promptGO.AddComponent<TextMesh>();
            gateTextMesh = text;   // 切语言时同步刷新
            text.text = GatePrompt();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 48;
            text.characterSize = 0.08f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = XiuXian.Core.UITheme.C("ui.c196");

            // 石拱门美术：原圆柱只作触发垫片，已隐藏
            XiuXian.World.StandeeArt.Stand(gateGO, "fubenmen", 4.4f);
        }

        // ================= 进入 / 退出副本 =================
        public void EnterDungeon(string dungeonId)
        {
            if (inDungeon) return;
            DungeonData found = null;
            foreach (var d in Dungeons) if (d.dungeonId == dungeonId) found = d;
            if (found == null) { XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("DUNGEON_NotFound", "找不到该副本")); return; }
            EnsurePlayer();
            if (playerGO == null) { XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("DUNGEON_PlayerNotReady", "玩家未就绪")); return; }

            current = found;
            inDungeon = true;
            ClosePanel();
            SpawnArena();
            Teleport(new Vector3(ArenaCenter.x, 1f, ArenaCenter.z - 14f));
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("DUNGEON_Enter", "进入副本「{0}」，击败 Boss 即可通关（按 {1} 撤退）", found.title, XiuXian.Core.KeyBindings.Label("PanelDungeon", "G")));
            XiuXian.Core.AudioSystem.Play("portal");
            XiuXian.Core.AudioSystem.PlayBgm("bgm_dungeon");
            RefreshUI();
        }

        /// <summary>结束副本。won=true 时发放通关与首通奖励。</summary>
        void ExitDungeon(bool won)
        {
            if (!inDungeon) return;
            string title = current != null ? current.title : "";

            if (won && current != null)
            {
                var rw = current.reward;
                bool first = !firstCleared.Contains(current.dungeonId);
                GrantReward(rw);
                string msg = XiuXian.Core.TextTable.Format("ui.dg_clear", "通关「{0}」！奖励 {1}", title, rw.Describe());
                if (first)
                {
                    GrantReward(current.firstClearBonus);
                    firstCleared.Add(current.dungeonId);
                    msg += XiuXian.Core.TextTable.Format("ui.dg_first_bonus", "　首通额外 {0}", current.firstClearBonus.Describe());
                    // 首通额外给缘签（数量/周期上限在 抽奖产出_GachaIncome.csv）
                    XiuXian.Gacha.GachaIncome.Award("dungeon_first", current.dungeonId, false);
                }
                Save();
                XiuXian.UI.UIManager.Instance?.ShowNotification(msg);
            }
            else if (!won)
            {
                XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("DUNGEON_Exit", "已退出副本「{0}」（无奖励）", title));
            }

            ClearArena();
            current = null;
            inDungeon = false;
            XiuXian.Core.AudioSystem.PlayBgm("bgm_field");
            Teleport(new Vector3(GatePosition.x, 1f, GatePosition.z - 3f));
            ClosePanel();
            RefreshUI();
        }

        void GrantReward(DungeonReward rw)
        {
            if (rw == null || playerStats == null) return;
            playerStats.profile.gold += rw.gold;
            playerStats.profile.spiritStones += rw.spiritStones;
            if (rw.exp > 0) playerStats.GainExperience(rw.exp);
            playerStats.OnStatsChanged?.Invoke();
        }

        // ================= 竞技场与怪物生成 =================
        void SpawnArena()
        {
            ClearArena();
            arenaRoot = new GameObject("DungeonArena");
            arenaRoot.transform.position = ArenaCenter;

            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) groundLayer = 8;

            // 地面（Ground 层：点击移动射线可命中）
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "ArenaGround";
            ground.transform.SetParent(arenaRoot.transform, false);
            ground.transform.localPosition = Vector3.zero;
            ground.transform.localScale = new Vector3(ArenaSize / 10f, 1f, ArenaSize / 10f);
            ground.layer = groundLayer;
            var gmat = new Material(Shader.Find("Standard"));
            gmat.color = XiuXian.Core.UITheme.C("ui.c197");
            ground.GetComponent<Renderer>().sharedMaterial = gmat;

            // 隐形围墙（Default 层，与主世界边界墙同法）
            var wallMat = new Material(Shader.Find("Standard"));
            wallMat.color = XiuXian.Core.UITheme.C("ui.c043");
            var half = ArenaSize * 0.5f;
            var walls = new (string name, Vector3 pos, Vector3 scale)[]
            {
                ("Wall_N", new Vector3(0f, 5f, half), new Vector3(ArenaSize + 4f, 10f, 2f)),
                ("Wall_S", new Vector3(0f, 5f, -half), new Vector3(ArenaSize + 4f, 10f, 2f)),
                ("Wall_E", new Vector3(half, 5f, 0f), new Vector3(2f, 10f, ArenaSize + 4f)),
                ("Wall_W", new Vector3(-half, 5f, 0f), new Vector3(2f, 10f, ArenaSize + 4f)),
            };
            foreach (var w in walls)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = w.name;
                wall.transform.SetParent(arenaRoot.transform, false);
                wall.transform.localPosition = w.pos;
                wall.transform.localScale = w.scale;
                wall.layer = 0;
                var rend = wall.GetComponent<Renderer>();
                rend.sharedMaterial = wallMat;
                rend.enabled = false;
            }

            // 生成怪物：普通怪环形分布，Boss 居中偏北
            int spawnIndex = 0;
            foreach (var g in current.waves)
            {
                for (int i = 0; i < g.count; i++)
                {
                    Vector3 pos;
                    if (g.isBoss)
                    {
                        pos = ArenaCenter + new Vector3(0f, 1.5f * g.scale, 8f);
                    }
                    else
                    {
                        float ang = (spawnIndex * 137.5f) * Mathf.Deg2Rad; // 黄金角散开
                        float r = 9f + (spawnIndex % 3) * 3.5f;
                        pos = ArenaCenter + new Vector3(Mathf.Cos(ang) * r, 1f * g.scale, Mathf.Sin(ang) * r);
                        spawnIndex++;
                    }
                    SpawnMonster(g, pos);
                }
            }
        }

        void SpawnMonster(SpawnGroup g, Vector3 pos)
        {
            // 统一走怪物工厂：有模型就上模型，名字对不上才退回胶囊占位
            var m = XiuXian.Core.MonsterFactory.Create(
                g.monsterName, g.color, pos, 1.9f * Mathf.Max(0.5f, g.scale));
            m.name = g.monsterName;
            m.tag = "Monster";
            if (arenaRoot != null) m.transform.SetParent(arenaRoot.transform, true);

            var mrb = m.GetComponent<Rigidbody>();
            if (mrb == null) mrb = m.AddComponent<Rigidbody>();
            mrb.mass = 1f;

            var stats = m.AddComponent<CharacterStats>();
            stats.profile = new CharacterProfile
            {
                characterName = g.monsterName,
                level = g.level,
                maxHealth = g.hp, currentHealth = g.hp,
                maxMana = 0f, currentMana = 0f,
                attack = g.attack, defense = g.defense, speed = g.moveSpeed,
            };
            var row = XiuXian.Core.CharacterTable.Get(g.monsterName);
            if (row != null) stats.element = row.element;

            var ai = m.AddComponent<MonsterAI>();
            ai.patrolRadius = 6f;            ai.detectRange = 25f;
            ai.attackRange = 2.5f;
            ai.attackDamage = g.attack;
            ai.attackCooldown = 2.2f;
            ai.moveSpeed = g.moveSpeed;
            ai.expReward = g.expReward;
            ai.spiritStoneReward = g.spiritStoneReward;
            ai.cultivationReward = g.expReward / 2;   // 副本怪同样给修为，与主世界规则一致
            ai.drops = g.drops;
            // CSV 掉落表标签：d_cave(4-6级)→炼气副本，d_ghost(8-10级)→筑基副本
            ai.sceneTag = (current != null && current.dungeonId == "d_ghost") ? "筑基副本" : "炼气副本";
            ai.dropType = g.isBoss ? "boss" : "normal";

            // Boss 战：挂强化组件，获得蓄力冲锋 / 半血召唤 / 残血狂暴
            if (g.isBoss)
            {
                var boss = m.AddComponent<XiuXian.Character.BossAI>();
                boss.minionName = g.minionName;
                boss.summonCount = g.summonCount;
                boss.minionHp = g.minionHp;
                boss.minionAtk = g.minionAtk;
                boss.minionExp = g.minionExp;

                // 再叠一层「分阶段」：按 Boss阶段表_BossPhase.csv 的 70/50/30/15% 触发震地/狂暴/回血。
                // BossAI 已经在半血召唤爪牙，这里抑制阶段表的召唤动作，避免同一血线召唤两次。
                var phase = m.AddComponent<XiuXian.Combat.BossPhaseController>();
                phase.suppressSummon = true;
            }

            monsters.Add(new MonsterRuntime { stats = stats, isBoss = g.isBoss });
        }

        void ClearArena()
        {
            monsters.Clear();
            if (arenaRoot != null) Destroy(arenaRoot);
            arenaRoot = null;
        }

        void Teleport(Vector3 pos)
        {
            if (playerGO == null) return;
            playerController?.StopMoving();
            playerGO.transform.position = pos;
            var rb = playerGO.GetComponent<Rigidbody>();
            if (rb != null) rb.velocity = Vector3.zero;

            // 相机平滑跟随会“飞”过去，这里直接瞬移到位
            var cam = FindObjectOfType<XiuXian.Camera.CameraController>();
            if (cam != null)
                cam.transform.position = pos - cam.transform.forward * cam.distance;
        }

        // ================= 副本状态轮询（胜负/玩家状态）=================
        void TickDungeon()
        {
            if (playerStats == null) return;

            // 玩家倒下：半血复活送回入口，无奖励
            if (playerStats.profile.currentHealth <= 0f)
            {
                playerStats.profile.currentHealth = playerStats.FinalMaxHealth * 0.5f;
                playerStats.OnHealthChanged?.Invoke();
                ExitDungeon(false);
                XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("DUNGEON_Fail", "你身受重伤，被同门救回……副本失败"));
                return;
            }

            int bossAlive = 0, mobAlive = 0;
            for (int i = monsters.Count - 1; i >= 0; i--)
            {
                var mr = monsters[i];
                bool dead = mr.stats == null || mr.stats.profile == null || mr.stats.profile.currentHealth <= 0f;
                if (dead) { monsters.RemoveAt(i); continue; }
                if (mr.isBoss) bossAlive++; else mobAlive++;
            }

            if (bossAlive == 0) ExitDungeon(true);
        }

        // ================= 存档（独立文件）=================
        [System.Serializable]
        class DungeonSaveData { public int version = 1; public List<string> firstCleared = new List<string>(); }

        string SavePath => XiuXian.Core.SaveSlots.PathFor("dungeon_save.json");

        void Save()
        {
            try
            {
                var data = new DungeonSaveData();
                data.firstCleared.AddRange(firstCleared);
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            }
            catch (System.Exception e) { Debug.LogWarning("[副本] 存档失败: " + e.Message); }
        }

        void Load()
        {
            try
            {
                if (!File.Exists(SavePath)) return;
                var data = JsonUtility.FromJson<DungeonSaveData>(File.ReadAllText(SavePath));
                if (data == null || data.firstCleared == null) return;
                foreach (var id in data.firstCleared) firstCleared.Add(id);
                Debug.Log("[副本] 已读取副本存档，首通数 " + firstCleared.Count);
            }
            catch (System.Exception e) { Debug.LogWarning("[副本] 读档失败: " + e.Message); }
        }

        // ================= UI（纯色 + 文字，简洁风）=================
        Text MakeText(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }

        GameObject MakeButton(Transform parent, string name, string label, Vector2 size, Vector2 pos, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.color = RowBg;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            c.highlightedColor = XiuXian.Core.UITheme.C("pal.btn_highlight_strong");
            c.pressedColor = XiuXian.Core.UITheme.C("pal.btn_highlight");
            b.colors = c;
            var t = MakeText(go.transform, "Label", label, 15, TextMain);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return go;
        }

        void BuildUI()
        {
            // 与任务面板同样的坑：飘字/头顶血条会运行时创建 WorldSpace Canvas，
            // FindObjectOfType<Canvas> 可能抓到那种画布，面板"开了但看不见"。
            // 必须优先选取屏幕画布。
            Canvas canvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
            {
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) { canvas = c; break; }
            }
            if (canvas == null) canvas = FindObjectOfType<Canvas>();
            if (canvas == null) return;
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            panel = new GameObject("DungeonPanel", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(760f, 520f);
            panel.AddComponent<Image>().color = PanelBg;

            var title = MakeText(panel.transform, "Title",
                XiuXian.Core.TextTable.Format("ui.dg_title", "秘境副本（{0} 开关）", XiuXian.Core.KeyBindings.Label("PanelDungeon", "G")), 22, Gold);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -42f);
            trt.offsetMax = new Vector2(0f, -8f);

            var rowsGO = new GameObject("Rows", typeof(RectTransform));
            rowsGO.transform.SetParent(panel.transform, false);
            var rr = (RectTransform)rowsGO.transform;
            rr.anchorMin = new Vector2(0f, 0f);
            rr.anchorMax = new Vector2(1f, 1f);
            rr.offsetMin = new Vector2(24f, 70f);
            rr.offsetMax = new Vector2(-24f, -56f);
            panelRowParent = rowsGO.transform;

            panel.SetActive(false);

            // 右上追踪（在任务追踪区下方）
            trackerText = MakeText(canvas.transform, "DungeonTracker", "", 15, TextMain);
            var tk = trackerText.rectTransform;
            tk.anchorMin = tk.anchorMax = new Vector2(1f, 1f);
            tk.pivot = new Vector2(1f, 1f);
            tk.anchoredPosition = new Vector2(-16f, -430f);
            tk.sizeDelta = new Vector2(360f, 80f);
            trackerText.alignment = TextAnchor.UpperRight;
        }

        string GatePrompt()
        {
            return XiuXian.Core.TextTable.Get("ui.dg_gate", "秘境入口") + "\n"
                + XiuXian.Core.TextTable.Format("ui.dg_gate_action", "[{0}] 挑战副本", XiuXian.Core.KeyBindings.Label("PanelDungeon", "G"));
        }

        /// <summary>切语言时重建副本面板并刷新入口提示（面板文字都是建面板时读表）。</summary>
        public void RefreshLabels()
        {
            if (gateTextMesh != null) gateTextMesh.text = GatePrompt();
            bool wasOpen = panel != null && panel.activeSelf;
            if (panel != null) Destroy(panel);
            if (trackerText != null) Destroy(trackerText.gameObject);
            panel = null;
            trackerText = null;
            panelBody = null;
            primaryButton = null;
            primaryLabel = null;
            panelRows.Clear();
            BuildUI();
            if (wasOpen && panel != null)
            {
                panel.SetActive(true);
                RefreshUI();
            }
        }

        void TogglePanel()
        {
            if (panel == null) return;
            if (panel.activeSelf) ClosePanel();
            else { panel.SetActive(true); RefreshUI(); }
        }

        void ClosePanel()
        {
            if (panel != null) panel.SetActive(false);
        }

        void RefreshUI()
        {
            if (panel == null) return;

            for (int i = panelRows.Count - 1; i >= 0; i--)
                if (panelRows[i] != null) Destroy(panelRows[i]);
            panelRows.Clear();
            if (panelBody != null) Destroy(panelBody);

            if (inDungeon && current != null)
            {
                int bossAlive = 0, mobAlive = 0;
                foreach (var mr in monsters)
                {
                    if (mr.stats == null || mr.stats.profile == null || mr.stats.profile.currentHealth <= 0f) continue;
                    if (mr.isBoss) bossAlive++; else mobAlive++;
                }

                panelBody = MakeText(panel.transform, "Status",
                    current.title + "\n\n" +
                    XiuXian.Core.TextTable.Format("ui.dg_status", "剩余小怪 {0}　Boss {1}{2}", mobAlive, bossAlive,
                        bossAlive == 0 ? XiuXian.Core.TextTable.Get("ui.dg_can_clear", "　<b>已可通关！</b>") : "") +
                    "\n\n" + XiuXian.Core.TextTable.Get("ui.dg_rule", "击败 Boss 即通关，中途撤退无奖励。"),
                    20, TextMain);
                var brt = panelBody.rectTransform;
                brt.anchorMin = new Vector2(0f, 0.35f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.offsetMin = new Vector2(30f, 0f);
                brt.offsetMax = new Vector2(-30f, -20f);
                panelBody.alignment = TextAnchor.UpperCenter;

                var ret = MakeButton(panel.transform, "Retreat", XiuXian.Core.TextTable.Get("ui.dg_retreat", "撤退出本（无奖励）"),
                    new Vector2(260f, 46f), new Vector2(0f, -160f), () => ExitDungeon(false));
                panelRows.Add(ret);
            }
            else
            {
                panelBody = MakeText(panel.transform, "Hint", XiuXian.Core.TextTable.Get("ui.dg_hint", "选择副本进入，击败 Boss 即可通关"), 18, TextMain);
                var hrt = panelBody.rectTransform;
                hrt.anchorMin = new Vector2(0f, 1f);
                hrt.anchorMax = new Vector2(1f, 1f);
                hrt.pivot = new Vector2(0.5f, 1f);
                hrt.anchoredPosition = new Vector2(0f, -60f);
                hrt.sizeDelta = new Vector2(0f, 30f);

                float y = -110f;
                foreach (var d in Dungeons)
                {
                    int recLevel = 0;
                    foreach (var g in d.waves) if (g.level > recLevel) recLevel = g.level;
                    string done = firstCleared.Contains(d.dungeonId) ? XiuXian.Core.TextTable.Get("ui.dg_done", "  <color=#8FE5A0>（已首通）</color>") : "";
                    var row = MakeButton(panelRowParent, "Row_" + d.dungeonId,
                        XiuXian.Core.TextTable.Format("ui.dg_row", "{0}（推荐 {1} 级）{2}", d.title, recLevel, done) + "\n" + d.description,
                        new Vector2(0f, 84f), new Vector2(0f, 0f), () => EnterDungeon(d.dungeonId));
                    var rrt = (RectTransform)row.transform;
                    rrt.anchorMin = new Vector2(0f, 1f);
                    rrt.anchorMax = new Vector2(1f, 1f);
                    rrt.pivot = new Vector2(0.5f, 1f);
                    rrt.anchoredPosition = new Vector2(0f, y);
                    rrt.sizeDelta = new Vector2(0f, 84f);
                    var lbl = row.GetComponentInChildren<Text>();
                    lbl.fontSize = 16;
                    lbl.alignment = TextAnchor.MiddleLeft;
                    lbl.rectTransform.offsetMin = new Vector2(20f, 6f);
                    lbl.rectTransform.offsetMax = new Vector2(-20f, -6f);
                    if (!string.IsNullOrEmpty(done)) lbl.supportRichText = true;
                    panelRows.Add(row);
                    y -= 96f;
                }
            }

            if (trackerText != null)
                trackerText.text = inDungeon && current != null
                    ? XiuXian.Core.TextTable.Get("ui.dg_tracker_title", "<color=#8FD9FF>—— 副本 ——</color>") + "\n"
                        + XiuXian.Core.TextTable.Format("ui.dg_tracker_body", "{0}：击败 Boss（剩余敌人 {1}）", current.title, monsters.Count)
                    : "";
        }
    }
}
