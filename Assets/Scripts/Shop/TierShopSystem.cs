using UnityEngine;
using XiuXian.Core;

namespace XiuXian.Shop
{
    /// <summary>
    /// 充值档位：把 充值档位_ShopTier.csv 的「应到账灵玉」发放给玩家。
    /// 现在没有接真实支付，属于内购模拟；首充双倍按档记一次（VipState.firstDoubled）。
    /// GM buy_tier 与面板上的按钮共用这里，口径唯一。
    /// </summary>
    public static class TierShopSystem
    {
        public struct Result
        {
            public bool ok;
            public string message;
            public int arrive;
            public bool firstDouble;
        }

        public static ShopTierTable.Row Find(string id)
        {
            foreach (var r in ShopTierTable.All)
                if (r.id == id) return r;
            return null;
        }

        public static bool IsFirstDouble(ShopTierTable.Row row)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.vip == null || row == null) return false;
            return row.firstDouble && !gm.vip.firstDoubled.Contains(row.id);
        }

        public static int ArriveWithDouble(ShopTierTable.Row row)
        {
            int arrive = ShopTierTable.Arrive(row);
            if (IsFirstDouble(row)) arrive *= 2;
            return arrive;
        }

        public static Result Buy(string id)
        {
            var res = new Result();
            var row = Find(id);
            if (row == null) { res.message = "没有这个档位：" + id; return res; }

            var gm = GameManager.Instance;
            var player = gm != null ? gm.GetPlayer() : null;
            if (player == null) { res.message = "玩家未生成"; return res; }
            var stats = player.GetComponent<XiuXian.Character.CharacterStats>();
            if (stats == null || stats.profile == null) { res.message = "角色数据缺失"; return res; }

            bool first = IsFirstDouble(row);
            int arrive = ShopTierTable.Arrive(row) * (first ? 2 : 1);
            stats.profile.jade += arrive;
            if (first) gm.vip.firstDoubled.Add(row.id);
            gm.vip.rechargeCny += row.priceCny;
            XiuXian.Vip.VipSystem.RefreshByRecharge();   // 累计充值达标即刻升仙缘等级
            if (gm.vip.rechargeLog == null) gm.vip.rechargeLog = new System.Collections.Generic.List<string>();
            gm.vip.rechargeLog.Add($"{row.id}|{row.priceCny}|{System.DateTime.Now:yyyy-MM-dd HH:mm}");
            gm.AutoSave();

            res.ok = true;
            res.arrive = arrive;
            res.firstDouble = first;
            res.message = $"{row.label}：到账灵玉 {arrive}" + (first ? "（首充双倍）" : "") + $"，当前灵玉 {stats.profile.jade}";
            Debug.Log("[充值] " + res.message);
            if (UI.UIManager.Instance != null) UI.UIManager.Instance.ShowNotification("[模拟充值] " + res.message);
            return res;
        }
    }
}
