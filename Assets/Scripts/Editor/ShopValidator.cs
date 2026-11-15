using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;
using XiuXian.Core;
using XiuXian.Data;
using XiuXian.Inventory;
using XiuXian.Shop;
using XiuXian.UI;

// 商城场景、交易边界与真实文件存读档校验
// 菜单：XiuXian → 校验商城；命令行：-executeMethod XiuXianSetup.ShopValidator.Validate
namespace XiuXianSetup
{
    public static class ShopValidator
    {
        private static int failCount;

        [MenuItem("XiuXian/校验商城")]
        public static void Validate()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[SHOP VALIDATE] 校验商城需在退出运行（Play）模式后进行，当前处于运行模式，已跳过。");
                return;
            }
            failCount = 0;
            EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);
            ValidateSceneReferences();
            ValidateTransactions();
            ValidateSaveRoundTrip();
            Debug.Log(failCount == 0
                ? "[SHOP VALIDATE] PASS 商城全部校验通过"
                : $"[SHOP VALIDATE] FAIL 未通过项 {failCount}");
        }

        private static void ValidateSceneReferences()
        {
            var shop = Object.FindObjectOfType<ShopSystem>();
            var npc = Object.FindObjectOfType<MerchantNPC>();
            var ui = Object.FindObjectOfType<UIManager>();
            var gm = Object.FindObjectOfType<GameManager>();

            Check(shop != null, "场景存在 ShopSystem");
            Check(npc != null && npc.shop == shop, "MerchantNPC 已绑定当前商店");
            Check(shop != null && shop.stock.Count >= 10, "商店商品数量不少于 10 件");
            if (shop != null)
            {
                int invalid = 0;
                int currencies = 0;
                foreach (var entry in shop.stock)
                {
                    if (entry == null || entry.item == null) invalid++;
                    if (entry != null && entry.currency == CurrencyType.SpiritStone) currencies++;
                }
                Check(invalid == 0, "商品列表无空引用");
                Check(currencies > 0, "商店包含灵石商品");
            }

            Check(ui != null, "场景存在 UIManager");
            if (ui != null)
            {
                Check(ui.shopPanel != null, "商城面板已绑定");
                Check(ui.shopBuyContent != null && ui.shopSellContent != null, "购买/出售列表已绑定");
                Check(ui.shopTitleText != null && ui.shopCloseButton != null, "商城标题与关闭按钮已绑定");
                Check(ui.shopBuyContent != null && ui.shopBuyContent.GetComponentInParent<ScrollRect>(true) != null,
                    "购买列表支持滚动");
                Check(ui.shopSellContent != null && ui.shopSellContent.GetComponentInParent<ScrollRect>(true) != null,
                    "出售列表支持滚动");
                Check(ui.shopPanel != null && !ui.shopPanel.activeSelf, "商城面板默认关闭");
            }

            Check(gm != null && gm.itemDatabase != null && gm.itemDatabase.Count >= 15,
                "GameManager 物品数据库完整（15 件）");
        }

        private static void ValidateTransactions()
        {
            var root = new GameObject("ShopTransactionValidation");
            var stats = root.AddComponent<CharacterStats>();
            stats.profile = new CharacterProfile { gold = 200, spiritStones = 50 };
            var inv = root.AddComponent<InventorySystem>();
            inv.maxSlots = 2;
            inv.inventory.Clear();
            var shop = root.AddComponent<ShopSystem>();
            var item = ScriptableObject.CreateInstance<ItemData>();
            item.name = "ShopValidationPotion";
            item.itemName = "校验丹药";
            item.itemType = ItemType.Consumable;
            item.maxStack = 99;
            item.buyPrice = 100;
            item.sellPrice = 25;
            var entry = new ShopEntry { item = item, currency = CurrencyType.Gold };

            try
            {
                ResetInventory(inv);
                Check(shop.Buy(entry, inv, stats, out string buyMessage), "金币购买返回成功：" + buyMessage);
                Check(stats.profile.gold == 100 && inv.CountItem(item) == 1,
                    "金币购买后扣款 100 且入包 1 件");

                int soldIndex = inv.inventory.FindIndex(s => s != null && !s.IsEmpty && s.itemData == item);
                Check(shop.SellFromInventory(soldIndex, inv, stats, out string sellMessage),
                    "出售返回成功：" + sellMessage);
                Check(stats.profile.gold == 125 && inv.CountItem(item) == 0,
                    "出售后获得 25 金币且移除 1 件");

                ResetInventory(inv);
                stats.profile.gold = 99;
                Check(!shop.Buy(entry, inv, stats, out _) && stats.profile.gold == 99 && inv.CountItem(item) == 0,
                    "余额不足时不扣款也不入包");

                stats.profile.gold = 200;
                stats.profile.spiritStones = 50;
                entry.currency = CurrencyType.SpiritStone;
                Check(!shop.Buy(entry, inv, stats, out _) && stats.profile.spiritStones == 50 && inv.CountItem(item) == 0,
                    "灵石不足时不扣款也不入包");
                stats.profile.spiritStones = 100;
                Check(shop.Buy(entry, inv, stats, out _) && stats.profile.spiritStones == 0 && inv.CountItem(item) == 1,
                    "灵石购买扣款与入包正确");
                entry.currency = CurrencyType.Gold;

                ResetInventory(inv);
                stats.profile.gold = 200;
                inv.inventory[0] = new InventorySlot(item, 99);
                inv.inventory[1] = new InventorySlot(item, 1);
                Check(shop.Buy(entry, inv, stats, out _) && inv.CountItem(item) == 101 && stats.profile.gold == 100,
                    "无空格但有未叠满堆叠时仍可购买");

                ResetInventory(inv);
                stats.profile.gold = 200;
                inv.inventory[0] = new InventorySlot(item, 99);
                inv.inventory[1] = new InventorySlot(item, 99);
                Check(!shop.Buy(entry, inv, stats, out _) && inv.CountItem(item) == 198 && stats.profile.gold == 200,
                    "背包真正满时购买失败且货币不变");

                ResetInventory(inv);
                stats.profile.gold = 0;
                inv.inventory[0] = new InventorySlot(item, 1);
                inv.inventory[1] = new InventorySlot(item, 2);
                Check(shop.SellFromInventory(0, inv, stats, out _),
                    "按槽位出售返回成功");
                Check(inv.inventory[0].IsEmpty && inv.inventory[1].count == 2 && stats.profile.gold == 25,
                    "出售只扣指定槽位，不误扣其他堆叠");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(item);
            }
        }

        private static void ValidateSaveRoundTrip()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            var item = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Items/回血丹.asset");
            Check(prefab != null && item != null, "存读档校验所需预制体与物品存在");
            if (prefab == null || item == null) return;

            string fileName = "xiuxian_shop_validation_" + System.Guid.NewGuid().ToString("N") + ".json";
            string path = Path.Combine(Application.persistentDataPath, fileName);
            var gmGO = new GameObject("ShopSaveValidationManager");
            var gm = gmGO.AddComponent<GameManager>();
            gm.playerPrefab = prefab;
            gm.saveFileName = fileName;
            gm.itemDatabase = new List<ItemData> { item };
            GameObject originalPlayer = null;
            GameObject loadedPlayer = null;

            try
            {
                originalPlayer = Object.Instantiate(prefab);
                originalPlayer.name = "ShopSaveValidationPlayer";
                var stats = originalPlayer.GetComponent<CharacterStats>();
                var inv = originalPlayer.GetComponent<InventorySystem>();
                stats.profile.gold = 123;
                inv.maxSlots = 5;
                ResetInventory(inv);
                inv.AddItem(item, 7);

                FieldInfo playerField = typeof(GameManager).GetField("player", BindingFlags.Instance | BindingFlags.NonPublic);
                Check(playerField != null, "可定位 GameManager 运行时玩家字段");
                if (playerField == null) return;
                playerField.SetValue(gm, originalPlayer);

                gm.SaveGame();
                Check(File.Exists(path), "F5 同一保存入口已写出临时存档");
                string json = File.ReadAllText(path);
                Check(json.Contains("\"inventory\""), "新存档包含背包数据");

                Check(gm.LoadGame(), "F9 同一读取入口加载新存档成功");
                loadedPlayer = gm.GetPlayer();
                var loadedStats = loadedPlayer != null ? loadedPlayer.GetComponent<CharacterStats>() : null;
                var loadedInv = loadedPlayer != null ? loadedPlayer.GetComponent<InventorySystem>() : null;
                Check(loadedStats != null && loadedStats.profile.gold == 123,
                    "读档恢复交易后的金币");
                Check(loadedInv != null && loadedInv.CountItem(item) == 7,
                    "读档恢复购买物品及数量");

                if (loadedPlayer != null) Object.DestroyImmediate(loadedPlayer);
                loadedPlayer = null;

                var legacyProfile = new CharacterProfile { characterName = "旧档校验", gold = 77 };
                File.WriteAllText(path, JsonUtility.ToJson(legacyProfile, true));
                Check(gm.LoadGame(), "旧版纯角色档案存档仍可读取");
                loadedPlayer = gm.GetPlayer();
                var legacyStats = loadedPlayer != null ? loadedPlayer.GetComponent<CharacterStats>() : null;
                Check(legacyStats != null && legacyStats.profile.gold == 77 && legacyStats.profile.characterName == "旧档校验",
                    "旧版存档角色数据保持兼容");
            }
            finally
            {
                if (loadedPlayer != null) Object.DestroyImmediate(loadedPlayer);
                if (originalPlayer != null) Object.DestroyImmediate(originalPlayer);
                if (gmGO != null) Object.DestroyImmediate(gmGO);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        private static void ResetInventory(InventorySystem inv)
        {
            inv.inventory.Clear();
            for (int i = 0; i < inv.maxSlots; i++)
                inv.inventory.Add(new InventorySlot(null, 0));
        }

        private static void Check(bool ok, string label)
        {
            if (!ok) failCount++;
            Debug.Log("[SHOP VALIDATE] " + (ok ? "  [OK]   " : "  [FAIL] ") + label);
        }
    }
}
