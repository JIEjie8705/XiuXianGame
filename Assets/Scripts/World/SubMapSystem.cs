using System.Collections.Generic;
using UnityEngine;
using XiuXian.Character;
using XiuXian.Data;
using XiuXian.Npc;
using XiuXian.Quest;

namespace XiuXian.World
{
    /// <summary>
    /// 多地图系统（运行时生成，无需场景资产）：
    /// 子地图布置在远处独立区域（避免与主世界/副本场地重叠），首次进入时才铺地面、
    /// 立围墙、生成怪物；主世界村口两侧有传送阵，靠近按 R 传送；每张子图回程法阵按 R 回村。
    /// </summary>
    public class SubMapSystem : MonoBehaviour
    {
        public static SubMapSystem Instance { get; private set; }

        class MapDef
        {
            public string id, title, hint, monsterName;
            public Vector3 origin;                 // 子地图中心（远离主世界）
            public float groundScale = 6f;         // Plane 尺寸 = 10*scale
            public Color groundColor, monsterColor, portalColor;
            public int count, level;
            public float hp, atk, def, spd, scale;
            public long exp, stone, cult;
            public Vector3 portalOnMain;           // 主世界传送阵位置
            public MonsterAI.DropEntry[] drops;

            // ===== 图主 Boss（可选）=====
            public string bossName;                 // 为空则此图没有图主
            public float bossHpMul = 6f;            // 血量倍率
            public float bossAtkMul = 2.5f;         // 攻击倍率
            public float bossScale = 1.8f;          // 体型
            public MonsterAI.DropEntry[] bossDrops;
            public Color bossColor = Color.red;
        }

        static readonly Vector3 VillageReturn = new Vector3(0f, 1f, 3f);

        static readonly MapDef[] Maps =
        {
            new MapDef
            {
                id = "m_ice", title = "寒潭冰谷", hint = "12 级以下慎入",
                monsterName = "冰魄狼",
                origin = new Vector3(2000f, 0f, 0f), groundScale = 5f,
                groundColor = XiuXian.Core.UITheme.C("ui.c101"),
                monsterColor = XiuXian.Core.UITheme.C("ui.c102"),
                portalColor = XiuXian.Core.UITheme.C("ui.c103"),
                count = 8, level = 12, hp = 260f, atk = 26f, def = 10f, spd = 4.5f, scale = 0.9f,
                exp = 320, stone = 160, cult = 200,
                portalOnMain = new Vector3(-14f, 1f, -4f),
                drops = new[]
                {
                    Dr("回血丹", 0.35f, 1, 2), Dr("灵石", 0.4f, 6, 12),
                    Dr("破境丹", 0.2f, 1, 1), Dr("纳戒", 0.15f, 1, 1),
                },
                bossName = "冰熊王", bossHpMul = 7f, bossAtkMul = 2.5f, bossScale = 2.0f,
                bossColor = XiuXian.Core.UITheme.C("ui.c031"),
                bossDrops = new[]
                {
                    Dr("青锋剑", 1.0f, 1, 1), Dr("聚灵丹", 0.8f, 1, 2),
                    Dr("灵石", 1.0f, 40, 60), Dr("破境丹", 0.5f, 1, 1),
                },
            },
            new MapDef
            {
                id = "m_lava", title = "熔岩地穴", hint = "16 级以下慎入",
                monsterName = "炎魔",
                origin = new Vector3(2000f, 0f, 400f), groundScale = 5f,
                groundColor = XiuXian.Core.UITheme.C("ui.c104"),
                monsterColor = XiuXian.Core.UITheme.C("ui.c105"),
                portalColor = XiuXian.Core.UITheme.C("ui.c106"),
                count = 8, level = 16, hp = 520f, atk = 36f, def = 16f, spd = 3.0f, scale = 1.2f,
                exp = 520, stone = 260, cult = 350,
                portalOnMain = new Vector3(14f, 1f, -4f),
                drops = new[]
                {
                    Dr("悟道丹", 0.25f, 1, 1), Dr("升仙丹", 0.1f, 1, 1),
                    Dr("青铜盔", 0.2f, 1, 1), Dr("灵玉坠", 0.2f, 1, 1),
                    Dr("灵石", 0.5f, 10, 20),
                },
                bossName = "熔岩魔君", bossHpMul = 8f, bossAtkMul = 2.8f, bossScale = 2.2f,
                bossColor = XiuXian.Core.UITheme.C("ui.c025"),
                bossDrops = new[]
                {
                    Dr("灵玉坠", 1.0f, 1, 1), Dr("悟道丹", 0.8f, 1, 2),
                    Dr("灵石", 1.0f, 60, 90), Dr("升仙丹", 0.35f, 1, 1),
                },
            },
        };

        static MonsterAI.DropEntry Dr(string name, float chance, int min, int max)
        {
            var d = new MonsterAI.DropEntry();
            d.itemName = name; d.chance = chance; d.minCount = min; d.maxCount = max;
            return d;
        }

        class Portal { public Transform tf; public Vector3 destination; public string label; public string mapKey; }
        readonly List<Portal> portals = new List<Portal>();
        readonly HashSet<string> populated = new HashSet<string>();

        GameObject playerGO;
        CharacterStats playerStats;
        PlayerController playerController;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            EnsurePlayer();
            if (playerGO == null) return;
            if (playerStats != null && playerStats.profile != null && playerStats.profile.currentHealth <= 0f) return;

            if (XiuXian.Core.KeyBindings.Down("Transfer"))
            {
                var ui = XiuXian.UI.UIManager.Instance;
                if (ui != null && ui.IsPaused) return;

                Portal best = null; float bestDist = XiuXian.Core.InteractTable.Dist("submap_portal", 4.5f);
                foreach (var p in portals)
                {
                    if (p.tf == null) continue;
                    float d = Vector3.Distance(playerGO.transform.position, p.tf.position);
                    if (d <= bestDist) { bestDist = d; best = p; }
                }
                if (best != null) Travel(best);
                else ui?.ShowNotification(XiuXian.Core.TextTable.Format("SUB_NeedPortal", "走近「传送阵」后按 {0} 出发（村口左右各一座）", XiuXian.Core.KeyBindings.Label("Transfer", "R")));
            }
        }

        void EnsurePlayer()
        {
            if (playerGO != null && playerStats != null) return;
            var po = GameObject.FindGameObjectWithTag("Player");
            if (po == null) return;
            playerGO = po;
            playerStats = po.GetComponent<CharacterStats>();
            playerController = po.GetComponent<PlayerController>();
        }

        // ================= 主世界传送阵 =================
        void BuildEntryPortals()
        {
            foreach (var m in Maps)
            {
                var p = MakePortal(m.title + " 传送阵\n[R] 前往 · " + m.hint, m.portalOnMain, m.portalColor);
                portals.Add(new Portal { tf = p.transform, destination = m.origin + EntryOffset(m), label = m.title, mapKey = KeyOf(m.origin) });
            }
            BuildQuestNpcs();
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("SUB_PortalsBuilt", "村口新设两座传送阵，走近按 {0} 出发（寒潭冰谷/熔岩地穴）；旁侧长老可接新任务", XiuXian.Core.KeyBindings.Label("Transfer", "R")));
        }

        /// <summary>在村口两座传送阵旁立任务 NPC（全部由角色表驱动）</summary>
        void BuildQuestNpcs()
        {
            var rows = XiuXian.Core.CharacterTable.InRegion(XiuXian.Core.GameManager.HomeRegion, "长老NPC");
            if (rows.Count == 0)
            {
                Debug.LogWarning("[子图] 角色表里没有「新手村」的长老NPC配置，跳过任务NPC");
                return;
            }
            foreach (var r in rows) SpawnQuestNpc(r);
        }

        void SpawnQuestNpc(XiuXian.Core.CharacterRow r)
        {
            if (GameObject.Find(r.name) != null) return;
            var go = XiuXian.Core.MonsterFactory.Create(
                r.name, XiuXian.Core.UITheme.C("pal.fx_ice"), new Vector3(r.x, r.y, r.z), 1.9f * r.bodyScale);
            go.name = r.name;

            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            var npc = go.AddComponent<XiuXian.Npc.ElderNPC>();
            npc.questIds = string.IsNullOrEmpty(r.param) ? new string[0] : r.param.Split('|');
            npc.interactRange = XiuXian.Core.InteractTable.Dist("interact_elder", 6f);
            Debug.Log($"[子图] 任务NPC {r.name} 已就位 at ({r.x},{r.z})，任务链 {r.param}");
        }

        static Vector3 EntryOffset(MapDef m) => new Vector3(0f, 1f, -m.groundScale * 3.5f + 2f); // 子图入口（近侧）

        GameObject MakePortal(string text, Vector3 pos, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Portal";
            go.transform.position = pos;
            go.transform.localScale = new Vector3(2.2f, 0.35f, 2.2f);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);   // 传送阵不挡路
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 0.6f);
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var tGO = new GameObject("PortalLabel");
            tGO.transform.SetParent(go.transform, false);
            tGO.transform.localPosition = new Vector3(0f, 6f, 0f);
            tGO.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var tm = tGO.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 42; tm.characterSize = 0.09f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            return go;
            XiuXian.World.StandeeArt.Flat(go, "chuansongzhen", 4.6f);   // 贴地法阵美术（原圆柱隐藏）
        }

        // ================= 传送 =================
        void Travel(Portal p)
        {
            PopulateMap(p.mapKey);
            Vector3 dest = p.destination;
            if (p.mapKey != null)
            {
                var m = MapByKey(p.mapKey);
                if (m != null) dest = m.origin + EntryOffset(m);   // 统一落到入口点
            }
            playerController?.StopMoving();
            playerGO.transform.position = dest;
            var rb = playerGO.GetComponent<Rigidbody>();
            if (rb != null) rb.velocity = Vector3.zero;
            var cam = UnityEngine.Camera.main != null
                ? UnityEngine.Camera.main.GetComponent<XiuXian.Camera.CameraController>() : null;
            if (cam != null) cam.transform.position = dest - cam.transform.forward * cam.distance;
            XiuXian.UI.UIManager.Instance?.ShowNotification(p.label == null
                ? XiuXian.Core.TextTable.Get("SUB_BackHome", "已回到青石村")
                : XiuXian.Core.TextTable.Format("SUB_Arrived", "抵达「{0}」（回程传送阵按 {1}）", p.label, XiuXian.Core.KeyBindings.Label("Transfer", "R")));
            XiuXian.Core.AudioSystem.Play("portal");
            // 换图自动存档
            XiuXian.Core.GameManager.Instance?.AutoSave();
        }

        // 首次进入某子图时生成怪物。地面/围墙由 BuildAllMaps 铺好，怪物按需生成并随图常驻。
        void PopulateMap(string mapKey)
        {
            if (mapKey == null || populated.Contains(mapKey)) return;
            populated.Add(mapKey);
            var m = MapByKey(mapKey);
            SpawnMonsters(m);
            SpawnBoss(m);
        }

        MapDef MapByKey(string key)
        {
            foreach (var m in Maps) if (KeyOf(m.origin) == key) return m;
            return null;
        }

        // ================= 场景生成（由编辑器菜单调用） =================
        /// <summary>生成全部子地图地面/围墙/回程阵，幂等：已存在则跳过。</summary>
        public static void BuildAllMaps()
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) groundLayer = 8;

            foreach (var m in Maps)
            {
                string key = KeyOf(m.origin);
                if (GameObject.Find("SubGround_" + key) != null) continue;

                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "SubGround_" + key;
                ground.transform.position = m.origin;
                ground.transform.localScale = new Vector3(m.groundScale, 1f, m.groundScale);
                ground.layer = groundLayer;
                var gmat = new Material(Shader.Find("Standard"));
                gmat.color = m.groundColor;
                ground.GetComponent<Renderer>().sharedMaterial = gmat;

                float half = m.groundScale * 5f;   // Plane 基础 100x100 → 半幅 = scale*5
                var wallRoot = new GameObject("SubBounds_" + key);
                var wallMat = new Material(Shader.Find("Standard"));
                wallMat.color = XiuXian.Core.UITheme.C("ui.c043");
                var ws = new (Vector3 pos, Vector3 scale)[]
                {
                    (m.origin + new Vector3(0f, 5f,  half), new Vector3(half * 2f + 4f, 10f, 4f)),
                    (m.origin + new Vector3(0f, 5f, -half), new Vector3(half * 2f + 4f, 10f, 4f)),
                    (m.origin + new Vector3( half, 5f, 0f), new Vector3(4f, 10f, half * 2f + 4f)),
                    (m.origin + new Vector3(-half, 5f, 0f), new Vector3(4f, 10f, half * 2f + 4f)),
                };
                foreach (var w in ws)
                {
                    var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = "SubWall";
                    wall.transform.SetParent(wallRoot.transform, false);
                    wall.transform.position = w.pos;
                    wall.transform.localScale = w.scale;
                    wall.layer = 0;
                    var rend = wall.GetComponent<Renderer>();
                    rend.sharedMaterial = wallMat;
                    rend.enabled = false;
                }

                // 回程传送阵：放在入口旁（保持 6.5 米以上，避免刚落点就能误触回程）
                var entry = m.origin + EntryOffset(m);
                var back = MakePortalStatic("返回青石村\n[R] 回村", entry + new Vector3(6.5f, 0f, 0f),
                    XiuXian.Core.UITheme.C("ui.c192"));
                // 回程目的地在运行时登记（见 RegisterReturnPortals）
                back.name = "PortalReturn_" + key;
            }
        }

        static GameObject MakePortalStatic(string text, Vector3 pos, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(2.2f, 0.35f, 2.2f);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 0.6f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var tGO = new GameObject("PortalLabel");
            tGO.transform.SetParent(go.transform, false);
            tGO.transform.localPosition = new Vector3(0f, 6f, 0f);
            tGO.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var tm = tGO.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 42; tm.characterSize = 0.09f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            return go;
            XiuXian.World.StandeeArt.Flat(go, "chuansongzhen", 4.6f);   // 贴地法阵美术（原圆柱隐藏）
        }

        static string KeyOf(Vector3 pos) => pos.x.ToString("F0") + "_" + pos.z.ToString("F0");

        void RegisterReturnPortals()
        {
            foreach (var m in Maps)
            {
                string key = KeyOf(m.origin);
                var ret = GameObject.Find("PortalReturn_" + key);
                if (ret != null && !portals.Exists(p => p.tf == ret.transform))
                    portals.Add(new Portal { tf = ret.transform, destination = VillageReturn, label = null, mapKey = null });
            }
        }

        // ================= 子图怪物（角色表驱动） =================
        void SpawnMonsters(MapDef m)
        {
            if (m == null) return;
            var rows = XiuXian.Core.CharacterTable.InRegion(m.title, "子图怪");
            if (rows.Count == 0)
            {
                Debug.LogWarning($"[子图] 角色表里没有「{m.title}」的小怪配置");
                return;
            }

            var root = new GameObject("SubMonsters_" + KeyOf(m.origin));
            foreach (var r in rows)
            {
                for (int i = 0; i < r.count; i++)
                {
                    float ang = i * 360f / Mathf.Max(1, r.count) * Mathf.Deg2Rad;
                    float rr = 6f + (i % 3) * 4f;
                    Vector3 pos = new Vector3(r.x, r.y, r.z) + new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr);

                    var mon = XiuXian.Core.MonsterFactory.Create(r.name, m.monsterColor, pos, 1.9f * r.bodyScale);
                    mon.name = r.name;
                    mon.transform.SetParent(root.transform, true);

                    var mrb = mon.GetComponent<Rigidbody>();
                    if (mrb == null) mrb = mon.AddComponent<Rigidbody>();
                    mrb.mass = 1f;

                    var st = mon.GetComponent<CharacterStats>();
                    if (st == null) st = mon.AddComponent<CharacterStats>();
                    st.profile = new CharacterProfile
                    {
                        characterName = r.name,
                        level = r.level,
                        maxHealth = r.hp, currentHealth = r.hp,
                        maxMana = 0f, currentMana = 0f,
                        attack = r.atk, defense = r.def, speed = r.moveSpeed,
                    };
                    st.element = r.element;
                    var ai = mon.AddComponent<MonsterAI>();
                    ai.patrolRadius = 8f;
                    ai.detectRange = 10f;
                    ai.attackRange = 2.6f;
                    ai.attackDamage = r.atk;
                    ai.attackCooldown = 2.2f;
                    ai.moveSpeed = r.moveSpeed;
                    ai.expReward = r.exp;
                    ai.spiritStoneReward = r.exp / 2;
                    ai.cultivationReward = r.exp / 2;
                    if (r.respawn > 0f) ai.respawnDelay = r.respawn;
                    ai.sceneTag = m.id == "m_ice" ? "筑基副本" : "结丹副本";
                    ai.dropType = "normal";
                }
            }
            Debug.Log($"[子图] {m.title} 生成了 {rows.Count} 种小怪（角色表驱动）");
        }

        // ================= 图主 Boss（角色表驱动） =================
        void SpawnBoss(MapDef m)
        {
            if (m == null) return;
            var rows = XiuXian.Core.CharacterTable.InRegion(m.title, "子图Boss");
            if (rows.Count == 0)
            {
                Debug.LogWarning($"[子图] 角色表里没有「{m.title}」的图主配置");
                return;
            }

            var root = GameObject.Find("SubMonsters_" + KeyOf(m.origin));
            if (root == null) root = new GameObject("SubMonsters_" + KeyOf(m.origin));

            foreach (var r in rows)
            {
                var go = XiuXian.Core.MonsterFactory.Create(
                    r.name, m.bossColor, new Vector3(r.x, r.y, r.z), 1.9f * r.bodyScale);
                go.name = r.name;
                go.transform.SetParent(root.transform, true);

                var rb = go.GetComponent<Rigidbody>();
                if (rb == null) rb = go.AddComponent<Rigidbody>();
                rb.mass = 3f;

                var st = go.GetComponent<CharacterStats>();
                if (st == null) st = go.AddComponent<CharacterStats>();
                st.profile = new CharacterProfile
                {
                    characterName = r.name,
                    level = r.level,
                    maxHealth = r.hp, currentHealth = r.hp,
                    maxMana = 0f, currentMana = 0f,
                    attack = r.atk, defense = r.def, speed = r.moveSpeed,
                };
                st.element = r.element;
                var ai = go.AddComponent<MonsterAI>();
                ai.patrolRadius = 4f;
                ai.detectRange = 16f;
                ai.attackRange = 3.2f;
                ai.attackDamage = r.atk;
                ai.attackCooldown = 2.0f;
                ai.moveSpeed = r.moveSpeed;
                ai.expReward = r.exp;
                ai.spiritStoneReward = r.exp / 2;
                ai.cultivationReward = r.exp / 2;
                if (r.respawn > 0f) ai.respawnDelay = r.respawn;
                ai.sceneTag = m.id == "m_ice" ? "筑基副本" : "结丹副本";
                ai.dropType = "boss";

                // 叠 BossAI：蓄力冲锋 / 半血召唤 / 残血狂暴；召唤物取本图小怪配置
                var boss = go.AddComponent<BossAI>();
                var minions = XiuXian.Core.CharacterTable.InRegion(m.title, "子图怪");
                if (minions.Count > 0)
                {
                    boss.minionName = minions[0].name;
                    boss.minionHp = minions[0].hp * 0.6f;
                    boss.minionAtk = minions[0].atk * 0.8f;
                }
                boss.summonCount = 2;

                Debug.Log($"[子图] {m.title} 图主 {r.name} 已降临（HP {r.hp:F0}）");
                XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("SUB_BossAura", "⚠ {0} 深处传来图主「{1}」的气息……", m.title, r.name));
            }
        }

        void Start()
        {
            BuildAllMaps();          // 幂等兜底：菜单没跑也能用
            RegisterReturnPortals();
            BuildEntryPortals();
        }
    }
}
