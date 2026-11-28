using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XiuXian.Data;
using XiuXian.Character;
using XiuXian.Core;
using XiuXian.Cultivation;
using XiuXian.Inventory;
using XiuXian.Shop;

// 一键搭建：地面 / 玩家(含组件与数据绑定) / 相机 / GameManager / UI / 数据资产 / 测试怪物
// 入口：菜单 XiuXian → 一键搭建项目，或命令行 -executeMethod XiuXianSetup.ProjectBuilder.Build
namespace XiuXianSetup
{
    public static class ProjectBuilder
    {
        private static Font uiFont;

        [MenuItem("XiuXian/一键搭建项目")]
        public static void Build()
        {
            Debug.Log("[BUILDER] 开始搭建 ...");
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureFolders();
            var realms = CreateRealmAssets();
            List<ItemData> equipItems;
            var equips = CreateEquipmentAssets(out equipItems);
            var items = CreateItemAssets();
            var skills = CreateSkillAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- 地面 ----------
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) groundLayer = 8; // 兜底：约定第 8 层为 Ground

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(10f, 1f, 10f);
            ground.layer = groundLayer;
            ground.GetComponent<Renderer>().sharedMaterial = MakeMat("Ground", new Color(0.35f, 0.42f, 0.30f));

            // ---------- 边界隐形墙（地面 100x100，四边各一面，挡住玩家与怪物） ----------
            var wallRoot = new GameObject("WorldBounds");
            var wallMat = new Material(Shader.Find("Standard"));
            wallMat.color = new Color(0.5f, 0.5f, 0.5f, 0f);
            var walls = new (string name, Vector3 pos, Vector3 scale)[]
            {
                ("Wall_North", new Vector3(0f, 5f, 50f), new Vector3(104f, 10f, 4f)),
                ("Wall_South", new Vector3(0f, 5f, -50f), new Vector3(104f, 10f, 4f)),
                ("Wall_East", new Vector3(50f, 5f, 0f), new Vector3(4f, 10f, 104f)),
                ("Wall_West", new Vector3(-50f, 5f, 0f), new Vector3(4f, 10f, 104f)),
            };
            foreach (var w in walls)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = w.name;
                wall.transform.SetParent(wallRoot.transform, false);
                wall.transform.position = w.pos;
                wall.transform.localScale = w.scale;
                wall.layer = 0; // Default 层：点击移动射线不检测它，但物理阻挡仍有效
                var rend = wall.GetComponent<Renderer>();
                rend.sharedMaterial = wallMat;
                rend.enabled = false; // 隐形
            }

            // ---------- 玩家（存为 Prefab，场景中保留未激活占位实例，运行时由 GameManager 实例化，避免双主角） ----------
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 1f, 0f);
            player.GetComponent<Renderer>().sharedMaterial = MakeMat("Player", new Color(0.25f, 0.55f, 0.95f));

            var rb = player.AddComponent<Rigidbody>();
            rb.mass = 1f;
            var stats = player.AddComponent<CharacterStats>();
            stats.profile = new CharacterProfile
            {
                characterName = "无名修士",
                characterClass = CharacterClass.Swordsman,   // 默认职业：剑修
                level = 1,
                realm = CultivationRealm.Mortal,
                stage = RealmStage.Peak,  // 凡人·大圆满：TryBreakthrough 要求大圆满，凡人期不推进小阶段，否则会卡死首次突破
                maxHealth = 150f, currentHealth = 150f,
                maxMana = 80f, currentMana = 80f,
                attack = 30f, defense = 8f, speed = 6f,
                critRate = 0.15f, critDamage = 1.8f,
                cultivationSpeed = 2f,
                spiritStones = 500, gold = 2000
            };

            var controller = player.AddComponent<PlayerController>();
            controller.groundLayer = 1 << groundLayer;
            controller.moveSpeed = 5f;

            var inventory = player.AddComponent<InventorySystem>();
            inventory.maxSlots = 40;
            // 关键：新建的 ScriptableObject 必须先入库刷新，否则 AddItem 写入的是临时对象，存预制体时引用会丢
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            inventory.equippedItems[(int)EquipmentSlot.Weapon] = FindEquip(equips, "青锋剑");
            inventory.equippedItems[(int)EquipmentSlot.Armor] = FindEquip(equips, "道袍");
            inventory.equippedItems[(int)EquipmentSlot.Boots] = FindEquip(equips, "布鞋");
            inventory.equippedItems[(int)EquipmentSlot.Necklace] = FindEquip(equips, "灵玉坠");
            // 编辑器阶段直接写列表：AddItem 会先把空位补满 40 格，导致新条目永远进不来
            inventory.inventory.Add(new InventorySlot(FindItem(items, "回血丹"), 5));
            inventory.inventory.Add(new InventorySlot(FindItem(items, "回灵丹"), 5));
            inventory.inventory.Add(new InventorySlot(FindItem(items, "聚灵丹"), 3));
            // 备用装备放背包：点击可穿戴（会自动换下当前并放回旧件）
            int issued = 0;
            foreach (var e in equips)
            {
                if (IsStartingEquip(e.equipmentName)) continue;
                var diskItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/" + e.equipmentName + "_装备物品.asset");
                if (diskItem == null) { Debug.LogWarning("[BUILDER] 装备物品未入库: " + e.equipmentName); continue; }
                inventory.inventory.Add(new InventorySlot(diskItem, 1));
                issued++;
            }
            Debug.Log("[BUILDER] 备用装备发放 " + issued + " 件 | 发放后背包列表长度: " + inventory.inventory.Count);

            var cultivation = player.AddComponent<CultivationSystem>();
            cultivation.characterStats = stats;
            cultivation.baseCultivationRate = 50f;   // 打坐 50 修为/秒（默认 10）
            cultivation.realmDataArray = realms.ToArray();

            var skillManager = player.AddComponent<SkillManager>();
            skillManager.equippedSkills = new SkillData[6];
            for (int i = 0; i < skills.Count && i < 6; i++) skillManager.equippedSkills[i] = skills[i];

            Directory.CreateDirectory("Assets/Prefabs");
            AssetDatabase.Refresh();
            // 强制导入：保证刚创建的 ItemData/EquipmentData 已入库，AddItem 写入的引用能序列化进预制体
            AssetDatabase.ImportAsset("Assets/Data", ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.SaveAssets();
            var playerPrefab = PrefabUtility.SaveAsPrefabAsset(player, "Assets/Prefabs/Player.prefab");
            Debug.Log("[BUILDER] 预制体背包条目数: " + player.GetComponent<InventorySystem>().inventory.Count);
            player.SetActive(false); // 场景中仅作预制体来源，运行时由 GameManager 实例化，避免双主角

            // ---------- 相机 ----------
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            camGO.AddComponent<Camera>();
            camGO.AddComponent<AudioListener>();
            var cam = camGO.AddComponent<XiuXian.Camera.CameraController>();
            cam.angle = 45f;
            cam.distance = 15f;
            cam.followSpeed = 5f;

            // ---------- 灯光 ----------
            var lightGO = new GameObject("Directional Light");
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // ---------- GameManager ----------
            var gmGO = new GameObject("GameManager");
            var gm = gmGO.AddComponent<GameManager>();
            gm.playerPrefab = playerPrefab;
            var allItems = new List<ItemData>(items);
            allItems.AddRange(equipItems);
            gm.itemDatabase = allItems;

            // ---------- UI 与商城 ----------
            BuildUI(realms, equips, items);
            BuildShop(allItems);

            // ---------- 测试怪物（文档第 5 步：不复制 Player，改为怪物专用组件组合） ----------
            var monsterMat = MakeMat("Monster", new Color(0.85f, 0.25f, 0.20f));
            for (int i = 0; i < 3; i++)
            {
                var monster = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                monster.name = "Monster_" + (i + 1);
                monster.tag = "Monster";
                monster.transform.position = new Vector3(6f + i * 3f, 1f, 6f);
                monster.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);
                monster.GetComponent<Renderer>().sharedMaterial = monsterMat;

                var mrb = monster.AddComponent<Rigidbody>();
                mrb.mass = 1f;
                var mstats = monster.AddComponent<CharacterStats>();
                mstats.profile = new CharacterProfile
                {
                    characterName = "妖兽",
                    level = 2,
                    maxHealth = 40f, currentHealth = 40f,
                    maxMana = 0f, currentMana = 0f,
                    attack = 5f, defense = 0f, speed = 3f
                };
                var ai = monster.AddComponent<MonsterAI>();
                ai.patrolRadius = 6f;
                ai.detectRange = 8f;
                ai.attackRange = 2.5f;
                ai.attackDamage = 5f;
                ai.attackCooldown = 2.5f;
                ai.moveSpeed = 3f;
                ai.expReward = 60;         // 默认 50，略调高以加快升级
                ai.spiritStoneReward = 30; // 默认 10，灵石收入更宽裕
            }

            // ---------- 保存场景并加入 Build 列表 ----------
            Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/MainScene.unity", true)
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[BUILDER] DONE 搭建完成：场景/UI/资产/怪物均已生成");
        }

        // ================= 商城增量搭建 =================
        [MenuItem("XiuXian/搭建或更新商城")]
        public static void BuildOrUpdateShop()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainScene.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);

            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var ui = Object.FindObjectOfType<XiuXian.UI.UIManager>();
            if (ui == null)
            {
                Debug.LogError("[SHOP BUILDER] 当前场景没有 UIManager，请先执行一键搭建项目");
                return;
            }

            var gm = Object.FindObjectOfType<GameManager>();
            if (gm == null)
            {
                var gmGO = new GameObject("GameManager");
                gm = gmGO.AddComponent<GameManager>();
            }

            var allItems = LoadAllItemAssets();
            gm.itemDatabase = allItems;
            BuildShop(allItems);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SHOP BUILDER] DONE 商城已搭建或更新，主角、怪物及其他面板未重建");
        }

        // ================= 任务系统增量搭建 =================
        [MenuItem("XiuXian/搭建或更新任务系统")]
        public static void BuildOrUpdateQuests()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainScene.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);

            // 已有则不重复创建（面板由 QuestSystem 运行时自行生成）
            var existing = Object.FindObjectOfType<XiuXian.Quest.QuestSystem>();
            if (existing != null)
            {
                Debug.Log("[QUEST BUILDER] 任务系统已存在，无需重复搭建");
                return;
            }

            var questGO = new GameObject("QuestSystem");
            questGO.AddComponent<XiuXian.Quest.QuestSystem>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QUEST BUILDER] DONE 任务系统已搭建：运行后按 J 打开任务面板");
        }

        // ================= 副本系统增量搭建 =================
        [MenuItem("XiuXian/搭建或更新副本系统")]
        public static void BuildOrUpdateDungeons()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainScene.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);

            var existing = Object.FindObjectOfType<XiuXian.Dungeon.DungeonSystem>();
            if (existing != null)
            {
                Debug.Log("[DUNGEON BUILDER] 副本系统已存在，无需重复搭建");
                return;
            }

            var dungeonGO = new GameObject("DungeonSystem");
            dungeonGO.AddComponent<XiuXian.Dungeon.DungeonSystem>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DUNGEON BUILDER] DONE 副本系统已搭建：主世界秘境入口生效，靠近按 G");
        }

        // ================= 炼制（炼丹/炼器）系统增量搭建 =================
        [MenuItem("XiuXian/搭建或更新炼制系统")]
        public static void BuildOrUpdateCraft()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainScene.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);

            var existing = Object.FindObjectOfType<XiuXian.Craft.CraftSystem>();
            if (existing != null)
            {
                Debug.Log("[CRAFT BUILDER] 炼制系统已存在，无需重复搭建");
                return;
            }

            var craftGO = new GameObject("CraftSystem");
            craftGO.AddComponent<XiuXian.Craft.CraftSystem>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CRAFT BUILDER] DONE 炼制系统已搭建：丹炉/器台已生成，走近按 T 炼制");
        }

        // ================= 多地图增量搭建 =================
        [MenuItem("XiuXian/搭建或更新多地图")]
        public static void BuildOrUpdateSubMaps()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainScene.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);

            // 幂等：已有则只重建远处子图场景（BuildAllMaps 内部判重），不重复挂组件
            var sys = Object.FindObjectOfType<XiuXian.World.SubMapSystem>();
            if (sys == null)
            {
                var go = new GameObject("SubMapSystem");
                go.AddComponent<XiuXian.World.SubMapSystem>();
            }
            XiuXian.World.SubMapSystem.BuildAllMaps();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SUBMAP BUILDER] DONE 多地图已搭建：村口两座传送阵(按R)，寒潭冰谷/熔岩地穴已铺场");
        }

        // ================= 战斗增强增量搭建（技能栏文本 + 怪物掉落） =================
        [MenuItem("XiuXian/搭建或更新战斗增强")]
        public static void BuildOrUpdateCombatEnhance()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainScene.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);

            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // ---- 1) 给现有技能栏槽位补建 名称/消耗 文本，并绑定到 UIManager ----
            var ui = Object.FindObjectOfType<XiuXian.UI.UIManager>();
            if (ui == null)
            {
                Debug.LogError("[COMBAT BUILDER] 当前场景没有 UIManager，请先执行一键搭建项目");
                return;
            }
            if (ui.skillNameTexts == null || ui.skillNameTexts.Length != 6 || ui.skillNameTexts[0] == null)
            {
                var names = new Text[6];
                var costs = new Text[6];
                for (int i = 0; i < 6; i++)
                {
                    var slotT = ui.skillIcons[i] != null ? ui.skillIcons[i].transform : GameObject.Find("SkillSlot_" + (i + 1))?.transform;
                    if (slotT == null) continue;

                    var nGO = new GameObject("SkillName", typeof(RectTransform));
                    nGO.transform.SetParent(slotT, false);
                    var nrt = nGO.GetComponent<RectTransform>();
                    nrt.anchorMin = Vector2.zero; nrt.anchorMax = Vector2.one;
                    nrt.offsetMin = new Vector2(1f, 10f); nrt.offsetMax = new Vector2(-1f, -1f);
                    var nt = nGO.AddComponent<Text>();
                    nt.font = uiFont; nt.fontSize = 13;
                    nt.alignment = TextAnchor.MiddleCenter;
                    nt.color = Color.white; nt.raycastTarget = false;
                    names[i] = nt;

                    var cGO = new GameObject("SkillCost", typeof(RectTransform));
                    cGO.transform.SetParent(slotT, false);
                    var crt = cGO.GetComponent<RectTransform>();
                    crt.anchorMin = new Vector2(0f, 0f); crt.anchorMax = new Vector2(1f, 0f);
                    crt.pivot = new Vector2(0.5f, 1f);
                    crt.anchoredPosition = new Vector2(0f, -2f);
                    crt.sizeDelta = new Vector2(0f, 14f);
                    var ct = cGO.AddComponent<Text>();
                    ct.font = uiFont; ct.fontSize = 11;
                    ct.alignment = TextAnchor.MiddleCenter;
                    ct.color = new Color(0.7f, 0.85f, 1f); ct.raycastTarget = false;
                    costs[i] = ct;
                }
                ui.skillNameTexts = names;
                ui.skillCostTexts = costs;
                EditorUtility.SetDirty(ui);
            }

            // ---- 2) 给主角预制体上的 SkillManager 补齐 6 个技能 ----
            var playerPrefabPath = "Assets/Prefabs/Player.prefab";
            var playerRoot = PrefabUtility.LoadPrefabContents(playerPrefabPath);
            if (playerRoot != null)
            {
                var sm = playerRoot.GetComponent<XiuXian.Character.SkillManager>();
                if (sm != null)
                {
                    var skills = new List<SkillData>();
                    foreach (var guid in AssetDatabase.FindAssets("t:SkillData", new[] { "Assets/Data/Skills" }))
                        skills.Add(AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(guid)));
                    if (sm.equippedSkills == null || sm.equippedSkills.Length != 6)
                    {
                        var arr = new SkillData[6];
                        for (int i = 0; i < skills.Count && i < 6; i++) arr[i] = skills[i];
                        sm.equippedSkills = arr;
                    }
                    else for (int i = 0; i < skills.Count && i < 6; i++)
                            if (sm.equippedSkills[i] == null) sm.equippedSkills[i] = skills[i];
                    EditorUtility.SetDirty(sm);
                }
                PrefabUtility.SaveAsPrefabAsset(playerRoot, playerPrefabPath);
                PrefabUtility.UnloadPrefabContents(playerRoot);
            }

            // ---- 3) 给场景里每只怪配掉落表 ----
            int dropCount = 0;
            foreach (var ai in Object.FindObjectsOfType<XiuXian.Character.MonsterAI>())
            {
                bool isBoss = ai.transform.localScale.x >= 1.5f || ai.name.Contains("王");
                if (isBoss)
                {
                    ai.drops = new[]
                    {
                        Drop("破境丹", 0.5f, 1, 1),
                        Drop("悟道丹", 0.35f, 1, 1),
                        Drop("青锋剑", 0.3f, 1, 1),
                        Drop("青铜盔", 0.3f, 1, 1),
                        Drop("聚灵丹", 0.6f, 1, 2),
                    };
                }
                else
                {
                    ai.drops = new[]
                    {
                        Drop("回血丹", 0.35f, 1, 2),
                        Drop("回灵丹", 0.25f, 1, 2),
                        Drop("铁剑", 0.12f, 1, 1),
                        Drop("布衣", 0.1f, 1, 1),
                        Drop("灵石", 0.3f, 2, 5),
                    };
                }
                EditorUtility.SetDirty(ai);
                dropCount++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[COMBAT BUILDER] DONE 战斗增强完成：技能栏文本+怪物掉落（{dropCount} 只怪已配表）。物品图标为空属正常，掉率与物品名可在 Inspector 调整。");
        }

        private static XiuXian.Character.MonsterAI.DropEntry Drop(string itemName, float chance, int min, int max)
        {
            var d = new XiuXian.Character.MonsterAI.DropEntry();
            d.itemName = itemName; d.chance = chance; d.minCount = min; d.maxCount = max;
            return d;
        }

        // ================= 野外区域与任务NPC增量搭建 =================
        [MenuItem("XiuXian/搭建或更新野外区域")]
        public static void BuildOrUpdateWildAreas()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/MainScene.unity")
                scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);

            // 幂等：先清掉旧的野外节点，再整体重建
            foreach (var rootName in new[] { "Wild_WolfDen", "Wild_OreMine", "NPC_Elder" })
            {
                var old = GameObject.Find(rootName);
                if (old != null) Object.DestroyImmediate(old);
            }

            // ---------- 村西·幽暗森林（妖狼，任务：妖狼作乱） ----------
            BuildAreaMarker("Wild_WolfDen", new Vector3(-32f, 0f, 18f), "幽暗森林",
                new Color(0.18f, 0.32f, 0.22f), "妖狼巢穴，当心");
            for (int i = 0; i < 6; i++)
            {
                BuildMonster("妖狼",
                    new Vector3(-32f + Random.Range(-6f, 6f), 1f, 18f + Random.Range(-6f, 6f)),
                    0.8f, new Color(0.35f, 0.38f, 0.45f),
                    level: 5, hp: 90f, atk: 14f, def: 3f, spd: 4.2f,
                    exp: 110, stone: 55, cult: 60,
                    drops: new[]
                    {
                        Drop("回血丹", 0.3f, 1, 1),
                        Drop("灵石", 0.35f, 2, 6),
                        Drop("布衣", 0.12f, 1, 1),
                    });
            }

            // ---------- 村东·赤炎矿洞（岩傀，任务：矿道异变 / 名动一方） ----------
            BuildAreaMarker("Wild_OreMine", new Vector3(30f, 0f, -22f), "赤炎矿洞",
                new Color(0.45f, 0.25f, 0.16f), "矿石异化的傀儡");
            for (int i = 0; i < 6; i++)
            {
                BuildMonster("岩傀",
                    new Vector3(30f + Random.Range(-6f, 6f), 1.1f, -22f + Random.Range(-6f, 6f)),
                    1.05f, new Color(0.55f, 0.42f, 0.3f),
                    level: 8, hp: 170f, atk: 22f, def: 9f, spd: 2.6f,
                    exp: 210, stone: 110, cult: 120,
                    drops: new[]
                    {
                        Drop("聚灵丹", 0.25f, 1, 1),
                        Drop("灵玉坠", 0.1f, 1, 1),
                        Drop("灵石", 0.4f, 4, 9),
                        Drop("青铜盔", 0.08f, 1, 1),
                    });
            }

            // ---------- 村口·云游长老（任务接取/交付，Q 键） ----------
            var elder = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            elder.name = "NPC_Elder";
            elder.transform.position = new Vector3(4f, 1.2f, 6f);
            elder.transform.localScale = new Vector3(0.95f, 1.1f, 0.95f);
            var elderMat = new Material(Shader.Find("Standard"));
            elderMat.color = new Color(0.85f, 0.72f, 0.35f);
            elderMat.EnableKeyword("_EMISSION");
            elderMat.SetColor("_EmissionColor", new Color(0.25f, 0.18f, 0.05f));
            elder.GetComponent<Renderer>().sharedMaterial = elderMat;

            var eName = new GameObject("ElderName");
            eName.transform.SetParent(elder.transform, false);
            eName.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            eName.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var ent = eName.AddComponent<TextMesh>();
            ent.text = "云游长老";
            ent.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ent.fontSize = 46; ent.characterSize = 0.09f;
            ent.anchor = TextAnchor.MiddleCenter; ent.alignment = TextAlignment.Center;
            ent.color = new Color(1f, 0.9f, 0.6f);

            var elderAi = elder.AddComponent<XiuXian.Npc.ElderNPC>();
            elderAi.interactRange = 7f;
            elderAi.questIds = new[]
            {
                "q_side_wolf", "q_side_golem",
                "q_main_1", "q_main_2", "q_main_3", "q_main_4",
            };

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainScene.unity");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WILD BUILDER] DONE 野外区域已生成：幽暗森林(妖狼x6)、赤炎矿洞(岩傀x6)、云游长老(按Q接任务)");
        }

        /// <summary>区域地标：发光石柱 + 悬浮名称（石柱无碰撞，不阻挡移动）。</summary>
        private static GameObject BuildAreaMarker(string rootName, Vector3 pos, string title, Color color, string sub)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = rootName;
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1.4f, 0.5f, 1.4f);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 0.35f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            var nameGO = new GameObject("AreaName");
            nameGO.transform.SetParent(go.transform, false);
            nameGO.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            nameGO.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var tm = nameGO.AddComponent<TextMesh>();
            tm.text = title + "\n" + sub;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 44; tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.95f, 0.8f);
            return go;
        }

        /// <summary>按参数生成一只带掉落表的怪。</summary>
        private static void BuildMonster(string monName, Vector3 pos, float scale, Color matColor,
            int level, float hp, float atk, float def, float spd,
            long exp, long stone, long cult, XiuXian.Character.MonsterAI.DropEntry[] drops)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            m.name = monName;
            m.tag = "Monster";
            m.transform.position = pos;
            m.transform.localScale = new Vector3(scale, scale, scale);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = matColor;
            m.GetComponent<Renderer>().sharedMaterial = mat;

            var mrb = m.AddComponent<Rigidbody>();
            mrb.mass = 1f;
            var mstats = m.AddComponent<XiuXian.Character.CharacterStats>();
            mstats.profile = new CharacterProfile
            {
                characterName = monName,
                level = level,
                maxHealth = hp, currentHealth = hp,
                maxMana = 0f, currentMana = 0f,
                attack = atk, defense = def, speed = spd
            };
            var ai = m.AddComponent<XiuXian.Character.MonsterAI>();
            ai.patrolRadius = 7f;
            ai.detectRange = 9f;
            ai.attackRange = 2.6f;
            ai.attackDamage = atk;
            ai.attackCooldown = 2.2f;
            ai.moveSpeed = spd;
            ai.expReward = exp;
            ai.spiritStoneReward = stone;
            ai.cultivationReward = cult;
            ai.drops = drops;
        }

        private static List<ItemData> LoadAllItemAssets()
        {
            var result = new List<ItemData>();
            foreach (var guid in AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/Data/Items" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (item != null && !result.Contains(item)) result.Add(item);
            }
            return result;
        }

        // ================= UI =================
        private static void BuildUI(List<CultivationRealmData> realms, List<EquipmentData> equips, List<ItemData> items)
        {
            var canvasGO = new GameObject("Canvas");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            canvasGO.AddComponent<GraphicRaycaster>();

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();

            var ui = canvasGO.AddComponent<XiuXian.UI.UIManager>();

            // HUD 左上角
            ui.healthBar = CreateBar(canvasGO.transform, "HealthBar", new Vector2(20f, -20f), Color.red);
            ui.manaBar = CreateBar(canvasGO.transform, "ManaBar", new Vector2(20f, -46f), new Color(0.2f, 0.45f, 1f));
            ui.expBar = CreateBar(canvasGO.transform, "ExpBar", new Vector2(20f, -72f), Color.yellow);
            ui.cultivationBar = CreateBar(canvasGO.transform, "CultivationBar", new Vector2(20f, -98f), new Color(0.6f, 0.2f, 1f));

            ui.levelText = CreateText(canvasGO.transform, "LevelText", "Lv.1", new Vector2(300f, -20f), 18);
            ui.realmText = CreateText(canvasGO.transform, "RealmText", "凡人", new Vector2(300f, -44f), 18);
            ui.classNameText = CreateText(canvasGO.transform, "ClassNameText", "剑修", new Vector2(300f, -68f), 16);
            ui.spiritStoneText = CreateText(canvasGO.transform, "SpiritStoneText", "灵石:0", new Vector2(300f, -92f), 16);
            ui.goldText = CreateText(canvasGO.transform, "GoldText", "金币:0", new Vector2(420f, -92f), 16);
            ui.cultivationRateText = CreateText(canvasGO.transform, "CultivationRateText", "", new Vector2(20f, -124f), 16);

            // 打坐指示器
            var med = CreateText(canvasGO.transform, "MeditationIndicator", "正在打坐修炼...", new Vector2(640f, -120f), 24);
            med.alignment = TextAnchor.MiddleCenter;
            ui.meditationIndicator = med.gameObject;
            ui.meditationIndicator.SetActive(false);

            // 通知
            var noti = CreateText(canvasGO.transform, "NotificationText", "", new Vector2(640f, -200f), 26);
            noti.alignment = TextAnchor.MiddleCenter;
            ui.notificationText = noti;
            noti.gameObject.SetActive(false);

            // 底部技能栏 6 格
            var icons = new Image[6];
            var overlays = new Image[6];
            var nameTexts = new Text[6];
            var costTexts = new Text[6];
            for (int i = 0; i < 6; i++)
            {
                var slot = new GameObject("SkillSlot_" + (i + 1), typeof(RectTransform));
                slot.transform.SetParent(canvasGO.transform, false);
                var srt = slot.GetComponent<RectTransform>();
                srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0f);
                srt.anchoredPosition = new Vector2(-130f + i * 52f, 40f);
                srt.sizeDelta = new Vector2(48f, 48f);
                var bg = slot.AddComponent<Image>();
                bg.color = new Color(0.15f, 0.15f, 0.2f, 0.9f);
                icons[i] = bg;

                var ovGO = new GameObject("Cooldown", typeof(RectTransform));
                ovGO.transform.SetParent(slot.transform, false);
                var ort = ovGO.GetComponent<RectTransform>();
                ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one; ort.offsetMin = ort.offsetMax = Vector2.zero;
                var ov = ovGO.AddComponent<Image>();
                ov.color = new Color(0f, 0f, 0f, 0.6f);
                ov.type = Image.Type.Filled;
                ov.fillMethod = Image.FillMethod.Vertical;
                ov.fillAmount = 0f;
                overlays[i] = ov;
                ovGO.SetActive(false);

                // 键位角标（左上小字 1-6）
                var keyT = CreateText(slot.transform, "KeyHint", (i + 1).ToString(), new Vector2(2f, -1f), 12);
                keyT.raycastTarget = false;

                // 槽位中央：技能名（运行时由 UIManager 填充）
                var nGO = new GameObject("SkillName", typeof(RectTransform));
                nGO.transform.SetParent(slot.transform, false);
                var nrt = nGO.GetComponent<RectTransform>();
                nrt.anchorMin = Vector2.zero; nrt.anchorMax = Vector2.one;
                nrt.offsetMin = new Vector2(1f, 10f); nrt.offsetMax = new Vector2(-1f, -1f);
                var nt = nGO.AddComponent<Text>();
                nt.font = uiFont;
                nt.fontSize = 13;
                nt.alignment = TextAnchor.MiddleCenter;
                nt.color = Color.white;
                nt.raycastTarget = false;
                nameTexts[i] = nt;

                // 槽位下方：耗蓝 / 冷却秒数（运行时由 UIManager 填充）
                var cGO = new GameObject("SkillCost", typeof(RectTransform));
                cGO.transform.SetParent(slot.transform, false);
                var crt = cGO.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0f, 0f); crt.anchorMax = new Vector2(1f, 0f);
                crt.pivot = new Vector2(0.5f, 1f);
                crt.anchoredPosition = new Vector2(0f, -2f);
                crt.sizeDelta = new Vector2(0f, 14f);
                var ct = cGO.AddComponent<Text>();
                ct.font = uiFont;
                ct.fontSize = 11;
                ct.alignment = TextAnchor.MiddleCenter;
                ct.color = new Color(0.7f, 0.85f, 1f);
                ct.raycastTarget = false;
                costTexts[i] = ct;
            }
            ui.skillIcons = icons;
            ui.skillCooldownOverlays = overlays;
            ui.skillNameTexts = nameTexts;
            ui.skillCostTexts = costTexts;

            // 四个面板（B/C/E/K 开关）
            ui.inventoryPanel = CreatePanel(canvasGO.transform, "InventoryPanel", "背包 (B) — 点击条目即可使用");
            ui.cultivationPanel = CreatePanel(canvasGO.transform, "CultivationPanel", "修炼 (C) — 境界配置:" + realms.Count + " 项");
            ui.equipmentPanel = CreatePanel(canvasGO.transform, "EquipmentPanel", "装备 (E) — 点击已穿戴条目可卸下");
            ui.skillPanel = CreatePanel(canvasGO.transform, "SkillPanel", "技能 (K)");

            // 背包物品列表容器（条目在运行时由 UIManager 生成）
            ui.inventoryContent = CreateListContent(ui.inventoryPanel.transform, "InventoryContent");
            // 装备槽位列表容器（条目在运行时由 UIManager 生成）
            ui.equipmentContent = CreateListContent(ui.equipmentPanel.transform, "EquipmentContent");
        }

        private static void BuildShop(List<ItemData> allItems)
        {
            var ui = Object.FindObjectOfType<XiuXian.UI.UIManager>();
            if (ui == null)
            {
                Debug.LogError("[SHOP BUILDER] 找不到 UIManager，商城面板未生成");
                return;
            }

            // Always rebuild the shop panel so the beautified layout replaces any old one
            if (ui.shopPanel != null)
            {
                Object.DestroyImmediate(ui.shopPanel);
                ui.shopPanel = null;
            }
            BuildShopPanel(ui);

            var merchant = GameObject.Find("Merchant_WanBaoLou");
            bool created = merchant == null;
            if (created)
            {
                merchant = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                merchant.name = "Merchant_WanBaoLou";
                merchant.transform.position = new Vector3(-4f, 1f, 2f);
                merchant.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
                var merchantMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Merchant.mat");
                if (merchantMat == null)
                    merchantMat = MakeMat("Merchant", new Color(0.85f, 0.58f, 0.16f));
                merchant.GetComponent<Renderer>().sharedMaterial = merchantMat;
            }

            var shop = merchant.GetComponent<ShopSystem>();
            if (shop == null) shop = merchant.AddComponent<ShopSystem>();
            shop.shopName = "万宝楼";
            shop.stock.Clear();
            foreach (var item in allItems)
            {
                if (item == null) continue;
                if (item.itemType != ItemType.Consumable && item.itemType != ItemType.Equipment) continue;
                shop.stock.Add(new ShopEntry
                {
                    item = item,
                    currency = item.itemType == ItemType.Consumable && item.buyPrice >= 800
                        ? CurrencyType.SpiritStone
                        : CurrencyType.Gold
                });
            }

            var npc = merchant.GetComponent<MerchantNPC>();
            if (npc == null) npc = merchant.AddComponent<MerchantNPC>();
            npc.shop = shop;
            npc.interactRange = 6f;

            var prompt = merchant.transform.Find("MerchantPrompt");
            if (prompt == null)
            {
                var promptGO = new GameObject("MerchantPrompt");
                promptGO.transform.SetParent(merchant.transform, false);
                promptGO.transform.localPosition = new Vector3(0f, 2.6f, 0f);
                promptGO.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
                prompt = promptGO.transform;
            }
            var text = prompt.GetComponent<TextMesh>();
            if (text == null) text = prompt.gameObject.AddComponent<TextMesh>();
            text.text = "万宝楼商人\n[F] 交易";
            text.font = uiFont;
            text.fontSize = 48;
            text.characterSize = 0.08f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(1f, 0.88f, 0.45f);
            var promptRenderer = prompt.GetComponent<MeshRenderer>();
            if (promptRenderer != null) promptRenderer.sharedMaterial = uiFont.material;

            Debug.Log($"[SHOP BUILDER] 商人={(created ? "新建" : "更新")}，商品 {shop.stock.Count} 件");
        }

        private static void BuildShopPanel(XiuXian.UI.UIManager ui)
        {
            var panel = new GameObject("ShopPanel", typeof(RectTransform));
            panel.transform.SetParent(ui.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(960f, 600f);
            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0.72f, 0.58f, 0.28f, 1f);

            var innerGO = new GameObject("Inner", typeof(RectTransform));
            innerGO.transform.SetParent(panel.transform, false);
            var innerRt = innerGO.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(3f, 3f);
            innerRt.offsetMax = new Vector2(-3f, -3f);
            var innerImg = innerGO.AddComponent<Image>();
            innerImg.color = new Color(0.043f, 0.051f, 0.067f, 0.985f);
            innerImg.raycastTarget = false;

            // ---- 标题栏 ----
            var headerGO = new GameObject("Header", typeof(RectTransform));
            headerGO.transform.SetParent(panel.transform, false);
            var headerRt = headerGO.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.offsetMin = new Vector2(10f, -64f);
            headerRt.offsetMax = new Vector2(-10f, -10f);
            var headerImg = headerGO.AddComponent<Image>();
            headerImg.color = new Color(0.086f, 0.071f, 0.043f, 1f);
            headerImg.raycastTarget = false;

            ui.shopTitleText = CreateText(headerGO.transform, "ShopTitle", "万宝楼", new Vector2(0f, 0f), 26);
            ui.shopTitleText.fontStyle = FontStyle.Bold;
            ui.shopTitleText.color = new Color(1f, 0.87f, 0.5f);
            ui.shopTitleText.alignment = TextAnchor.MiddleCenter;
            var titleRt = ui.shopTitleText.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.offsetMin = new Vector2(110f, -46f);
            titleRt.offsetMax = new Vector2(-110f, -12f);

            var headerLine = new GameObject("HeaderLine", typeof(RectTransform));
            headerLine.transform.SetParent(panel.transform, false);
            var lineRt = headerLine.GetComponent<RectTransform>();
            lineRt.anchorMin = new Vector2(0f, 1f);
            lineRt.anchorMax = new Vector2(1f, 1f);
            lineRt.pivot = new Vector2(0.5f, 1f);
            lineRt.offsetMin = new Vector2(10f, -66f);
            lineRt.offsetMax = new Vector2(-10f, -64f);
            var lineImg = headerLine.AddComponent<Image>();
            lineImg.color = new Color(0.85f, 0.72f, 0.35f, 0.8f);
            lineImg.raycastTarget = false;

            // ---- 提示与列标题 ----
            var hint = CreateText(panel.transform, "ShopHint", "点击条目购买 / 出售 1 件 · 离开商人自动关闭", new Vector2(24f, -78f), 15);
            hint.color = new Color(0.62f, 0.66f, 0.74f);
            hint.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 22f);

            var buyHeader = CreateText(panel.transform, "BuyHeader", "◆ 购买商品", new Vector2(24f, -104f), 19);
            buyHeader.fontStyle = FontStyle.Bold;
            buyHeader.color = new Color(1f, 0.85f, 0.45f);
            buyHeader.GetComponent<RectTransform>().sizeDelta = new Vector2(440f, 26f);
            var sellHeader = CreateText(panel.transform, "SellHeader", "◆ 出售背包物品", new Vector2(484f, -104f), 19);
            sellHeader.fontStyle = FontStyle.Bold;
            sellHeader.color = new Color(0.6f, 1f, 0.65f);
            sellHeader.GetComponent<RectTransform>().sizeDelta = new Vector2(440f, 26f);

            // ---- 买卖双列表 ----
            ui.shopBuyContent = CreateShopList(panel.transform, "ShopBuyList", new Vector2(20f, -134f), new Vector2(440f, 450f));
            ui.shopSellContent = CreateShopList(panel.transform, "ShopSellList", new Vector2(480f, -134f), new Vector2(440f, 450f));

            // ---- 关闭按钮 ----
            var closeGO = new GameObject("ShopCloseButton", typeof(RectTransform));
            closeGO.transform.SetParent(panel.transform, false);
            var closeRt = closeGO.GetComponent<RectTransform>();
            closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-14f, -14f);
            closeRt.sizeDelta = new Vector2(84f, 36f);
            var closeImg = closeGO.AddComponent<Image>();
            closeImg.color = new Color(0.55f, 0.16f, 0.14f, 1f);
            var closeButton = closeGO.AddComponent<Button>();
            closeButton.targetGraphic = closeImg;
            var colors = closeButton.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            closeButton.colors = colors;
            var closeText = CreateText(closeGO.transform, "Text", "关 闭", Vector2.zero, 18);
            closeText.fontStyle = FontStyle.Bold;
            closeText.alignment = TextAnchor.MiddleCenter;
            var closeTextRt = closeText.GetComponent<RectTransform>();
            closeTextRt.anchorMin = Vector2.zero;
            closeTextRt.anchorMax = Vector2.one;
            closeTextRt.offsetMin = closeTextRt.offsetMax = Vector2.zero;
            ui.shopCloseButton = closeButton;

            ui.shopPanel = panel;
            panel.SetActive(false);
        }

        private static Transform CreateShopList(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0f, 1f);
            rootRt.anchoredPosition = pos;
            rootRt.sizeDelta = size;
            var rootImg = root.AddComponent<Image>();
            rootImg.color = new Color(0.09f, 0.10f, 0.13f, 1f);
            var scroll = root.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            var viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(root.transform, false);
            var viewportRt = viewport.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = new Vector2(4f, 4f);
            viewportRt.offsetMax = new Vector2(-4f, -4f);
            var viewportImg = viewport.AddComponent<Image>();
            viewportImg.color = new Color(1f, 1f, 1f, 0.02f);
            var mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0f, 1f);
            contentRt.offsetMin = contentRt.offsetMax = Vector2.zero;
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewportRt;
            scroll.content = contentRt;
            return content.transform;
        }

        private static Transform CreateListContent(Transform panel, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(panel, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0.86f);
            rt.offsetMin = new Vector2(16f, 16f);
            rt.offsetMax = new Vector2(-16f, 0f);

            var vg = go.AddComponent<VerticalLayoutGroup>();
            vg.spacing = 4f;
            vg.padding = new RectOffset(0, 0, 0, 0);
            vg.childAlignment = TextAnchor.UpperCenter;
            vg.childControlWidth = true;
            vg.childControlHeight = false;
            vg.childForceExpandWidth = true;
            vg.childForceExpandHeight = false;

            return go.transform;
        }

        private static GameObject CreatePanel(Transform parent, string name, string title)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(600f, 420f);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.05f, 0.05f, 0.1f, 0.85f);

            var t = CreateText(go.transform, name + "_Title", title, new Vector2(300f, -30f), 24);
            t.alignment = TextAnchor.MiddleCenter;
            var trt = t.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            // 轴心必须居中：CreateText 默认轴心 (0,1)，锚点又设在面板顶部中心，
            // 文字框会从中心向右延伸 560px，标题因此画出面板外。
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -30f);
            trt.sizeDelta = new Vector2(560f, 40f);

            go.SetActive(false);
            return go;
        }

        private static Slider CreateBar(Transform parent, string name, Vector2 pos, Color fillColor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(260f, 22f);

            var bgGO = new GameObject("Background", typeof(RectTransform));
            bgGO.transform.SetParent(go.transform, false);
            var bgRt = bgGO.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
            var bg = bgGO.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.1f, 0.1f, 0.8f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one;
            faRt.offsetMin = new Vector2(2f, 2f); faRt.offsetMax = new Vector2(-2f, -2f);

            var fillGO = new GameObject("Fill", typeof(RectTransform));
            fillGO.transform.SetParent(fillArea.transform, false);
            var fRt = fillGO.GetComponent<RectTransform>();
            // 填充块必须「零额外尺寸 + 左轴心」：Slider 只驱动锚点，
            // 若这里留任何 sizeDelta.x，填充宽度就会 = 进度 + sizeDelta，
            // 超出轨道并向左右溢出，四条看起来长短不一。
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = new Vector2(0f, 1f);
            fRt.pivot = new Vector2(0f, 0.5f);
            fRt.sizeDelta = Vector2.zero;
            var fill = fillGO.AddComponent<Image>();
            fill.color = fillColor;

            // 裁切：进度与条内文字一律只允许在固定长度内显示，
            // 文字写不下会被裁掉，条子长度绝不随之变化。
            go.AddComponent<RectMask2D>();

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fRt;
            slider.targetGraphic = fill;
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.value = 100f;
            slider.interactable = false;
            return slider;
        }

        private static Text CreateText(Transform parent, string name, string content, Vector2 pos, int size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(220f, size + 8f);
            var t = go.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = size;
            t.color = Color.white;
            t.text = content;
            t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        // ================= 数据资产 =================
        private static void EnsureFolders()
        {
            Directory.CreateDirectory("Assets/Data/Equipments");
            Directory.CreateDirectory("Assets/Data/Items");
            Directory.CreateDirectory("Assets/Data/Realms");
            Directory.CreateDirectory("Assets/Data/Skills");
            Directory.CreateDirectory("Assets/Materials");
            AssetDatabase.Refresh();
        }

        private static bool IsStartingEquip(string equipmentName)
        {
            // 与主角初始穿戴保持一致：青锋剑 / 道袍 / 布鞋 / 灵玉坠
            return equipmentName == "青锋剑" || equipmentName == "道袍" || equipmentName == "布鞋" || equipmentName == "灵玉坠";
        }

        private static EquipmentData FindEquip(List<EquipmentData> all, string name)
        {
            foreach (var e in all) if (e.equipmentName == name) return e;
            Debug.LogWarning("[BUILDER] 找不到装备: " + name);
            return null;
        }

        private static ItemData FindItem(List<ItemData> all, string name)
        {
            foreach (var i in all) if (i.itemName == name) return i;
            Debug.LogWarning("[BUILDER] 找不到物品: " + name);
            return null;
        }

        private static Material MakeMat(string name, Color c)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c;
            AssetDatabase.CreateAsset(m, "Assets/Materials/" + name + ".mat");
            return m;
        }

        private static List<CultivationRealmData> CreateRealmAssets()
        {
            var list = new List<CultivationRealmData>();
            // (境界, 名称, 突破【进】该境界所需修为, 成功率, 是否渡劫, 攻/血/蓝/防/修炼速度加成, 小阶段修为倍率)
            // 前松后紧：炼气~筑基轻松，结丹开始门槛陡增、成功率递减
            var defs = new object[][]
            {
                new object[]{ CultivationRealm.Mortal,         "凡人",      0L,       1.00f, false, 0f,     0f,      0f,     0f,  0f,  100L },
                new object[]{ CultivationRealm.QiRefining,     "炼气期",    500L,     0.95f, false, 10f,    60f,     30f,    2f,  0.2f, 100L },
                new object[]{ CultivationRealm.Foundation,     "筑基期",    2000L,    0.85f, false, 30f,    180f,    90f,    6f,  0.4f, 300L },
                new object[]{ CultivationRealm.CoreFormation,  "结丹期",    6000L,    0.70f, true,  80f,    450f,    220f,   15f, 0.6f, 800L },
                new object[]{ CultivationRealm.NascentSoul,    "元婴期",    15000L,   0.55f, true,  180f,   1000f,   500f,   35f, 0.8f, 2000L },
                new object[]{ CultivationRealm.SpiritSevering, "化神期",    35000L,   0.45f, true,  400f,   2200f,   1100f,  70f, 1.0f, 5000L },
                new object[]{ CultivationRealm.VoidRefining,   "炼虚期",    80000L,   0.35f, true,  900f,   5000f,   2400f,  150f,1.3f, 12000L },
                new object[]{ CultivationRealm.BodyIntegration,"合体期",    160000L,  0.28f, true,  2000f,  11000f,  5200f,  300f,1.6f, 25000L },
                new object[]{ CultivationRealm.Mahayana,       "大乘期",    300000L,  0.22f, true,  4500f,  25000f,  12000f, 600f,2.0f, 50000L },
                new object[]{ CultivationRealm.Tribulation,    "渡劫期",    550000L,  0.16f, true,  10000f, 60000f,  28000f, 1200f,2.5f,100000L },
                new object[]{ CultivationRealm.Immortal,       "仙人",      900000L,  0.10f, true,  25000f, 150000f, 70000f, 3000f,3.0f,200000L },
            };

            foreach (var d in defs)
            {
                var data = ScriptableObject.CreateInstance<CultivationRealmData>();
                data.realm = (CultivationRealm)d[0];
                data.realmName = (string)d[1];
                data.description = data.realm.GetDescription();
                data.requiredCultivationPoints = (long)d[2];
                data.baseBreakthroughChance = (float)d[3];
                data.requiresTribulation = (bool)d[4];
                data.realmBonus = new AttributeBonus
                {
                    attack = (float)d[5],
                    maxHealth = (float)d[6],
                    maxMana = (float)d[7],
                    defense = (float)d[8],
                    cultivationSpeed = (float)d[9]
                };
                data.stageExpMultiplier = (long)d[10];
                AssetDatabase.CreateAsset(data, "Assets/Data/Realms/" + (string)d[1] + ".asset");
                list.Add(data);
            }
            return list;
        }

        private static List<EquipmentData> CreateEquipmentAssets(out List<ItemData> equipItems)
        {
            var list = new List<EquipmentData>();
            equipItems = new List<ItemData>();
            // (名称, 槽位, 品质, 攻, 防, 血, 蓝, 速度, 暴击率, 售价)
            var defs = new object[][]
            {
                new object[]{ "铁剑",   EquipmentSlot.Weapon,   EquipmentRarity.Common,   8f,  0f, 0f,   0f,  0f,   0f,   10 },
                new object[]{ "青锋剑", EquipmentSlot.Weapon,   EquipmentRarity.Uncommon, 22f, 0f, 0f,   0f,  1f,   0.05f, 60 },
                new object[]{ "布衣",   EquipmentSlot.Armor,    EquipmentRarity.Common,   0f,  5f, 40f,  0f,  0f,   0f,   8 },
                new object[]{ "道袍",   EquipmentSlot.Armor,    EquipmentRarity.Uncommon, 0f,  14f, 100f, 60f, 0f,   0f,   80 },
                new object[]{ "布鞋",   EquipmentSlot.Boots,    EquipmentRarity.Common,   0f,  0f, 0f,   0f,  1.5f, 0f,   5 },
                new object[]{ "灵玉坠", EquipmentSlot.Necklace, EquipmentRarity.Rare,     5f,  0f, 60f,  60f, 0f,   0.08f, 200 },
                new object[]{ "纳戒",   EquipmentSlot.Ring,     EquipmentRarity.Uncommon, 0f,  0f, 0f,   40f, 0f,   0f,   120 },
                new object[]{ "青铜盔", EquipmentSlot.Helmet,   EquipmentRarity.Common,   0f,  6f, 30f,  0f,  0f,   0f,   25 },
            };

            foreach (var d in defs)
            {
                var eq = ScriptableObject.CreateInstance<EquipmentData>();
                eq.equipmentName = (string)d[0];
                eq.description = "一件" + eq.equipmentName;
                eq.slot = (EquipmentSlot)d[1];
                eq.rarity = (EquipmentRarity)d[2];
                eq.baseBonus = new AttributeBonus
                {
                    attack = (float)d[3], defense = (float)d[4], maxHealth = (float)d[5],
                    maxMana = (float)d[6], speed = (float)d[7], critRate = (float)d[8]
                };
                eq.sellPrice = (int)d[9];
                AssetDatabase.CreateAsset(eq, "Assets/Data/Equipments/" + (string)d[0] + ".asset");
                list.Add(eq);

                // 装备物品：与装备模板同名，放进背包可点击穿戴（装备不堆叠）
                var eItem = ScriptableObject.CreateInstance<ItemData>();
                eItem.itemName = (string)d[0];
                eItem.description = "一件" + eq.GetSlotName();
                eItem.itemType = ItemType.Equipment;
                eItem.maxStack = 1;
                eItem.linkedEquipment = eq;
                eItem.buyPrice = eq.sellPrice * XiuXian.Core.EconomyTable.Int("price_buy_from_sell_mul", 4);
                eItem.sellPrice = eq.sellPrice;
                AssetDatabase.CreateAsset(eItem, "Assets/Data/Items/" + (string)d[0] + "_装备物品.asset");
                equipItems.Add(eItem); // 直接用刚创建的对象，避免 LoadAssetAtPath 拿不到或对象身份不一致
            }

            if (equipItems.Count != list.Count)
                Debug.LogWarning("[BUILDER] 装备物品数量异常: items=" + equipItems.Count + " equips=" + list.Count);
            return list;
        }

        private static List<ItemData> CreateItemAssets()
        {
            var list = new List<ItemData>();
            // (名称, 类型, 消耗类型, 恢复量, 修为增益, 突破加成, 买价)
            var defs = new object[][]
            {
                new object[]{ "回血丹",   ItemType.Consumable, ConsumableType.HealthPotion,     150f, 0L,    0f,   100 },
                new object[]{ "回灵丹",   ItemType.Consumable, ConsumableType.ManaPotion,       120f, 0L,    0f,   100 },
                new object[]{ "聚灵丹",   ItemType.Consumable, ConsumableType.CultivationPill,  0f,   800L,  0f,   300 },
                new object[]{ "悟道丹",   ItemType.Consumable, ConsumableType.CultivationPill,  0f,   5000L, 0f,   1500 },
                new object[]{ "破境丹",   ItemType.Consumable, ConsumableType.BreakthroughPill, 0f,   0L,    0.3f, 800 },
                new object[]{ "升仙丹",   ItemType.Consumable, ConsumableType.BreakthroughPill, 0f,   0L,    0.6f, 5000 },
                new object[]{ "灵石",     ItemType.Material,   ConsumableType.HealthPotion,     0f,   0L,    0f,   50 },
            };

            foreach (var d in defs)
            {
                var item = ScriptableObject.CreateInstance<ItemData>();
                item.itemName = (string)d[0];
                item.description = item.itemName;
                item.itemType = (ItemType)d[1];
                item.consumableType = (ConsumableType)d[2];
                item.restoreAmount = (float)d[3];
                item.cultivationExpGain = (long)d[4];
                item.breakthroughBonus = (float)d[5];
                item.buyPrice = (int)d[6];
                AssetDatabase.CreateAsset(item, "Assets/Data/Items/" + (string)d[0] + ".asset");
                list.Add(item);
            }
            return list;
        }

        private static List<SkillData> CreateSkillAssets()
        {
            var list = new List<SkillData>();
            // (名称, 类型, 伤害类型, 元素, 基础伤害, 倍率, 耗蓝, 冷却, 射程)
            var defs = new object[][]
            {
                new object[]{ "御剑术", SkillType.Active,   DamageType.Physical, Element.Metal, 60f,  1.5f, 20f, 6f,  8f },
                new object[]{ "火球术", SkillType.Active,   DamageType.Magical,  Element.Fire,  80f,  1.8f, 30f, 8f,  10f },
                new object[]{ "掌心雷", SkillType.Ultimate, DamageType.Magical,  Element.Lightning, 200f, 2.5f, 80f, 20f, 12f },
            };

            foreach (var d in defs)
            {
                var skill = ScriptableObject.CreateInstance<SkillData>();
                skill.skillName = (string)d[0];
                skill.description = skill.skillName;
                skill.skillType = (SkillType)d[1];
                skill.damageType = (DamageType)d[2];
                skill.element = (Element)d[3];
                skill.baseDamage = (float)d[4];
                skill.damageMultiplier = (float)d[5];
                skill.manaCost = (float)d[6];
                skill.cooldown = (float)d[7];
                skill.range = (float)d[8];
                AssetDatabase.CreateAsset(skill, "Assets/Data/Skills/" + (string)d[0] + ".asset");
                list.Add(skill);
            }
            return list;
        }

        private static string GetDescription(this CultivationRealm realm)
        {
            switch (realm)
            {
                case CultivationRealm.Mortal: return "尚未踏入修行之门的普通人";
                case CultivationRealm.QiRefining: return "引气入体，初窥门径";
                case CultivationRealm.Foundation: return "筑就道基，仙路初成";
                case CultivationRealm.CoreFormation: return "凝结金丹，寿元大增";
                case CultivationRealm.NascentSoul: return "元婴出窍，夺舍重生";
                case CultivationRealm.SpiritSevering: return "神识化形，可斩鬼神";
                case CultivationRealm.VoidRefining: return "触摸虚空法则之力";
                case CultivationRealm.BodyIntegration: return "法体合一，圆融无碍";
                case CultivationRealm.Mahayana: return "大乘圆满，只欠一步";
                case CultivationRealm.Tribulation: return "天劫加身，九死一生";
                case CultivationRealm.Immortal: return "飞升成仙，逍遥天地";
                default: return "神秘境界";
            }
        }
    }
}
