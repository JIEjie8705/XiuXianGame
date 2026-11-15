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

        [System.Serializable]
        private class GameSaveData
        {
            public int version = 3;
            public CharacterProfile profile;
            public List<InventorySaveEntry> inventory;
            public int[] enhanceLevels;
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

            // 商店商品接 CSV
            var shop = FindObjectOfType<XiuXian.Shop.ShopSystem>();
            if (shop != null) CsvDataLoader.LoadShop(shop.stock, itemDatabase);

            // 自动挂背包面板（按B开关）
            if (FindObjectOfType<XiuXian.UI.InventoryPanel>() == null)
                gameObject.AddComponent<XiuXian.UI.InventoryPanel>();

            // 挂小地图
            if (FindObjectOfType<XiuXian.UI.Minimap>() == null)
                gameObject.AddComponent<XiuXian.UI.Minimap>();

            // 挂新地图生成器
            if (FindObjectOfType<NewMapGenerator>() == null)
                gameObject.AddComponent<NewMapGenerator>();

            // 尝试读档
            if (!LoadGame())
            {
                // 新游戏
                CreateNewGame();
            }

            // 绑定UI
            if (player != null && UIManager.Instance != null)
            {
                UIManager.Instance.BindPlayer(player);
            }

            // 生成采集点
            SpawnGatheringNodes();

            // 生成副本入口
            SpawnDungeonEntrances();

            // 生成区域传送点（从地图CSV读配置）
            SpawnMapTeleports();

            // 从CSV生成怪物
            SpawnMonstersFromCSV();

            // 从CSV生成NPC
            SpawnNPCsFromCSV();

            // 生成合成站（丹炉/器台）
            SpawnCraftStation(new Vector3(3f, 0.5f, -3f), "丹炉", "炼丹");
            SpawnCraftStation(new Vector3(-3f, 0.5f, -3f), "器台", "炼器");

            // 给地面贴草地纹理
            ApplyGroundTexture();
        }

        void ApplyGroundTexture()
        {
            var ground = GameObject.Find("Ground");
            if (ground == null) return;
            var tex = Resources.Load<Texture2D>("Art/Terrain/grass");
            if (tex == null)
            {
                Debug.LogWarning("[地形] 找不到草地纹理");
                return;
            }
            var rend = ground.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial.mainTexture = tex;
                rend.sharedMaterial.color = Color.white;
                Debug.Log("[地形] 草地纹理已应用");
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
                // 蓝色材质
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = new Material(Shader.Find("Standard"));
                rend.sharedMaterial.color = new Color(0.2f, 0.5f, 1f);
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

            // 设置相机跟随
            var cam = UnityEngine.Camera.main?.GetComponent<Camera.CameraController>();
            if (cam != null)
            {
                cam.SetTarget(player.transform);
            }
        }

        // ================== 存档系统 ==================

        /// <summary>保存到默认槽（slot 0 自动存档），弹提示。</summary>
        public void SaveGame() => SaveGameToSlot(AutoSlot, silent: false);

        /// <summary>自动存档：升级/换图触发，静默写 slot 0。</summary>
        public void AutoSave() => SaveGameToSlot(AutoSlot, silent: true);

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
            };
            string json = JsonUtility.ToJson(saveData, true);
            string path = SlotPath(slot);
            System.IO.File.WriteAllText(path, json);

            Debug.Log($"[存档] 已写入槽位{slot} -> {path}");
            if (!silent && UIManager.Instance != null)
                UIManager.Instance.ShowNotification($"已保存到槽位{slot}");
        }

        /// <summary>读取默认槽（slot 0）。</summary>
        public bool LoadGame() => LoadGameFromSlot(AutoSlot);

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

                // 创建玩家并加载数据
                if (playerPrefab != null)
                {
                    // 游戏中读档（暂停菜单）：先销毁旧玩家，避免场上出现双主角
                    if (player != null) Destroy(player);

                    player = Instantiate(playerPrefab, new Vector3(0, 1, 0), Quaternion.identity);
                    player.name = "Player";
                    EnsurePlayerComponents(player);

                    var stats = player.GetComponent<Character.CharacterStats>();
                    if (stats != null)
                    {
                        stats.profile = profile;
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
                        // 强化等级变了要重算一次装备加成
                        inventory.RecalculateEquipmentBonus();
                    }

                    var cam = UnityEngine.Camera.main?.GetComponent<Camera.CameraController>();
                    if (cam != null)
                        cam.SetTarget(player.transform);
                }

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
            if (Input.GetKeyDown(KeyCode.F5))
                SaveGame();

            // F9 快速读档
            if (Input.GetKeyDown(KeyCode.F9))
            {
                if (player != null) Destroy(player);
                LoadGame();
                if (player != null && UIManager.Instance != null)
                    UIManager.Instance.BindPlayer(player);
            }

            // ESC 暂停菜单（预留）
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Debug.Log("[游戏] ESC - 暂停菜单（待实现）");
            }
        }

        // ================== 公共接口 ==================

        /// <summary>
        /// 确保玩家身上挂齐运行时组件（BuffSystem 等），不依赖 prefab 预制。
        /// </summary>
        void EnsurePlayerComponents(GameObject p)
        {
            if (p == null) return;
            if (p.GetComponent<XiuXian.Buff.BuffSystem>() == null)
                p.AddComponent<XiuXian.Buff.BuffSystem>();
            // 玩家精灵图
            if (p.GetComponent<XiuXian.Character.PlayerSpriteApplier>() == null)
                p.AddComponent<XiuXian.Character.PlayerSpriteApplier>();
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
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "怪物表_Monster.csv");
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning("[怪物] 找不到 怪物表_Monster.csv");
                return;
            }
            var lines = System.IO.File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = lines[i].Split(',');
                if (cols.Length < 13) continue;
                string id = cols[0].Trim();
                string name = cols[1].Trim();
                string texPath = cols[3].Trim();
                int hp = int.Parse(cols[4].Trim());
                int atk = int.Parse(cols[5].Trim());
                int def = int.Parse(cols[6].Trim());
                int exp = int.Parse(cols[7].Trim());
                float x = float.Parse(cols[9].Trim());
                float y = float.Parse(cols[10].Trim());
                float z = float.Parse(cols[11].Trim());
                // 生成怪物（红色Cube占位）
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.position = new Vector3(x, y + 0.5f, z);
                go.transform.localScale = new Vector3(1f, 1.5f, 1f);
                go.name = $"Monster_{name}";
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = new Material(Shader.Find("Standard"));
                // 加载贴图
                if (!string.IsNullOrEmpty(texPath))
                {
                    var tex = Resources.Load<Texture2D>(texPath);
                    if (tex != null)
                    {
                        rend.sharedMaterial.mainTexture = tex;
                        rend.sharedMaterial.color = Color.white;
                        Debug.Log($"[怪物] {name} 贴图加载成功: {texPath}");
                    }
                    else
                    {
                        rend.sharedMaterial.color = new Color(0.8f, 0.2f, 0.2f);
                        Debug.LogWarning($"[怪物] {name} 找不到贴图: {texPath}");
                    }
                }
                else
                {
                    rend.sharedMaterial.color = new Color(0.8f, 0.2f, 0.2f);
                }
                // 挂怪物AI组件
                var ai = go.AddComponent<XiuXian.Character.MonsterAI>();
                ai.moveSpeed = 2f;
                ai.detectRange = 8f;
                ai.attackRange = 2f;
                ai.attackDamage = atk;
                ai.expReward = exp;
                Debug.Log($"[怪物] 生成 {name} at ({x},{y},{z}) HP={hp} ATK={atk}");
            }
            Debug.Log($"[怪物] 从CSV加载了 {lines.Length - 1} 个怪物");
        }

        /// <summary>
        /// 从CSV生成NPC
        /// </summary>
        void SpawnNPCsFromCSV()
        {
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "NPC表_NPC.csv");
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning("[NPC] 找不到 NPC表_NPC.csv");
                return;
            }
            var lines = System.IO.File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = lines[i].Split(',');
                if (cols.Length < 10) continue;
                string id = cols[0].Trim();
                string name = cols[1].Trim();
                string texPath = cols[3].Trim();
                string npcType = cols[4].Trim();
                float x = float.Parse(cols[7].Trim());
                float y = float.Parse(cols[8].Trim());
                float z = float.Parse(cols[9].Trim());
                // 生成NPC（黄色Capsule占位）
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.position = new Vector3(x, y + 1f, z);
                go.transform.localScale = new Vector3(0.8f, 1.2f, 0.8f);
                go.name = $"NPC_{name}";
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = new Material(Shader.Find("Standard"));
                // 加载贴图
                if (!string.IsNullOrEmpty(texPath))
                {
                    var tex = Resources.Load<Texture2D>(texPath);
                    if (tex != null)
                    {
                        rend.sharedMaterial.mainTexture = tex;
                        rend.sharedMaterial.color = Color.white;
                        Debug.Log($"[NPC] {name} 贴图加载成功: {texPath}");
                    }
                    else
                    {
                        rend.sharedMaterial.color = new Color(0.9f, 0.8f, 0.2f);
                    }
                }
                else
                {
                    rend.sharedMaterial.color = new Color(0.9f, 0.8f, 0.2f);
                }
                // 挂NPC交互组件
                var npc = go.AddComponent<XiuXian.NPC.NPCInteractable>();
                npc.npcName = name;
                npc.functionType = npcType;
                Debug.Log($"[NPC] 生成 {name} ({npcType}) at ({x},{y},{z})");
            }
            Debug.Log($"[NPC] 从CSV加载了 {lines.Length - 1} 个NPC");
        }
    }
}
