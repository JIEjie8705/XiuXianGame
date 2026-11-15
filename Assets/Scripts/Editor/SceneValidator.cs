using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;
using XiuXian.Core;
using XiuXian.Cultivation;
using XiuXian.Inventory;
using XiuXian.UI;

// 校验场景内关键引用是否绑定成功
// 命令行：-executeMethod XiuXianSetup.SceneValidator.Validate
namespace XiuXianSetup
{
    public static class SceneValidator
    {
        [MenuItem("XiuXian/校验搭建结果")]
        public static void Validate()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);
            Log("场景已打开: " + scene.path + " | 根对象数: " + scene.rootCount);

            var ground = GameObject.Find("Ground");
            Check(ground != null, "Ground 存在");
            int wallCount = 0;
            var boundsRoot = GameObject.Find("WorldBounds");
            if (boundsRoot != null) wallCount = boundsRoot.transform.childCount;
            Check(wallCount == 4, "四面隐形边界墙已生成");
            if (ground != null)
            {
                Check(ground.layer == LayerMask.NameToLayer("Ground"), "Ground 层=Ground(" + ground.layer + ")");
                Check(ground.transform.localScale.x >= 9.9f, "Ground 缩放=100x100");
            }

            var cam = Object.FindObjectOfType<XiuXian.Camera.CameraController>();
            Check(cam != null, "相机 CameraController 存在");
            if (cam != null)
                Log("    相机参数 angle=" + cam.angle + " distance=" + cam.distance + " followSpeed=" + cam.followSpeed + " target=" + (cam.target == null ? "运行时绑定" : cam.target.name));

            var gm = Object.FindObjectOfType<GameManager>();
            Check(gm != null, "GameManager 存在");
            if (gm != null) Check(gm.playerPrefab != null, "GameManager.playerPrefab 已绑定 -> " + Name(gm.playerPrefab));

            // 主角预制体上的组件（场景内主角为未激活占位，故直接检查预制体）
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            Check(prefab != null, "Player.prefab 存在");
            if (prefab != null)
            {
                var pc = prefab.GetComponent<PlayerController>();
                var st = prefab.GetComponent<CharacterStats>();
                var cv = prefab.GetComponent<CultivationSystem>();
                var inv = prefab.GetComponent<InventorySystem>();
                var sk = prefab.GetComponent<SkillManager>();
                Check(pc != null && st != null && cv != null && inv != null && sk != null, "主角 5 个组件齐全");
                Check(prefab.CompareTag("Player"), "主角 Tag=Player");
                Check(prefab.GetComponent<Rigidbody>() != null, "主角 Rigidbody 存在");
                if (pc != null)
                {
                    int gl = LayerMask.NameToLayer("Ground");
                    Check(((pc.groundLayer.value >> gl) & 1) == 1, "PlayerController.groundLayer 含 Ground 位(mask=" + pc.groundLayer.value + ")");
                }
                if (cv != null)
                {
                    Log("    realmDataArray 长度=" + (cv.realmDataArray == null ? -1 : cv.realmDataArray.Length) +
                        " | characterStats=" + Name(cv.characterStats));
                    Check(cv.realmDataArray != null && cv.realmDataArray.Length == 11, "境界配置表 11 项");
                    Check(cv.characterStats != null, "CultivationSystem.characterStats 已绑定");
                    int nulls = 0;
                    if (cv.realmDataArray != null)
                        foreach (var r in cv.realmDataArray) if (r == null) nulls++;
                    Check(nulls == 0, "境界表无空引用");
                }
                if (inv != null)
                {
                    int eq = 0;
                    foreach (var e in inv.equippedItems) if (e != null) eq++;
                    int itemsCount = 0;
                    foreach (var slot in inv.inventory) if (slot != null && slot.itemData != null) itemsCount++;
                    Log("    已装备 " + eq + " 件 | 初始物品条目 " + itemsCount + "（空格子在运行时补齐到 " + inv.maxSlots + "）");
                    int equipItemCount = 0;
                    foreach (var s in inv.inventory)
                        if (s.itemData != null && s.itemData.itemType == XiuXian.Data.ItemType.Equipment) equipItemCount++;
                    Log("    背包内装备物品 " + equipItemCount + " 件（可点击穿戴）");
                    Check(eq >= 1, "初始装备已穿戴");
                    Check(itemsCount >= 1, "背包初始物品存在");
                    Check(equipItemCount >= 1, "背包装备物品已发放");
                }
                if (sk != null)
                {
                    int n = 0;
                    foreach (var s in sk.equippedSkills) if (s != null) n++;
                    Log("    已装备技能 " + n + " 个");
                    Check(sk.equippedSkills.Length == 6, "技能槽位数=6");
                }
                if (st != null && st.profile != null)
                    Log("    主角初始: Lv." + st.profile.level + " " + st.profile.GetClassName() + " 血" + st.profile.maxHealth + " 攻" + st.profile.attack);
            }

            var ui = Object.FindObjectOfType<UIManager>();
            Check(ui != null, "UIManager 存在(Canvas 上)");
            if (ui != null)
            {
                Check(ui.healthBar != null && ui.healthBar.GetComponent<Slider>() != null, "血条 Slider 已绑定");
                Check(ui.manaBar != null, "蓝条 Slider 已绑定");
                Check(ui.expBar != null && ui.cultivationBar != null, "经验/修为条已绑定");
                Check(ui.levelText != null && ui.realmText != null, "等级/境界文字已绑定");
                Check(ui.notificationText != null, "通知文字已绑定");
                Check(ui.inventoryPanel != null && ui.cultivationPanel != null && ui.equipmentPanel != null && ui.skillPanel != null, "4 个面板已绑定");
                Check(ui.inventoryContent != null, "背包列表容器已绑定");
                Check(ui.equipmentContent != null, "装备列表容器已绑定");
                int icons = 0; foreach (var i in ui.skillIcons) if (i != null) icons++;
                Check(icons == 6, "技能栏 6 格已绑定");
            }

            int monsters = 0;
            foreach (var go in Object.FindObjectsByType<MonsterAI>(FindObjectsSortMode.None))
            {
                monsters++;
                if (go.GetComponent<CharacterStats>() == null) Check(false, "怪物缺少 CharacterStats: " + go.name);
                if (go.GetComponent<Rigidbody>() == null) Check(false, "怪物缺少 Rigidbody: " + go.name);
            }
            Check(monsters == 3, "测试怪物 3 只（含 CharacterStats + Rigidbody + MonsterAI）");

            Log("装备资产数=" + AssetDatabase.FindAssets("t:EquipmentData", new[] { "Assets/Data" }).Length +
                " 物品资产数=" + AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/Data" }).Length +
                " 境界资产数=" + AssetDatabase.FindAssets("t:CultivationRealmData", new[] { "Assets/Data" }).Length +
                " 技能资产数=" + AssetDatabase.FindAssets("t:SkillData", new[] { "Assets/Data" }).Length);

            Log(failCount == 0 ? "[VALIDATE] PASS 全部校验通过" : "[VALIDATE] FAIL 未通过项 " + failCount);
        }

        private static int failCount;

        private static string Check(bool ok, string label)
        {
            if (!ok) failCount++;
            Log((ok ? "  [OK]   " : "  [FAIL] ") + label);
            return label;
        }

        private static string Name(Object o) { return o == null ? "null" : o.name; }

        private static void Log(string msg) { Debug.Log("[VALIDATE] " + msg); }
    }
}
