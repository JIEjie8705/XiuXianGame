using System.Collections.Generic;
using UnityEngine;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Shop
{
    /// <summary>
    /// 一条商品：物品 + 定价货币
    /// </summary>
    [System.Serializable]
    public class ShopEntry
    {
        public ItemData item;
        public CurrencyType currency = CurrencyType.Gold; // 售价用金币还是灵石
    }

    /// <summary>
    /// 商店系统 —— 挂在商人 NPC 上
    /// 买：扣钱后调用 InventorySystem.AddItem 入包（自带堆叠与满包处理）
    /// 卖：按 ItemData.sellPrice 收钱，物品从背包扣除
    /// </summary>
    public class ShopSystem : MonoBehaviour
    {
        [Header("商店名")]
        public string shopName = "万宝楼";

        [Header("出售商品（买列表）")]
        public List<ShopEntry> stock = new List<ShopEntry>();

        /// <summary>
        /// 尝试购买一条商品
        /// </summary>
        public bool Buy(ShopEntry entry, InventorySystem inv, Character.CharacterStats playerStats, out string message)
        {
            message = null;
            if (entry == null || entry.item == null) { message = "商品无效"; return false; }
            if (inv == null || playerStats == null || playerStats.profile == null)
            {
                message = "交易失败：玩家背包或角色数据未就绪";
                return false;
            }

            var profile = playerStats.profile;
            int price = Mathf.Max(XiuXian.Core.EconomyTable.Int("shop_price_floor", 1), entry.item.buyPrice);

            // 余额检查
            if (entry.currency == CurrencyType.Gold)
            {
                if (profile.gold < price)
                {
                    message = $"金币不足：{entry.item.itemName} 需 {price} 金币（击杀妖兽可获得）";
                    return false;
                }
            }
            else
            {
                if (profile.spiritStones < price)
                {
                    message = $"灵石不足：{entry.item.itemName} 需 {price} 灵石";
                    return false;
                }
            }

            // 容量检查与 AddItem 同口径：包括多个未叠满的堆叠，避免误判或扣款后放不下
            if (inv.GetAddCapacity(entry.item) < 1)
            {
                message = "背包已满，放不下更多" + entry.item.itemName;
                return false;
            }

            // 扣款
            if (entry.currency == CurrencyType.Gold) profile.gold -= price;
            else profile.spiritStones -= price;

            // 入包；万一放不下退款
            int leftover = inv.AddItem(entry.item, 1);
            if (leftover > 0)
            {
                if (entry.currency == CurrencyType.Gold) profile.gold += price;
                else profile.spiritStones += price;
                message = "背包已满，购买失败（已退款）";
                return false;
            }

            message = $"购入 {entry.item.itemName}，花费 {price}{entry.currency.GetName()}";
            Debug.Log($"[商店] {message}");
            if (XiuXian.UI.UIManager.Instance != null)
                XiuXian.UI.UIManager.Instance.UpdateHUD();
            return true;
        }

        /// <summary>
        /// 出售背包中的一件物品（按槽位索引）
        /// </summary>
        public bool SellFromInventory(int invIndex, InventorySystem inv, Character.CharacterStats playerStats, out string message)
        {
            message = null;
            if (inv == null || playerStats == null || playerStats.profile == null)
            {
                message = "交易失败：玩家背包或角色数据未就绪";
                return false;
            }
            if (invIndex < 0 || invIndex >= inv.inventory.Count)
            {
                message = "出售失败：背包槽位无效";
                return false;
            }
            var slot = inv.inventory[invIndex];
            if (slot == null || slot.IsEmpty)
            {
                message = "出售失败：该背包槽位是空的";
                return false;
            }

            ItemData item = slot.itemData;
            int price = Mathf.Max(XiuXian.Core.EconomyTable.Int("shop_price_floor", 1), item.sellPrice);

            // 仙缘收购溢价（仙缘等级表 buy_bonus）
            float vipBonus = XiuXian.Vip.VipSystem.BuyBonus;
            if (vipBonus > 0f) price = Mathf.Max(price + 1, Mathf.CeilToInt(price * (1f + vipBonus)));
            var profile = playerStats.profile;

            bool ok = inv.RemoveItemAt(invIndex, 1);
            if (!ok) { message = $"背包中没有 {item.itemName}"; return false; }

            if (price > 0) profile.gold += price; // 所有物品出售价一律折成金币
            message = $"售出 {item.itemName}，获得 {price} 金币";
            Debug.Log($"[商店] {message}");
            if (XiuXian.UI.UIManager.Instance != null)
                XiuXian.UI.UIManager.Instance.UpdateHUD();
            return true;
        }
    }
}
