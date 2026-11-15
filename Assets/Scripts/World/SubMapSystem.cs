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
                groundColor = new Color(0.62f, 0.78f, 0.9f),
                monsterColor = new Color(0.45f, 0.7f, 0.95f),
                portalColor = new Color(0.35f, 0.75f, 1f),
                count = 8, level = 12, hp = 260f, atk = 26f, def = 10f, spd = 4.5f, scale = 0.9f,
                exp = 320, stone = 160, cult = 200,
                portalOnMain = new Vector3(-14f, 1f, -4f),
                drops = new[]
                {
                    Dr("回血丹", 0.35f, 1, 2), Dr("灵石", 0.4f, 6, 12),
                    Dr("破境丹", 0.2f, 1, 1), Dr("纳戒", 0.15f, 1, 1),
                },
                bossName = "冰熊王", bossHpMul = 7f, bossAtkMul = 2.5f, bossScale = 2.0f,
                bossColor = new Color(0.7f, 0.9f, 1f),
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
                groundColor = new Color(0.45f, 0.2f, 0.14f),
                monsterColor = new Color(0.95f, 0.42f, 0.15f),
                portalColor = new Color(1f, 0.5f, 0.2f),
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
                bossColor = new Color(1f, 0.55f, 0.2f),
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

            if (Input.GetKeyDown(KeyCode.R))
            {
                var ui = XiuXian.UI.UIManager.Instance;
                if (ui != null && ui.IsPaused) return;

                Portal best = null; float bestDist = 4.5f;
                foreach (var p in portals)
                {
                    if (p.tf == null) continue;
                    float d = Vector3.Distance(playerGO.transform.position, p.tf.position);
                    if (d <= bestDist) { bestDist = d; best = p; }
                }
                if (best != null) Travel(best);
                else ui?.ShowNotification("走近「传送阵」后按 R 出发（村口左右各一座）");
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
            XiuXian.UI.UIManager.Instance?.ShowNotification("村口新设两座传送阵，走近按 R 出发（寒潭冰谷/熔岩地穴）；旁侧长老可接新任务");
        }

        /// <summary>在村口两座传送阵旁立任务 NPC（冰原长老 / 火地使者），挂 ElderNPC 交互。</summary>
        void BuildQuestNpcs()
        {
            SpawnQuestNpc("冰原长老", new Vector3(-11.5f, 1f, -4f),
                new Color(0.6f, 0.85f, 1f),
                new[] { "q_side_ice_wolf", "q_boss_ice" });
            SpawnQuestNpc("火地使者", new Vector3(11.5f, 1f, -4f),
                new Color(1f, 0.6f, 0.35f),
                new[] { "q_side_lava_fire", "q_boss_lava" });
        }

        void SpawnQuestNpc(string name, Vector3 pos, Color robe, string[] questIds)
        {
            if (GameObject.Find(name) != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1f, 1.2f, 1f);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = robe;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            // NPC 不挡路（保留碰撞但不跟怪物 AI 混淆）
            var npc = go.AddComponent<ElderNPC>();
            npc.questIds = questIds;
            npc.interactRange = 6f;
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
            XiuXian.UI.UIManager.Instance?.ShowNotification(p.label == null ? "已回到青石村" : "抵达「" + p.label + "」（回程传送阵按 R）");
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
                wallMat.color = new Color(0.5f, 0.5f, 0.5f, 0f);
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
                    new Color(0.95f, 0.9f, 0.6f));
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

        // ================= 子图怪物 =================
        void SpawnMonsters(MapDef m)
        {
            if (m == null) return;
            var root = new GameObject("SubMonsters_" + KeyOf(m.origin));
            for (int i = 0; i < m.count; i++)
            {
                var mon = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                mon.name = m.monsterName;
                mon.tag = "Monster";
                mon.transform.SetParent(root.transform, false);
                float ang = i * 360f / m.count * Mathf.Deg2Rad;
                float r = 6f + (i % 3) * 4f;
                mon.transform.position = m.origin + new Vector3(Mathf.Cos(ang) * r, m.scale, Mathf.Sin(ang) * r);
                mon.transform.localScale = Vector3.one * m.scale;
                var mat = new Material(Shader.Find("Standard"));
                mat.color = m.monsterColor;
                mon.GetComponent<Renderer>().sharedMaterial = mat;

                var mrb = mon.AddComponent<Rigidbody>();
                mrb.mass = 1f;
                var st = mon.AddComponent<CharacterStats>();
                st.profile = new CharacterProfile
                {
                    characterName = m.monsterName,
                    level = m.level,
                    maxHealth = m.hp, currentHealth = m.hp,
                    maxMana = 0f, currentMana = 0f,
                    attack = m.atk, defense = m.def, speed = m.spd,
                };
                var ai = mon.AddComponent<MonsterAI>();
                ai.patrolRadius = 8f;
                ai.detectRange = 10f;
                ai.attackRange = 2.6f;
                ai.attackDamage = m.atk;
                ai.attackCooldown = 2.2f;
                ai.moveSpeed = m.spd;
                ai.expReward = m.exp;
                ai.spiritStoneReward = m.stone;
                ai.cultivationReward = m.cult;
                ai.drops = m.drops;
                // CSV 掉落表标签：按图等级映射副本场景
                ai.sceneTag = m.id == "m_ice" ? "筑基副本" : "结丹副本";
                ai.dropType = "normal";
            }
        }

        // ================= 图主 Boss =================
        void SpawnBoss(MapDef m)
        {
            if (m == null || string.IsNullOrEmpty(m.bossName)) return;
            var root = GameObject.Find("SubMonsters_" + KeyOf(m.origin));
            if (root == null) root = new GameObject("SubMonsters_" + KeyOf(m.origin));

            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = m.bossName;
            go.tag = "Monster";
            go.transform.SetParent(root.transform, false);
            // 刷在地图中心稍远处，避免和小怪扎堆
            go.transform.position = m.origin + new Vector3(0f, m.bossScale, 3.5f);
            go.transform.localScale = Vector3.one * m.bossScale;
            var mat = new Material(Shader.Find("Standard"));
            mat.color = m.bossColor;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", m.bossColor * 0.3f);
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 3f;
            var st = go.AddComponent<CharacterStats>();
            float hp = m.hp * m.bossHpMul;
            float atk = m.atk * m.bossAtkMul;
            st.profile = new CharacterProfile
            {
                characterName = m.bossName,
                level = m.level + 3,
                maxHealth = hp, currentHealth = hp,
                maxMana = 0f, currentMana = 0f,
                attack = atk, defense = m.def * 1.5f, speed = m.spd * 0.9f,
            };
            var ai = go.AddComponent<MonsterAI>();
            ai.patrolRadius = 4f;
            ai.detectRange = 16f;
            ai.attackRange = 3.2f;
            ai.attackDamage = atk;
            ai.attackCooldown = 2.0f;
            ai.moveSpeed = m.spd * 1.05f;
            ai.expReward = m.exp * 8;
            ai.spiritStoneReward = m.stone * 5;
            ai.cultivationReward = m.cult * 5;
            ai.drops = m.bossDrops;
            ai.sceneTag = m.id == "m_ice" ? "筑基副本" : "结丹副本";
            ai.dropType = "boss";

            // 叠 BossAI：蓄力冲锋 / 半血召唤 / 残血狂暴
            var boss = go.AddComponent<BossAI>();
            boss.minionName = m.monsterName;
            boss.minionHp = m.hp * 0.6f;
            boss.minionAtk = m.atk * 0.8f;
            boss.summonCount = 2;

            Debug.Log($"[子图] {m.title} 图主 {m.bossName} 已降临（HP {hp:F0}）");
            XiuXian.UI.UIManager.Instance?.ShowNotification($"⚠ {m.title} 深处传来图主「{m.bossName}」的气息……");
        }

        void Start()
        {
            BuildAllMaps();          // 幂等兜底：菜单没跑也能用
            RegisterReturnPortals();
            BuildEntryPortals();
        }
    }
}
