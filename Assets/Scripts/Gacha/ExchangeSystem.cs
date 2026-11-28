using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using XiuXian.Core;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Gacha
{
    /// <summary>
    /// 碎片兑换：用器魂碎片换装备/缘签/丹药，按 碎片兑换_Exchange.csv 的 limit + cycle 限购。
    /// 限购记录写在 GachaState.exchangeLog，跨周期自动重置。
    /// </summary>
    public static class ExchangeSystem
    {
        public static string CycleKey(string cycle)
        {
            var now = System.DateTime.Now;
            switch ((cycle ?? "").Trim().ToLowerInvariant())
            {
                case "day": return now.ToString("yyyy-MM-dd");
                case "month": return now.ToString("yyyy-MM");
                default:
                    int week = CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(
                        now, CalendarWeekRule.FirstFourDayWeek, System.DayOfWeek.Monday);
                    return $"{now.Year}-W{week:D2}";
            }
        }

        static GachaState St
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm == null) return null;
                if (gm.gacha == null) gm.gacha = new GachaState();
                if (gm.gacha.exchangeLog == null) gm.gacha.exchangeLog = new List<string>();
                return gm.gacha;
            }
        }

        public static int Used(ExchangeTable.Row row)
        {
            var st = St;
            if (st == null || row == null) return 0;
            string key = CycleKey(row.cycle);
            int used = 0;
            foreach (var raw in st.exchangeLog)
            {
                var parts = raw.Split('|');
                if (parts.Length < 3) continue;
                if (parts[0] != row.id || parts[1] != key) continue;
                int n;
                if (int.TryParse(parts[2], out n)) used += n;
            }
            return used;
        }

        public static int Left(ExchangeTable.Row row)
        {
            if (row == null) return 0;
            if (row.limit <= 0) return int.MaxValue;
            return Mathf.Max(0, row.limit - Used(row));
        }

        public static ExchangeTable.Row Find(string id)
        {
            foreach (var r in ExchangeTable.All)
                if (r.id == id) return r;
            return null;
        }

        /// <summary>兑换一次；返回是否成功与提示语。</summary>
        public static bool Buy(string id, out string message)
        {
            message = null;
            var row = Find(id);
            if (row == null) { message = "没有这个兑换项：" + id; return false; }

            var st = St;
            if (st == null) { message = "存档未就绪"; return false; }
            if (Left(row) <= 0) { message = $"{row.itemName} 本周期已兑完（{row.cycle}限 {row.limit} 次）"; return false; }
            if (st.fragments < row.cost) { message = $"器魂不足：需要 {row.cost}，当前 {st.fragments}"; return false; }

            var gm = GameManager.Instance;
            var player = gm != null ? gm.GetPlayer() : null;
            if (player == null) { message = "玩家未生成"; return false; }
            var inv = player.GetComponent<InventorySystem>();

            // 先发奖再扣费，发不了就不扣
            if (row.IsCurrency)
            {
                if (row.itemId == "TICKET") st.tickets++;
                else if (row.itemId == "LINGYU")
                {
                    var ps = player.GetComponent<XiuXian.Character.CharacterStats>();
                    if (ps == null || ps.profile == null) { message = "角色数据缺失"; return false; }
                    ps.profile.jade += 1;
                }
                else { message = $"未知货币 {row.itemId}（可在兑换表加 currency 行）"; return false; }
            }
            else
            {
                ItemData found = null;
                foreach (var it in gm.itemDatabase)
                    if (it != null && it.name == "CSV:" + row.itemId) { found = it; break; }
                if (found == null) { message = $"物品库里没有 {row.itemId}（{row.itemName}）"; return false; }
                if (inv == null) { message = "背包组件缺失"; return false; }
                if (inv.AddItem(found, 1) > 0) { message = "背包已满，兑换取消"; return false; }
            }

            st.fragments -= row.cost;
            st.exchangeLog.Add($"{row.id}|{CycleKey(row.cycle)}|1");
            gm.AutoSave();

            message = $"兑换成功：{row.itemName}（耗器魂 {row.cost}，本周/本日剩 {Left(row)} 次）";
            Debug.Log("[兑换] " + message);
            return true;
        }

        public static void Report()
        {
            var st = St;
            if (st == null) return;
            var sb = new System.Text.StringBuilder();
            foreach (var r in ExchangeTable.All)
                sb.Append($"{r.id}:{Left(r)}/{r.limit} ");
            Debug.Log($"[兑换] 器魂 {st.fragments} · 余量 {sb}");
        }
    }
}
