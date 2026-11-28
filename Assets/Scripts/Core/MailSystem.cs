using System;
using System.Collections.Generic;
using UnityEngine;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Core
{
    /// <summary>一封邮件：附件可以是物品 / 灵玉 / 金币，领取后才算到账。</summary>
    [Serializable]
    public class MailItem
    {
        public string id;
        public string title;
        public string body;
        public string itemId;     // 物品ID（如 IT001 / EQ001）
        public int itemCount;
        public long jade;         // 附件灵玉
        public long gold;         // 附件金币
        public string time;
        public int claimed;       // 0 = 未领，1 = 已领
        public string granted;    // 领取时的附件快照（已领后仍能看到原来给了什么）
    }

    /// <summary>后台离线投递的一条（写在 gm_mail_pool.json，角色进游戏时取走）。</summary>
    [Serializable]
    public class OfflineMail
    {
        public string id;
        public int slot = -1;       // 目标存档槽（-1 = 所有角色）
        public string title;
        public string body;
        public string itemId;
        public int itemCount;
        public long jade;
        public long gold;
        public string created;
    }

    [Serializable]
    public class OfflineMailPool
    {
        public List<OfflineMail> items = new List<OfflineMail>();
    }

    /// <summary>
    /// 邮箱系统：后台 GM 发放的东西先进邮件，客户端打开邮箱领取。
    /// 存档在 GameManager.mails，随 AutoSave 落盘。
    /// </summary>
    public static class MailSystem
    {
        static List<MailItem> All
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm == null) return new List<MailItem>();
                if (gm.mails == null) gm.mails = new List<MailItem>();
                return gm.mails;
            }
        }

        public static int Count { get { return All.Count; } }

        public static int Unclaimed
        {
            get
            {
                int n = 0;
                foreach (var m in All) if (m != null && m.claimed == 0) n++;
                return n;
            }
        }

        public static List<MailItem> List { get { return All; } }

        public static MailItem Send(string title, string body, string itemId, int itemCount, long jade, long gold)
        {
            var m = new MailItem();
            m.id = DateTime.Now.Ticks.ToString();
            m.title = string.IsNullOrEmpty(title) ? "GM 发放" : title.Trim();
            m.body = string.IsNullOrEmpty(body) ? "" : body.Trim();
            m.itemId = string.IsNullOrEmpty(itemId) ? "" : itemId.Trim();
            m.itemCount = Mathf.Max(0, itemCount);
            m.jade = jade < 0 ? 0 : jade;
            m.gold = gold < 0 ? 0 : gold;
            m.time = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            m.claimed = (m.itemCount == 0 && m.jade == 0 && m.gold == 0) ? 1 : 0;
            All.Add(m);

            if (GameManager.Instance != null) GameManager.Instance.AutoSave();
            Debug.Log($"[邮件] 新邮件「{m.title}」附件：{Describe(m)}");
            if (UI.UIManager.Instance != null)
                UI.UIManager.Instance.ShowNotification("收到新邮件：" + m.title + "（" + Describe(m) + "）");
            return m;
        }

        public static MailItem Find(string id)
        {
            foreach (var m in All) if (m != null && m.id == id) return m;
            return null;
        }

        public static string ItemName(string itemId)
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.itemDatabase != null)
            {
                foreach (var it in gm.itemDatabase)
                    if (it != null && it.name == "CSV:" + itemId) return it.itemName;
            }
            return itemId;
        }

        static ItemData FindItem(string itemId)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.itemDatabase == null) return null;
            foreach (var it in gm.itemDatabase)
                if (it != null && it.name == "CSV:" + itemId) return it;
            return null;
        }

        public static string Describe(MailItem m)
        {
            if (m == null) return "";
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(m.itemId) && m.itemCount > 0)
                parts.Add(ItemName(m.itemId) + " ×" + m.itemCount);
            if (m.jade > 0) parts.Add("灵玉 +" + m.jade);
            if (m.gold > 0) parts.Add("金币 +" + m.gold);
            return parts.Count == 0 ? "（无附件）" : string.Join("　", parts.ToArray());
        }

        /// <summary>列表显示用：已领的显示领取时的快照，未领的显示当前附件。</summary>
        public static string Display(MailItem m)
        {
            if (m == null) return "";
            if (m.claimed == 1 && !string.IsNullOrEmpty(m.granted)) return m.granted;
            return Describe(m);
        }

        /// <summary>领取一封邮件，返回提示文本。</summary>
        public static string Claim(string id)
        {
            var m = Find(id);
            if (m == null) return "邮件不存在";
            if (m.claimed == 1) return "这封已经领过了";

            var gm = GameManager.Instance;
            if (gm == null) return "未进入游戏";
            var player = gm.GetPlayer();
            if (player == null) return "玩家未生成";
            var stats = player.GetComponent<Character.CharacterStats>();
            var inv = player.GetComponent<InventorySystem>();

            // 货币先结算并清零，保证重复领取不会重复发钱
            m.granted = Describe(m);   // 先记下原始附件，领完后列表里还能看到当时给了什么
            if (m.jade > 0 && stats != null && stats.profile != null) { stats.profile.jade += m.jade; m.jade = 0; }
            if (m.gold > 0 && stats != null && stats.profile != null) { stats.profile.gold += m.gold; m.gold = 0; }

            if (!string.IsNullOrEmpty(m.itemId) && m.itemCount > 0)
            {
                if (inv == null) { gm.AutoSave(); return "背包组件缺失"; }
                var it = FindItem(m.itemId);
                if (it == null) { gm.AutoSave(); return "物品库里没有 " + m.itemId; }

                int left = inv.AddItem(it, m.itemCount);
                inv.OnInventoryChanged?.Invoke();
                if (left > 0)
                {
                    // 只进了一部分：剩余留在邮件里，不标记已领，腾出格子后可再领
                    m.itemCount = left;
                    gm.AutoSave();
                    Debug.Log($"[邮件] 背包已满，「{m.title}」剩余 {left} 个留在邮件里");
                    return "背包已满，" + left + " 个「" + it.itemName + "」还在邮件里（腾出格子再领）";
                }
            }

            m.itemCount = 0;
            m.claimed = 1;
            gm.AutoSave();
            Debug.Log($"[邮件] 已领取「{m.title}」：{Describe(m)}");
            return "ok";
        }

        public static string ClaimAll()
        {
            int ok = 0, kept = 0, fail = 0;
            foreach (var m in All)
            {
                if (m == null || m.claimed == 1) continue;
                var r = Claim(m.id);
                if (r == "ok") ok++;
                else if (r.StartsWith("背包已满")) kept++;
                else fail++;
            }
            string txt = $"领取完成：成功 {ok} 封";
            if (kept > 0) txt += $"，{kept} 封因背包满仍留在邮件里";
            if (fail > 0) txt += $"，失败 {fail} 封";
            return txt;
        }

        /// <summary>后台给多个角色发的离线邮件池文件名（与存档同目录）。</summary>
        public const string PoolFile = "gm_mail_pool.json";

        /// <summary>
        /// 角色进游戏时调用：把后台投递到该存档槽的离线邮件取进来（取走后从池里删掉）。
        /// 返回取到的封数。
        /// </summary>
        public static int PullOffline(int slot)
        {
            var gm = GameManager.Instance;
            if (gm == null) return 0;
            string path = System.IO.Path.Combine(Application.persistentDataPath, PoolFile);
            if (!System.IO.File.Exists(path)) return 0;

            OfflineMailPool pool = null;
            try { pool = JsonUtility.FromJson<OfflineMailPool>(System.IO.File.ReadAllText(path)); }
            catch (Exception e) { Debug.LogWarning("[邮件] 读离线池失败：" + e.Message); return 0; }
            if (pool == null || pool.items == null || pool.items.Count == 0) return 0;

            int taken = 0;
            var remain = new List<OfflineMail>();
            foreach (var om in pool.items)
            {
                if (om == null) continue;
                if (om.slot == slot || om.slot < 0)
                {
                    var m = new MailItem();
                    m.id = string.IsNullOrEmpty(om.id) ? DateTime.Now.Ticks + "_" + taken : om.id;
                    m.title = string.IsNullOrEmpty(om.title) ? "GM 发放" : om.title;
                    m.body = om.body;
                    m.itemId = om.itemId;
                    m.itemCount = om.itemCount;
                    m.jade = om.jade;
                    m.gold = om.gold;
                    m.time = string.IsNullOrEmpty(om.created) ? DateTime.Now.ToString("yyyy-MM-dd HH:mm") : om.created;
                    m.claimed = (m.itemCount <= 0 && m.jade <= 0 && m.gold <= 0) ? 1 : 0;
                    All.Add(m);
                    taken++;
                }
                else remain.Add(om);
            }

            try
            {
                var outPool = new OfflineMailPool();
                outPool.items = remain;
                System.IO.File.WriteAllText(path, JsonUtility.ToJson(outPool, true));
            }
            catch (Exception e) { Debug.LogWarning("[邮件] 写回离线池失败：" + e.Message); }

            if (taken > 0)
            {
                gm.AutoSave();
                Debug.Log($"[邮件] 从后台离线池收到 {taken} 封（存档槽 {slot}）");
            }
            return taken;
        }

        /// <summary>清掉已领取的邮件（未领的不动）。</summary>
        public static int ClearClaimed()
        {
            int n = 0;
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i] != null && All[i].claimed == 1) { All.RemoveAt(i); n++; }
            if (n > 0 && GameManager.Instance != null) GameManager.Instance.AutoSave();
            return n;
        }

        public static void Report()
        {
            Debug.Log($"[邮件] 共 {Count} 封，未领 {Unclaimed} 封");
            foreach (var m in All)
                Debug.Log($"[邮件] {m.title}｜{Describe(m)}｜{(m.claimed == 1 ? "已领" : "未领")}｜{m.time}");
        }
    }
}
