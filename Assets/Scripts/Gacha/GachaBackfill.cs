using System.Collections.Generic;
using UnityEngine;
using XiuXian.Character;
using XiuXian.Core;
using XiuXian.Data;
using XiuXian.Inventory;
using XiuXian.UI;

namespace XiuXian.Gacha
{
    /// <summary>
    /// 一次性补发：旧版本抽奖把"已进图鉴"当成重复，只给器魂、不入背包，
    /// 导致图鉴里有几十件、背包里却一件没有。这里在读档时对一遍账：
    /// 图鉴登记过、但背包和装备里都没有的，补一件进背包。
    ///
    /// 幂等：补发过的存档写 GachaState.backfillVersion，再次读档不再执行；
    /// 同一件已经补过的（背包里持有）会被跳过，所以中断后重跑也不会重复发。
    /// 背包满导致没发下去的，不写标记，下次读档继续补。
    /// </summary>
    public static class GachaBackfill
    {
        /// <summary>补发批次号，改了补发规则再想跑一轮就把它 +1。</summary>
        public const int Version = 1;

        /// <summary>跑一次补发，返回实际补进背包的件数。</summary>
        public static int RunOnce(GameManager gm, CharacterStats stats, InventorySystem inv, GachaState st)
        {
            if (st == null) return 0;
            if (st.backfillVersion >= Version) return 0;
            if (st.collection == null || st.collection.Count == 0)
            {
                st.backfillVersion = Version;
                return 0;
            }
            if (inv == null || gm == null) return 0;

            var seen = new HashSet<string>();
            var granted = new List<string>();
            var mailed = new List<string>();
            var heldAlready = new List<string>();
            var noData = new List<string>();
            int pendingFull = 0;

            foreach (var id in st.collection)
            {
                if (string.IsNullOrEmpty(id)) continue;
                if (!seen.Add(id)) continue;   // 图鉴里理论上不会重复，防御一下

                var item = FindItem(gm, id);
                if (item == null)
                {
                    noData.Add(id);
                    continue;
                }

                if (inv.CountItem(item) > 0 || IsEquipped(inv, id))
                {
                    heldAlready.Add(item.itemName);
                    continue;
                }

                int leftover = inv.AddItem(item, 1);
                if (leftover == 0)
                {
                    granted.Add(item.itemName);
                    continue;
                }

                // 背包真的满了：塞进邮箱附件，玩家腾出格子后自己领
                // 这里不能用 MailSystem.Send：它内部会 AutoSave，而读档途中 SaveSlots.Current 还停在
                // 上一个槽位，会把刚读进来的数据写进别的存档。改成只挂进内存，读档末尾统一落盘。
                if (HasUnclaimedMail(gm, id) || AppendMailSilently(gm, id, item.itemName)) mailed.Add(item.itemName);
                else pendingFull++;
            }

            st.backfillVersion = pendingFull > 0 ? 0 : Version;

            Debug.Log($"[补发] 图鉴登记 {st.collection.Count} 件：已持有 {heldAlready.Count} 件，补发 {granted.Count} 件" +
                      (granted.Count > 0 ? "（" + string.Join("、", granted) + "）" : "") +
                      (mailed.Count > 0 ? $"，背包满转邮箱 {mailed.Count} 件（{string.Join("、", mailed)}）" : "") +
                      (pendingFull > 0 ? $"，邮箱也写不进 {pendingFull} 件" : "") +
                      (noData.Count > 0 ? $"，物品库查无 {noData.Count} 件（{string.Join("、", noData)}）" : ""));

            if ((granted.Count > 0 || mailed.Count > 0) && stats != null && UIManager.Instance != null)
                UIManager.Instance.ShowNotification($"[补发] 已找回 {granted.Count + mailed.Count} 件旧抽奖物品" +
                                                   (mailed.Count > 0 ? $"（{mailed.Count} 件在邮箱）" : ""));

            return granted.Count + mailed.Count;
        }

        /// <summary>物品库按资产名找（CsvDataLoader 生成的名字是 "CSV:&lt;物品ID&gt;"）。</summary>
        static ItemData FindItem(GameManager gm, string itemId)
        {
            if (gm.itemDatabase == null) return null;
            string assetName = "CSV:" + itemId;
            foreach (var it in gm.itemDatabase)
                if (it != null && it.name == assetName) return it;
            return null;
        }

        /// <summary>身上穿着的同款也算持有，避免把已经穿着的件再发一遍。</summary>
        static bool IsEquipped(InventorySystem inv, string itemId)
        {
            var equipped = inv.equippedItems;
            if (equipped == null) return false;
            string assetName = "CSV:" + itemId;
            foreach (var eq in equipped)
            {
                if (eq == null) continue;
                if (eq.name == assetName) return true;
                if (eq.template != null && eq.template.name == assetName) return true;
            }
            return false;
        }
        /// <summary>邮箱里已经有这件未领的补发件就不再重复投递。</summary>
        static bool HasUnclaimedMail(GameManager gm, string itemId)
        {
            if (gm.mails == null) return false;
            foreach (var m in gm.mails)
                if (m != null && m.claimed == 0 && m.itemId == itemId && m.itemCount > 0) return true;
            return false;
        }

        /// <summary>只挂进当场内存里的邮箱，不触发 AutoSave（读档途中 AutoSave 会写错槽位）。</summary>
        static bool AppendMailSilently(GameManager gm, string itemId, string itemName)
        {
            if (gm.mails == null) gm.mails = new List<MailItem>();
            var m = new MailItem
            {
                id = "bf_" + System.DateTime.Now.Ticks.ToString() + "_" + gm.mails.Count,
                title = "旧抽奖补发 · " + itemName,
                body = "这件是旧版本抽奖漏发的，当时背包已满，先放在邮箱里。腾出一格再领。",
                itemId = itemId,
                itemCount = 1,
                jade = 0,
                gold = 0,
                time = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                claimed = 0,
            };
            gm.mails.Add(m);
            return true;
        }
    }
}
