using System.Collections.Generic;
using UnityEngine;
using XiuXian.Data;
using XiuXian.Inventory;
using XiuXian.UI;

namespace XiuXian.Core
{
    /// <summary>
    /// 游戏主控制器 —— 场景中的空 GameObject 上挂载
    /// 负责：初始化、存档/读档、全局状态管理
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>主世界在角色表里的区域名（角色表_Character.csv 的「区域」列）</summary>
        public const string HomeRegion = "新手村";

        /// <summary>野外怪变成精英的概率（数值在 掉落权重表_DropWeight.csv 的 elite_chance，词缀种类与数值在 词缀表_Elite.csv）</summary>
        [Range(0f, 1f)]
        public float EliteChance = 0.15f;

        [Header("玩家")]
        public GameObject playerPrefab;
        private GameObject player;

        [Header("存档")]
        public string saveFileName = "xiuxian_save.json";
        // slot 0 = 自动存档（升级/换图触发），slot 1/2 = 手动槽位

        public const int AutoSlot = 0;

        string SlotPath(int slot)
        {
            string name = slot == 0 ? saveFileName : $"xiuxian_save_{slot}.json";
            return System.IO.Path.Combine(Application.persistentDataPath, name);
        }

        public bool SlotExists(int slot) => System.IO.File.Exists(SlotPath(slot));

        /// <summary>读取某个存档位的简要信息（不加载进游戏）。</summary>
        public string SlotSummary(int slot)
        {
            string p = SlotPath(slot);
            if (!System.IO.File.Exists(p)) return "空";
            try
            {
                var json = System.IO.File.ReadAllText(p);
                var sd = JsonUtility.FromJson<GameSaveData>(json);
                if (sd?.profile != null)
                    return $"{sd.profile.characterName} Lv.{sd.profile.level} {sd.profile.GetRealmName()}";
            }
            catch { }
            return "损坏";
        }

        [Header("物品数据库（用于读档恢复背包）")]
        public List<ItemData> itemDatabase = new List<ItemData>();

        [Header("抽奖与仙缘等级状态")]
        public GachaState gacha = new GachaState();
        public VipState vip = new VipState();

        [Header("邮箱（后台 GM 发放的东西先进这里，客户端领取）")]
        public List<MailItem> mails = new List<MailItem>();

        [System.Serializable]
        private class GameSaveData
        {
            public int version = 3;
            public CharacterProfile profile;
            public List<InventorySaveEntry> inventory;
            public int[] enhanceLevels;
            public string[] equipPolishes;   // 每槽位洗练词条（"P01:8.4;P03:42"）
            public string[] meridianIds;     // 已打通的穴位 ID 列表
            public GachaState gacha;         // 抽奖保底计数/抽数/碎片/收集
            public VipState vip;             // 仙缘等级经验
            public List<MailItem> mails;     // 邮箱（GM 发放的附件）
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            // 先从 StreamingAssets 的 CSV 表加载装备/物品（改 CSV 重启即生效）
            CsvDataLoader.LoadAll(itemDatabase);
            DropTableRegistry.Reload();

            // 按键表自检：同键抢输入（面板/系统）会打日志警告
            XiuXian.Core.KeyBindings.Report();
            // 文案表预热（缺表时退回调用处的 fallback，不会出空提示）
            XiuXian.Core.TextTable.Report();
            // 主题色表预热（UI 颜色统一走 UI主题表_UITheme.csv）
            XiuXian.Core.UITheme.Report();
            // 交互距离表预热（NPC/传送阵/秘境入口/掉落拾取半径）
            XiuXian.Core.InteractTable.Report();
            // 新手村安全区（野外怪不刷脸开打；半径与免仇恨秒数在 安全区_SafeZone.csv）
            XiuXian.Core.SafeZone.Report();
            // 战斗/成长数值表预热（伤害公式、五行倍率、怪物 AI、经验曲线、渡劫、死亡惩罚）
            XiuXian.Core.CombatTable.Report();
            XiuXian.Core.GrowthTable.Report();
            // 经济/掉落权重表预热（强化花费与成功率、分解返还、精英化与装备浮动）
            XiuXian.Core.EconomyTable.Report();
            XiuXian.Core.DropWeightTable.Report();
            // 抽奖与仙缘等级（价格/保底/奖池/等级表）
            XiuXian.Gacha.GachaSystem.Report();
            XiuXian.Vip.VipSystem.Report();
            XiuXian.Gacha.ExchangeSystem.Report();
            Debug.Log($"[仙缘] 限定活动：{XiuXian.Core.ActivityTable.OpenFor("xianqi")?.name ?? "当前未开启"}");
            // 精英化概率以表为唯一来源（Inspector 手改失效）
            EliteChance = XiuXian.Core.DropWeightTable.Value("elite_chance", EliteChance);
            // GM 指令桥：轮询 Library/gm_commands.json（由 xianxia-admin 后台写入）
            if (GetComponent<XiuXian.Core.GmCommandBridge>() == null)
                gameObject.AddComponent<XiuXian.Core.GmCommandBridge>();

            // 进游戏场景切野外氛围乐（主菜单的那首自动停）
            AudioSystem.PlayBgm("bgm_field");

            // 商店商品接 CSV
            var shop = FindObjectOfType<XiuXian.Shop.ShopSystem>();
            if (shop != null) CsvDataLoader.LoadShop(shop.stock, itemDatabase);

            // 自动挂背包面板（按B开关）
            if (FindObjectOfType<XiuXian.UI.InventoryPanel>() == null)
                gameObject.AddComponent<XiuXian.UI.InventoryPanel>();

            // 灵兽袋面板（按X开关）
            if (FindObjectOfType<XiuXian.Pet.PetPanel>() == null)
                gameObject.AddComponent<XiuXian.Pet.PetPanel>();

            // 挂小地图
            if (FindObjectOfType<XiuXian.UI.Minimap>() == null)
                gameObject.AddComponent<XiuXian.UI.Minimap>();

            // 创建当前目标血条UI（屏幕上方中间）
            Debug.Log("[目标血条] 准备创建...");
            if (FindObjectOfType<XiuXian.UI.TargetHpBarUI>() == null)
            {
                var bar = XiuXian.UI.TargetHpBarUI.CreateDefault();
                Debug.Log($"[目标血条] CreateDefault返回: {(bar == null ? "null" : "成功")}");
            }
            else
            {
                Debug.Log("[目标血条] 已经存在了");
            }

            // 挂新地图生成器
            if (FindObjectOfType<NewMapGenerator>() == null)
                gameObject.AddComponent<NewMapGenerator>();

            // 尝试读档；主菜单点“开始新游戏”时带过来一个 FreshStart 标记，跳过读档
            bool freshStart = PlayerPrefs.GetInt("XiuXian_FreshStart", 0) == 1;
            if (freshStart)
            {
                PlayerPrefs.DeleteKey("XiuXian_FreshStart");
                PlayerPrefs.Save();
                Debug.Log("[启动] FreshStart 标记生效，直接开新档");
                CreateNewGame();
            }
            else if (!LoadGame())
            {
                // 新游戏
                CreateNewGame();
            }

            // 后台给这个存档槽投递的离线邮件（后台批量发东西走这里，取走后池里删除）
            XiuXian.Core.MailSystem.PullOffline(SaveSlots.Current);

            // 绑定UI
            if (player != null && UIManager.Instance != null)
            {
                UIManager.Instance.BindPlayer(player);
                // 进游戏自动回满血量和蓝量，读档也不残血
                var stats = player.GetComponent<XiuXian.Character.CharacterStats>();
                if (stats != null)
                {
                    stats.profile.currentHealth = stats.FinalMaxHealth;
                    stats.profile.currentMana = stats.FinalMaxMana;
                }
                // 自动创建目标血条UI，不需要手动在场景里拖
                if (XiuXian.UI.TargetHpBarUI.Instance == null)
                {
                    XiuXian.UI.TargetHpBarUI.CreateDefault();
                }
                // 统一处理玩家外观：按职业加载模型，并把胶囊体/贴图全部隐藏（幂等，任何存档槽都一样）
                XiuXian.Character.PlayerModelLoader.Apply(player);

                // 灵根：新档（rootId 为空）按 灵根表_Root.csv 权重抽一个；读档则沿用存档里的灵根
                var rootStats = player.GetComponent<XiuXian.Character.CharacterStats>();
                if (rootStats != null && rootStats.profile != null && string.IsNullOrEmpty(rootStats.profile.rootId))
                {
                    var root = XiuXian.Core.RootTable.RollRandom();
                    if (root != null)
                    {
                        rootStats.profile.rootId = root.id;
                        Debug.Log($"[灵根] 开局觉醒 {root.name}：{root.desc}");
                        UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("GM_Root", "灵根觉醒：{0}　{1}", root.name, root.desc));
                    }
                }

                // 修炼演出（打坐入定压暗 + 灵气环绕 + 渡劫天雷），幂等挂载
                if (player.GetComponent<XiuXian.Cultivation.CultivationFx>() == null)
                    player.AddComponent<XiuXian.Cultivation.CultivationFx>();

                // 经脉/穴位系统（按 I 开关面板），幂等挂载
                if (player.GetComponent<XiuXian.Cultivation.MeridianSystem>() == null)
                    player.AddComponent<XiuXian.Cultivation.MeridianSystem>();
            }

            // 生成采集点
            SpawnGatheringNodes();

            // 生成副本入口
            SpawnDungeonEntrances();

            // 生成区域传送点（从地图CSV读配置）
            SpawnMapTeleports();

            // 先清掉场景里旧版手摆的胶囊怪，避免和下面 CSV 生成的模型怪同屏重叠
            ClearLegacySceneMonsters();

            // 从CSV生成怪物
            SpawnMonstersFromCSV();

            // 从CSV生成NPC
            SpawnNPCsFromCSV();

            // 把没有模型、用胶囊占位的角色统一贴地（Unity 胶囊原点在中心，直接放地面高度会陷半截）
            SnapCapsulePlaceholdersToGround();

            // 妖潮夜袭（波次/数值/节奏全部走 CSV，按 Y 可手动召来）
            if (FindObjectOfType<XiuXian.Combat.TideSystem>() == null)
                gameObject.AddComponent<XiuXian.Combat.TideSystem>();

            // 天候/昼夜（天候表_Weather.csv：光照/雾/修炼倍率/妖潮规模）
            if (FindObjectOfType<XiuXian.World.WeatherSystem>() == null)
                gameObject.AddComponent<XiuXian.World.WeatherSystem>();

            // 秘境爬塔（秘境层数表_Abyss.csv，按 L 开始/撤退）
            if (FindObjectOfType<XiuXian.Combat.TowerSystem>() == null)
                gameObject.AddComponent<XiuXian.Combat.TowerSystem>();

            // 生成合成站（丹炉/器台）
            SpawnCraftStation(new Vector3(3f, 0.5f, -3f), "丹炉", "炼丹");
            SpawnCraftStation(new Vector3(-3f, 0.5f, -3f), "器台", "炼器");

            // 给地面贴草地纹理
            ApplyGroundTexture();

            // 【关键】怪物生成完之后再锁初始目标，否则场景里一只怪都没有
            LockInitialTarget();

            // 场景占位（场景占位_Anchor.csv）：没做好的模型先留个线框位置
            SceneAnchors.BuildAll();

            // 离线收益结算（离线收益表_Offline.csv：按离线时长给修为/灵石，有封顶）
            if (player != null)
                OfflineGain.ApplyOnLogin(player.GetComponent<XiuXian.Character.CharacterStats>());

            // 每日首次登录的缘签（数量与周期上限在 抽奖产出_GachaIncome.csv）
            XiuXian.Gacha.GachaIncome.Award("daily_login", "", false);

            // 新手引导（该存档槽第一次进游戏才出现，步骤读 CSV）
            TutorialSystem.AutoStart();

            // 一次性输入/UI 自检日志，用来定位“B/K 键失效”
            var invs = FindObjectsOfType<XiuXian.UI.InventoryPanel>();
            Debug.Log($"[输入诊断] InventoryPanel组件数={invs.Length} " +
                      $"明细={string.Join("|", System.Array.ConvertAll(invs, i => i.gameObject.name + ":enabled=" + i.enabled + ":active=" + i.gameObject.activeInHierarchy))} " +
                      $"UIManager={(UIManager.Instance == null ? "null" : UIManager.Instance.name + ":enabled=" + UIManager.Instance.enabled + ":active=" + UIManager.Instance.gameObject.activeInHierarchy)} " +
                      $"Cameras={FindObjectsOfType<UnityEngine.Camera>().Length}");
        }

        /// <summary>清掉场景里旧版手摆的胶囊怪（已被 角色表 + MonsterFactory 统一生成取代）</summary>
        void ClearLegacySceneMonsters()
        {
            int removed = 0;
            string[] legacyNodes = { "Monster_1", "Monster_2", "Monster_3", "Wild_WolfDen", "Wild_OreMine" };
            foreach (var n in legacyNodes)
            {
                var go = GameObject.Find(n);
                if (go == null) continue;
                Destroy(go);
                removed++;
            }

            // 场景里按名字手摆的旧胶囊怪：角色表里是"怪"，但身上没有 Model 子物体（新版都挂在 Model 下）
            foreach (var go in GameObject.FindGameObjectsWithTag("Monster"))
            {
                if (go == null) continue;
                if (go.transform.Find("Model") != null) continue;
                var row = XiuXian.Core.CharacterTable.Get(go.name);
                if (row == null || string.IsNullOrEmpty(row.category) || !row.category.Contains("怪")) continue;
                Debug.Log($"[清理] 移除场景旧胶囊怪 {go.name} @ {go.transform.position}");
                Destroy(go);
                removed++;
            }

            if (removed > 0) Debug.Log($"[清理] 共清理场景旧怪/旧节点 {removed} 个（模型怪由 CSV 统一生成）");
        }

        /// <summary>
        /// 胶囊占位贴地：Unity 的 Capsule 原点在几何中心（高 2），如果直接把根节点放到地面高度，
        /// 下半身就会陷进地面一半。这里按渲染包围盒的最低点把整只角色抬到地面。
        /// 有 fbx 模型的角色跳过——模型脚底已由 MonsterFactory.FitModel 对齐过。
        /// </summary>
        void SnapCapsulePlaceholdersToGround()
        {
            int fixedCount = 0;
            foreach (var go in GameObject.FindGameObjectsWithTag("Monster"))
            {
                if (go == null) continue;
                if (go.transform.Find("Model") != null) continue;   // 有模型 → 交给模型自己对齐
                var r = go.GetComponent<Renderer>();
                if (r == null || !r.enabled) continue;

                float minY = r.bounds.min.y;                        // 世界坐标下最低点
                float delta = 0f - minY;                            // 地面 y = 0
                if (Mathf.Abs(delta) < 0.03f) continue;
                go.transform.position += Vector3.up * delta;
                fixedCount++;
            }
            if (fixedCount > 0) Debug.Log($"[贴地] 胶囊占位角色上移贴地 {fixedCount} 个");
        }

        /// <summary>开局锁定离玩家最近的真怪物（带 MonsterAI），并显示目标血条</summary>
        void LockInitialTarget()
        {
            if (XiuXian.UI.TargetHpBarUI.Instance == null) return;
            if (player == null) return;

            var allStats = FindObjectsOfType<XiuXian.Character.CharacterStats>();
            XiuXian.Character.CharacterStats nearest = null;
            float minDist = float.MaxValue;
            foreach (var e in allStats)
            {
                // 只认真怪物，排除玩家和NPC
                if (e == null || e.profile == null) continue;
                if (e.gameObject == player) continue;
                if (e.GetComponent<XiuXian.Character.MonsterAI>() == null) continue;
                if (e.IsDead()) continue;

                float dist = Vector3.Distance(player.transform.position, e.transform.position);
                if (dist < minDist) { minDist = dist; nearest = e; }
            }

            if (nearest != null)
            {
                XiuXian.UI.TargetHpBarUI.Instance.SetTarget(nearest);
                Debug.Log($"[目标血条] 开局锁定怪物: {nearest.profile.characterName} HP={nearest.profile.currentHealth}/{nearest.FinalMaxHealth} 距离={minDist:F1}");
            }
            else
            {
                Debug.LogWarning("[目标血条] 场景里没有找到任何怪物，血条暂时隐藏");
            }
        }

        void ApplyGroundTexture()
        {
            var ground = GameObject.Find("Ground");
            if (ground == null) return;
            var tex = Resources.Load<Texture2D>("Art/Terrain/grass");
            if (tex == null)
            {
                // 没有美术贴图就用程序化地形材质兜底，保证主城不是一块纯色
                MapTerrain.DressMainGround(MapVisualConfig.LoadMapRow("MAP001"));
                Debug.Log("[地形] 没有 grass 贴图，改用程序化地表");
                return;
            }
            // 贴图平铺：一张照片铺满整块地面近看会糊成一片色，缩到十几米一贴才有草地细节
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 8;
            var rend = ground.GetComponent<Renderer>();
            if (rend != null)
            {
                var mat = rend.sharedMaterial;
                if (mat == null) { mat = new Material(Shader.Find("Standard")); rend.sharedMaterial = mat; }
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(14f, 14f);
                mat.color = Color.white;
                mat.SetFloat("_Glossiness", 0.1f);
                Debug.Log("[地形] 草地纹理已应用（14×14 平铺）");
            }
        }

        void SpawnCraftStation(Vector3 pos, string name, string craftType)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1f, 1.5f, 1f);
            go.name = name;
            var station = go.AddComponent<XiuXian.Craft.CraftStationInteractable>();
            station.stationName = name;
            station.craftType = craftType;
        }

        void SpawnGatheringNodes()
        {
            // 从CSV读采集点配置
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "采集点表_Gathering.csv");
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning("[采集] 找不到 采集点表_Gathering.csv");
                return;
            }
            var lines = System.IO.File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++) // 跳过表头
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = lines[i].Split(',');
                if (cols.Length < 8) continue;
                var type = cols[0].Trim() == "矿" ? XiuXian.World.GatheringNode.NodeType.Ore
                          : cols[0].Trim() == "药" ? XiuXian.World.GatheringNode.NodeType.Herb
                          : XiuXian.World.GatheringNode.NodeType.Wood;
                string itemName = cols[1].Trim();
                int min = int.Parse(cols[2].Trim());
                int max = int.Parse(cols[3].Trim());
                float cd = float.Parse(cols[4].Trim());
                float x = float.Parse(cols[5].Trim());
                float y = float.Parse(cols[6].Trim());
                float z = float.Parse(cols[7].Trim());
                SpawnNode(new Vector3(x, y, z), type, itemName, min, max, cd);
            }
            Debug.Log($"[采集] 加载了 {lines.Length - 1} 个采集点");
        }

        void SpawnDungeonEntrances()
        {
            // 从CSV读副本配置
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "副本表_Dungeon.csv");
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning("[副本] 找不到 副本表_Dungeon.csv");
                return;
            }
            var lines = System.IO.File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = lines[i].Split(',');
                if (cols.Length < 12) continue;
                string id = cols[0].Trim();
                string name = cols[1].Trim();
                int reqLv = int.Parse(cols[2].Trim());
                float x = float.Parse(cols[8].Trim());
                float y = float.Parse(cols[9].Trim());
                float z = float.Parse(cols[10].Trim());
                // 生成副本入口圆柱
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.transform.position = new Vector3(x, y, z);
                go.transform.localScale = new Vector3(1.5f, 2f, 1.5f);
                go.name = $"副本_{name}";
                // 加个交互脚本，从CSV读配置
                var interact = go.AddComponent<DungeonEntrance>();
                interact.dungeonId = id;
                interact.dungeonName = name;
                interact.reqLevel = reqLv;
                interact.mobCount = int.Parse(cols[3].Trim());
                interact.bossName = cols[4].Trim();
                interact.dropTableId = cols[5].Trim();
                interact.rewardExp = long.Parse(cols[6].Trim());
                interact.rewardGold = long.Parse(cols[7].Trim());
            }
            Debug.Log($"[副本] 加载了 {lines.Length - 1} 个副本入口");
        }

        void SpawnMapTeleports()
        {
            // 从CSV读地图配置
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "地图表_Map.csv");
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning("[地图] 找不到 地图表_Map.csv");
                return;
            }
            var lines = System.IO.File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = lines[i].Split(',');
                if (cols.Length < 15) continue;
                string id = cols[0].Trim();
                string name = cols[1].Trim();
                int reqLv = int.Parse(cols[2].Trim());
                float x = float.Parse(cols[3].Trim());
                float y = float.Parse(cols[4].Trim());
                float z = float.Parse(cols[5].Trim());
                float r = float.Parse(cols[6].Trim());
                float g = float.Parse(cols[7].Trim());
                float b = float.Parse(cols[8].Trim());
                string mobType = cols[9].Trim();
                int mobCount = int.Parse(cols[10].Trim());
                string bossName = cols[11].Trim();
                string npcList = cols[12].Trim();
                string gatherList = cols[13].Trim();
                // 生成传送点圆柱（放在新手村旁边，方便玩家找到）
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.transform.position = new Vector3(i * 2f, 1f, 3f);
                go.transform.localScale = new Vector3(1.5f, 2.5f, 1.5f);
                go.name = $"传送_{name}";
                var tp = go.AddComponent<AreaTeleport>();
                tp.targetAreaName = name;
                tp.targetPosition = new Vector3(x, y, z);
                tp.areaDesc = $"前往{name}（需{reqLv}级）";
                tp.groundColor = new Color(r, g, b);
                tp.mobType = mobType;
                tp.mobCount = mobCount;
                tp.bossName = bossName;
                tp.npcList = npcList;
                tp.gatherList = gatherList;
                // 外观配置（地图表第 16 列起：样式/尺寸/起伏/高地色/树/石/草/水面）
                tp.cfg = MapVisualConfig.FromCsvCols(cols);
                // 蓝色材质
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = new Material(Shader.Find("Standard"));
                rend.sharedMaterial.color = XiuXian.Core.UITheme.C("ui.c182");
            }
            Debug.Log($"[地图] 加载了 {lines.Length - 1} 个地图传送点");
        }

        void SpawnNode(Vector3 pos, XiuXian.World.GatheringNode.NodeType type, string itemName, int min = 1, int max = 3, float cd = 30f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 1.5f;
            go.name = $"采集点_{itemName}";
            var node = go.AddComponent<XiuXian.World.GatheringNode>();
            node.nodeType = type;
            node.outputItemName = itemName;
            node.minAmount = min;
            node.maxAmount = max;
            node.cooldown = cd;
        }

        // ================== 新游戏 ==================

        private void CreateNewGame()
        {
            Debug.Log("[游戏] 开始新游戏");

            // 创建玩家
            if (playerPrefab != null)
            {
                // 先清理场景里旧的Player，避免重复实例化两个玩家
                var oldPlayers = GameObject.FindGameObjectsWithTag("Player");
                foreach (var old in oldPlayers) Destroy(old);

                player = Instantiate(playerPrefab, new Vector3(0, 1, 0), Quaternion.identity);
                player.name = "Player";
                EnsurePlayerComponents(player);
            }
            else
            {
                Debug.LogWarning("[游戏] 未设置玩家预制体，请在 Inspector 中拖入 Player Prefab");
                return;
            }

            // 初始化角色数据：沿用预制体（Player.prefab → CharacterStats.profile）上的设定，
            // 不在这里硬编码覆盖，否则自动搭建配置的主角属性会失效
            var stats = player.GetComponent<Character.CharacterStats>();
            if (stats != null && stats.profile == null)
            {
                stats.profile = new CharacterProfile
                {
                    characterName = "无名修士",
                    characterClass = CharacterClass.Swordsman,
                    level = 1
                };
            }
            // 创角名：主菜单取名框写进 PlayerPrefs，这里落到角色档（多账号靠角色名区分）
            if (stats != null)
            {
                string pendingName = PlayerPrefs.GetString("XiuXian_NewCharName", "");
                if (!string.IsNullOrEmpty(pendingName))
                {
                    stats.profile.characterName = pendingName;
                    PlayerPrefs.DeleteKey("XiuXian_NewCharName");
                    PlayerPrefs.Save();
                    Debug.Log($"[游戏] 新角色命名 = {pendingName}（{SaveSlots.SlotName(SaveSlots.Current)}）");
                }
                else if (string.IsNullOrEmpty(stats.profile.characterName))
                {
                    stats.profile.characterName = "无名修士";
                }

                // 职业：主菜单创角时选好的职业ID（职业表_Class.csv）在这里落到 profile，
                // 初始血量/法力/攻防/移速也全部按表给，然后按职业重建技能槽 + 换角色模型
                int classId = PlayerPrefs.GetInt(XiuXian.Data.ClassTable.NewClassKey, 1);
                var cls = XiuXian.Data.ClassTable.ById(classId);
                if (cls != null)
                {
                    stats.profile.characterClass = XiuXian.Data.ClassTable.ToClass(cls.enumName);
                    stats.profile.maxHealth = cls.hp;
                    stats.profile.currentHealth = cls.hp;
                    stats.profile.maxMana = cls.mp;
                    stats.profile.currentMana = cls.mp;
                    stats.profile.attack = cls.atk;
                    stats.profile.defense = cls.def;
                    stats.profile.speed = cls.speed;
                    Debug.Log($"[游戏] 职业 = {cls.className}（{cls.enumName}），初始 血{cls.hp:F0} 蓝{cls.mp:F0} 攻{cls.atk:F0} 防{cls.def:F0}");
                }

                var skillMgr = player.GetComponent<Character.SkillManager>();
                if (skillMgr != null) skillMgr.RebuildForClass();
                XiuXian.Character.PlayerModelLoader.Apply(player);
            }

            // 设置相机跟随
            var cam = UnityEngine.Camera.main?.GetComponent<Camera.CameraController>();
            if (cam != null)
            {
                cam.SetTarget(player.transform);
            }
        }

        // ================== 存档系统 ==================

        /// <summary>保存到当前选中的存档槽，弹提示。</summary>
        public void SaveGame() => SaveGameToSlot(SaveSlots.Current, silent: false);

        private void OnApplicationQuit()
        {
            OfflineGain.MarkExit();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) OfflineGain.MarkExit();
            else if (player != null) OfflineGain.ApplyOnLogin(player.GetComponent<XiuXian.Character.CharacterStats>());
        }

        /// <summary>自动存档：升级/换图触发，静默写当前槽。</summary>
        public void AutoSave() => SaveGameToSlot(SaveSlots.Current, silent: true);

        public void SaveGameToSlot(int slot, bool silent = false)
        {
            if (player == null) return;
            var stats = player.GetComponent<Character.CharacterStats>();
            if (stats == null) return;

            var saveData = new GameSaveData
            {
                profile = stats.profile,
                inventory = player.GetComponent<InventorySystem>()?.GetSaveEntries(),
                enhanceLevels = player.GetComponent<InventorySystem>()?.enhanceLevels,
                equipPolishes = player.GetComponent<InventorySystem>()?.GetPolishSave(),
                meridianIds = player.GetComponent<XiuXian.Cultivation.MeridianSystem>()?.GetSaveIds(),
                gacha = gacha,
                vip = vip,
                mails = mails,
            };
            string json = JsonUtility.ToJson(saveData, true);
            string path = SlotPath(slot);
            System.IO.File.WriteAllText(path, json);

            Debug.Log($"[存档] 已写入槽位{slot} -> {path}");
            if (!silent && UIManager.Instance != null)
                UIManager.Instance.ShowNotification(XiuXian.Core.TextTable.Format("SAVE_Slot", "已保存到槽位{0}", slot));
        }

        /// <summary>读取当前选中的存档槽。</summary>
        public bool LoadGame() => LoadGameFromSlot(SaveSlots.Current);

        public bool LoadGameFromSlot(int slot)
        {
            string path = SlotPath(slot);
            if (!System.IO.File.Exists(path)) return false;

            try
            {
                string json = System.IO.File.ReadAllText(path);
                var saveData = JsonUtility.FromJson<GameSaveData>(json);
                bool hasWrappedProfile = json.Contains("\"profile\"");
                var profile = hasWrappedProfile && saveData != null ? saveData.profile : null;
                var inventoryEntries = hasWrappedProfile && saveData != null ? saveData.inventory : null;

                // 兼容旧版只保存 CharacterProfile 的 JSON。
                // 不能只判断 saveData.profile 是否为 null：JsonUtility 会为缺失的嵌套对象创建默认值。
                if (!hasWrappedProfile)
                    profile = JsonUtility.FromJson<CharacterProfile>(json);
                if (profile == null)
                    throw new System.Exception("存档中没有有效的角色档案");

                // 抽奖/仙缘状态（老存档没有这两个字段，保持默认）
                if (saveData != null && saveData.gacha != null) gacha = saveData.gacha;
                if (saveData != null && saveData.vip != null) vip = saveData.vip;
                if (saveData != null && saveData.mails != null) mails = saveData.mails;
                if (mails == null) mails = new System.Collections.Generic.List<MailItem>();
                if (gacha.collection == null) gacha.collection = new System.Collections.Generic.List<string>();
            if (gacha.exchangeLog == null) gacha.exchangeLog = new System.Collections.Generic.List<string>();
            if (gacha.incomeLog == null) gacha.incomeLog = new System.Collections.Generic.List<string>();
            XiuXian.Gacha.GachaSystem.EnsurePity();
                if (vip.firstDoubled == null) vip.firstDoubled = new System.Collections.Generic.List<string>();
            if (vip.rechargeLog == null) vip.rechargeLog = new System.Collections.Generic.List<string>();
                XiuXian.Vip.VipSystem.Recalc();
                XiuXian.Vip.VipSystem.RefreshDaily();

                // 创建玩家并加载数据
                // 先找场景里已经存在的原有玩家，不删除不重建，保留原来的模型和配置
                player = GameObject.FindGameObjectWithTag("Player");
                if (player == null && playerPrefab != null)
                {
                    // 场景里没有玩家才创建新的
                    player = Instantiate(playerPrefab, new Vector3(0, 1, 0), Quaternion.identity);
                    player.name = "Player";
                    EnsurePlayerComponents(player);
                }
                else if (player != null)
                {
                    // 用场景里原有的玩家，补全缺失的组件
                    EnsurePlayerComponents(player);
                }

                    var stats = player.GetComponent<Character.CharacterStats>();
                    if (stats != null)
                    {
                        stats.profile = profile;
                        // 职业来自存档：先按职业重建技能槽，再按职业换模型（顺序不能反，否则模型还是上一个职业的）
                        var skillMgr = player.GetComponent<Character.SkillManager>();
                        if (skillMgr != null) skillMgr.RebuildForClass();
                        XiuXian.Character.PlayerModelLoader.Apply(player);
                        // 恢复满血（读档后）
                        profile.currentHealth = stats.FinalMaxHealth;
                        profile.currentMana = stats.FinalMaxMana;
                        // 同步：总经验>0但realmExp=0时，把总经验灌入realmExp
                        if (profile.realmExp <= 0 && profile.experience > 0)
                            profile.realmExp = profile.experience;
                        // level 和 realmExp 同步
                        long needExp = profile.GetRealmExpForBreakthrough();
                        profile.level = Mathf.Clamp(1 + (int)(profile.realmExp / profile.GetRealmLevelStepExp()), 1, 9);
                    }

                    var inventory = player.GetComponent<InventorySystem>();
                    if (inventory != null)
                    {
                        if (inventoryEntries != null)
                            inventory.RestoreFromSave(inventoryEntries, itemDatabase);
                        if (saveData.enhanceLevels != null && saveData.enhanceLevels.Length == inventory.enhanceLevels.Length)
                            inventory.enhanceLevels = (int[])saveData.enhanceLevels.Clone();
                        // 洗练词条还原（老存档没有该字段则跳过）
                        if (hasWrappedProfile && saveData != null && saveData.equipPolishes != null)
                            inventory.ApplyPolishSave(saveData.equipPolishes);
                        // 强化等级/词条变了要重算一次装备加成
                        inventory.RecalculateEquipmentBonus();

                        // 经脉穴位还原（老存档没有该字段则跳过）
                        var meridian = player.GetComponent<XiuXian.Cultivation.MeridianSystem>();
                        if (meridian == null) meridian = player.AddComponent<XiuXian.Cultivation.MeridianSystem>();
                        if (hasWrappedProfile && saveData != null && saveData.meridianIds != null)
                            meridian.SetFromSave(saveData.meridianIds);
                    }

                    // 旧抽奖漏发补发：图鉴登记过、背包和装备里都没有的，补一件进来（一个存档只跑一次）
                    if (inventory != null)
                    {
                        int backfilled = XiuXian.Gacha.GachaBackfill.RunOnce(
                            this, player.GetComponent<Character.CharacterStats>(), inventory, gacha);
                        if (backfilled > 0) SaveGameToSlot(slot, silent: true);
                    }

                    var cam = UnityEngine.Camera.main?.GetComponent<Camera.CameraController>();
                    if (cam != null)
                        cam.SetTarget(player.transform);

                Debug.Log($"[读档] 已加载存档：{profile.characterName} Lv.{profile.level} {profile.GetRealmName()}");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[读档] 存档加载失败: {e.Message}");
                return false;
            }
        }

        private void Update()
        {
            // F5 快速存档
            if (XiuXian.Core.KeyBindings.Down("Save"))
                SaveGame();

            // F9 快速读档
            if (XiuXian.Core.KeyBindings.Down("Load"))
            {
                if (player != null) Destroy(player);
                LoadGame();
                if (player != null && UIManager.Instance != null)
                    UIManager.Instance.BindPlayer(player);
            }
        }

        // ================== 公共接口 ==================

        /// <summary>
        /// 确保玩家身上挂齐运行时组件（BuffSystem 等），不依赖 prefab 预制。
        /// </summary>
        void EnsurePlayerComponents(GameObject p)
        {
            if (p == null) return;
            // 不自动加任何多余物理组件，避免和原来的移动脚本冲突
            if (p.GetComponent<XiuXian.Buff.BuffSystem>() == null)
                p.AddComponent<XiuXian.Buff.BuffSystem>();
            // 玩家精灵图
            if (p.GetComponent<XiuXian.Character.PlayerSpriteApplier>() == null)
                p.AddComponent<XiuXian.Character.PlayerSpriteApplier>();

            // 玩家五行属性按职业走：剑修金、医师木、法师火
            var pStats = p.GetComponent<XiuXian.Character.CharacterStats>();
            if (pStats != null && pStats.profile != null)
            {
                switch (pStats.profile.characterClass)
                {
                    case XiuXian.Data.CharacterClass.Swordsman:
                        pStats.element = XiuXian.Data.Element.Metal; break;
                    case XiuXian.Data.CharacterClass.Alchemist:
                        pStats.element = XiuXian.Data.Element.Wood; break;
                    case XiuXian.Data.CharacterClass.Mage:
                        pStats.element = XiuXian.Data.Element.Fire; break;
                    default:
                        pStats.element = XiuXian.Data.Element.None; break;
                }

                // 图鉴集齐加成：进游戏/读档后按已收集进度重算一次
                XiuXian.Core.AchievementSystem.Instance.ApplyToPlayer(pStats);
            }
        }

        /// <summary>
        /// 获取玩家 GameObject
        /// </summary>
        public GameObject GetPlayer() => player;

        /// <summary>
        /// 从CSV生成怪物
        /// </summary>
        void SpawnMonstersFromCSV()
        {
            // 开局免仇恨计时（新手刚进游戏那几秒不被野外怪围殴）
            XiuXian.Core.SafeZone.StartGrace();

            // 角色表驱动：区域=新手村 且 类别=野外怪 的行全部生成
            var rows = XiuXian.Core.CharacterTable.InRegion(HomeRegion, "野外怪");
            if (rows.Count == 0)
            {
                Debug.LogWarning("[怪物] 角色表里没有「新手村」的野外怪配置");
                return;
            }

            int eliteRolls = 0;
            int eliteHits = 0;
            foreach (var r in rows)
            {
                Vector3 spawnPos = new Vector3(r.x, 0f, r.z);
                var go = XiuXian.Core.MonsterFactory.Create(r.name, XiuXian.Core.UITheme.C("pal.fx_red"), spawnPos);
                go.name = $"Monster_{r.name}";

                // 挂怪物AI组件（RequireComponent 会同时挂上 CharacterStats）
                var ai = go.AddComponent<XiuXian.Character.MonsterAI>();
                ai.moveSpeed = r.moveSpeed;
                ai.detectRange = XiuXian.Core.CombatTable.Value("wild_detect_range", 8f);
                ai.respectsSafeZone = true;   // 野外怪遵守新手村安全区
                ai.attackRange = XiuXian.Core.CombatTable.Value("wild_attack_range", 2f);
                ai.attackDamage = r.atk;
                ai.expReward = r.exp;
                if (r.respawn > 0f) ai.respawnDelay = r.respawn;

                // 把表里的血量/攻防/等级真正写进角色属性
                var mstats = go.GetComponent<XiuXian.Character.CharacterStats>();
                if (mstats != null)
                {
                    if (mstats.profile == null) mstats.profile = new XiuXian.Data.CharacterProfile();
                    mstats.profile.characterName = r.name;
                    mstats.profile.level = r.level;
                    mstats.profile.maxHealth = r.hp;
                    mstats.profile.currentHealth = r.hp;
                    mstats.profile.attack = r.atk;
                    mstats.profile.defense = r.def;
                    mstats.profile.speed = r.moveSpeed;
                }
                // 五行属性：被技能克制时伤害会翻倍/削半
                var mstats2 = go.GetComponent<XiuXian.Character.CharacterStats>();
                if (mstats2 != null) mstats2.element = r.element;

                // 精英化：按 词缀表_Elite.csv 抽 1~2 条词缀（不改进度/任务用的角色名）
                if (XiuXian.Core.EliteAffixTable.All.Count > 0 && UnityEngine.Random.value < EliteChance)
                {
                    int affixCount = UnityEngine.Random.value < XiuXian.Core.DropWeightTable.Value("elite_double_affix_chance", 0.22f) ? 2 : 1;
                    var ea = XiuXian.Character.EliteAffix.Attach(go, r.level, affixCount);
                    if (ea != null) eliteHits++;
                }
                eliteRolls++;

                Debug.Log($"[怪物] 生成 {r.name} at ({r.x},{r.z}) HP={r.hp:F0} ATK={r.atk:F0} DEF={r.def:F0} EXP={r.exp} 重生={r.respawn:F0}s");
            }
            Debug.Log($"[怪物] 从角色表加载了 {rows.Count} 只野外怪");
            DumpNewSystemsCheck(rows.Count, eliteRolls, eliteHits);
        }

        /// <summary>
        /// GM 刷怪：按角色表里的名字在指定坐标造一只怪（配置全走 角色表_Character.csv）。
        /// 表里没有这个名字、或者它是 NPC，返回 null。
        /// </summary>
        public GameObject SpawnMonsterByName(string monsterName, Vector3 pos)
        {
            var r = XiuXian.Core.CharacterTable.Get(monsterName);
            if (r == null || r.IsNpc) return null;

            var go = XiuXian.Core.MonsterFactory.Create(r.name, XiuXian.Core.UITheme.C("pal.fx_red"), pos);
            go.name = $"Monster_{r.name}_GM";

            var ai = go.AddComponent<XiuXian.Character.MonsterAI>();
            ai.moveSpeed = r.moveSpeed;
            ai.detectRange = XiuXian.Core.CombatTable.Value("wild_detect_range", 8f);
            ai.respectsSafeZone = false;      // GM 刷出来的怪不吃安全区，方便直接测战斗
            ai.attackRange = XiuXian.Core.CombatTable.Value("wild_attack_range", 2f);
            ai.attackDamage = r.atk;
            ai.expReward = r.exp;
            if (r.respawn > 0f) ai.respawnDelay = r.respawn;

            var ms = go.GetComponent<XiuXian.Character.CharacterStats>();
            if (ms != null)
            {
                if (ms.profile == null) ms.profile = new XiuXian.Data.CharacterProfile();
                ms.profile.characterName = r.name;
                ms.profile.level = r.level;
                ms.profile.maxHealth = r.hp;
                ms.profile.currentHealth = r.hp;
                ms.profile.attack = r.atk;
                ms.profile.defense = r.def;
                ms.profile.speed = r.moveSpeed;
                ms.element = r.element;
            }

            Debug.Log($"[GM] 刷怪 {r.name}（{r.category}）at ({pos.x:F1},{pos.z:F1}) HP={r.hp:F0} ATK={r.atk:F0}");
            return go;
        }

        /// <summary>自检：把灵根/精英的运行期事实落盘，便于核对（可随时删）</summary>
        void DumpNewSystemsCheck(int spawnRows, int eliteRolls, int eliteHits)
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("time=" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                var pc = UnityEngine.Object.FindObjectOfType<XiuXian.Character.PlayerController>();
                if (pc != null)
                {
                    var ps = pc.GetComponent<XiuXian.Character.CharacterStats>();
                    if (ps != null && ps.profile != null)
                    {
                        var rootRow = XiuXian.Core.RootTable.Get(ps.profile.rootId);
                        string rootName = rootRow != null ? rootRow.name : "(未抽到)";
                        sb.AppendLine($"player.rootId={ps.profile.rootId} rootName={rootName}");
                        sb.AppendLine($"player.cultSpeedFinal={ps.FinalCultivationSpeed:F3} hp={ps.profile.currentHealth:F0}/{ps.profile.maxHealth:F0}");
                    }
                }
                var all = UnityEngine.Object.FindObjectsOfType<XiuXian.Character.MonsterAI>();
                int eliteCount = 0;
                foreach (var ai in all)
                {
                    var ea = ai.GetComponent<XiuXian.Character.EliteAffix>();
                    if (ea == null) continue;
                    eliteCount++;
                    sb.AppendLine($"ELITE {ai.gameObject.name} => {ea.DisplayName}  speedMul={ea.SpeedMul:F2} atkMul={ea.AttackMul:F2} dmgTakenMul={ea.DamageTakenMul:F2}");
                }
                sb.AppendLine($"monsterTotal={all.Length} eliteCount={eliteCount} EliteChance={EliteChance} spawnRows={spawnRows} eliteRolls={eliteRolls} eliteHits={eliteHits} affixTableRows={XiuXian.Core.EliteAffixTable.All.Count}");
                System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "new_systems_check.log"), sb.ToString());
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[自检] 写盘失败: " + e.Message);
            }
        }

        /// <summary>
        /// 从角色表生成NPC（任务/商店/炼丹/炼器/长老全部由表驱动）
        /// </summary>
        void SpawnNPCsFromCSV()
        {
            var rows = XiuXian.Core.CharacterTable.InRegion(HomeRegion, "NPC");
            if (rows.Count == 0)
            {
                Debug.LogWarning("[NPC] 角色表里没有「新手村」的NPC配置");
                return;
            }

            foreach (var r in rows)
            {
                // 长老类NPC由 SubMapSystem 负责（要挂任务链组件），这里跳过避免重复生成
                if (r.category.Contains("长老")) continue;

                Vector3 npcPos = new Vector3(r.x, 0f, r.z);
                var go = XiuXian.Core.MonsterFactory.Create(
                    r.name, XiuXian.Core.UITheme.C("ui.c183"), npcPos, 1.9f * r.bodyScale);
                go.name = $"NPC_{r.name}";

                // NPC 不挡路：碰撞体转成触发器，只用于触发 [E] 交互提示
                var col = go.GetComponent<Collider>();
                if (col != null) col.isTrigger = true;

                var npc = go.AddComponent<XiuXian.NPC.NPCInteractable>();
                npc.npcName = r.name;
                npc.dialogText = string.IsNullOrEmpty(r.dialogue) ? "你好，修仙者。" : r.dialogue;
                npc.functionType = string.IsNullOrEmpty(r.function) ? "talk" : r.function;

                // 长老板 NPC：按表里的任务链 ID 挂接任务
                if (!string.IsNullOrEmpty(r.param))
                {
                    var elder = go.AddComponent<XiuXian.Npc.ElderNPC>();
                    elder.questIds = r.param.Split('|');
                    elder.interactRange = 6f;
                }

                Debug.Log($"[NPC] 生成 {r.name} ({r.category} · {r.function}) at ({r.x},{r.z})");
            }
            Debug.Log($"[NPC] 从角色表加载了 {rows.Count} 个NPC");
        }
    }
}
