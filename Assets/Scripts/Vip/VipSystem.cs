using UnityEngine;
using XiuXian.Core;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Vip
{
    /// <summary>
    /// 仙缘等级（单机 VIP）：等级按「累计充值金额」判定，权益读 仙缘等级_VipLevel.csv。
    /// 只给便利性权益，不给战斗数值。
    /// </summary>
    public static class VipSystem
    {
        static VipState St
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm == null) return null;
                if (gm.vip == null) gm.vip = new VipState();
                return gm.vip;
            }
        }

        public static string Today { get { return System.DateTime.Now.ToString("yyyy-MM-dd"); } }

        public static int Level
        {
            get { return St != null ? St.level : 1; }
        }

        public static VipLevelTable.Row Row
        {
            get { return VipLevelTable.At(Mathf.Max(1, Level)); }
        }

        /// <summary>累计充值金额（元），等级的唯一来源。</summary>
        public static long RechargeCny { get { return St != null ? St.rechargeCny : 0; } }

        /// <summary>跨天刷新：免费抽次数。</summary>
        public static void RefreshDaily()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.gacha == null) return;
            string today = Today;
            if (gm.gacha.dayStamp != today)
            {
                gm.gacha.freeUsedToday = 0;
                gm.gacha.dayStamp = today;
            }
        }

        /// <summary>按「累计充值金额」重算等级，返回是否升级。</summary>
        public static bool Recalc()
        {
            var st = St;
            if (st == null) return false;
            int old = st.level;
            int lv = 1;
            foreach (var r in VipLevelTable.All)
                if (st.rechargeCny >= r.rechargeCny) lv = r.level;
            st.level = Mathf.Max(1, lv);
            return st.level > old;
        }

        /// <summary>直接加累计充值金额（GM 用），返回是否升级。</summary>
        public static bool AddRecharge(long cny)
        {
            var st = St;
            if (st == null || cny <= 0) return false;
            st.rechargeCny += cny;
            int old = st.level;
            Recalc();
            if (st.level > old) OnLevelUp(st);
            return st.level > old;
        }

        /// <summary>充值系统已自行写入金额，这里只负责重算与升级处理（TierShopSystem.Buy 调用）。</summary>
        public static void RefreshByRecharge()
        {
            var st = St;
            if (st == null) return;
            int old = st.level;
            Recalc();
            if (st.level > old) OnLevelUp(st);
        }

        static void OnLevelUp(VipState st)
        {
            Debug.Log($"[仙缘] 充值等级提升 → {st.level}（{Row?.title}）累计充值 ¥{st.rechargeCny}");
            if (UI.UIManager.Instance != null)
                UI.UIManager.Instance.ShowNotification($"仙缘等级提升：{st.level} 级 · {Row?.title}");

            // 背包格加成当场生效，不用等重新读档
            var gm = GameManager.Instance;
            var player = gm != null ? gm.GetPlayer() : null;
            if (player != null)
            {
                var inv = player.GetComponent<InventorySystem>();
                if (inv != null) inv.EnsureVipSlots();
                if (UI.UIManager.Instance != null) UI.UIManager.Instance.RefreshInventoryUI();
            }
        }

        public static int FreeDrawPerDay
        {
            get
            {
                var r = Row;
                int fromLevel = r != null ? r.freeDraw : 0;
                return Mathf.Max(GachaConfig.Int("free_draw_base", 1), fromLevel);
            }
        }

        public static int FreeDrawLeft
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm == null || gm.gacha == null) return FreeDrawPerDay;
                RefreshDaily();
                return Mathf.Max(0, FreeDrawPerDay - gm.gacha.freeUsedToday);
            }
        }

        public static bool ConsumeFreeDraw()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.gacha == null) return false;
            if (FreeDrawLeft <= 0) return false;
            gm.gacha.freeUsedToday++;
            return true;
        }

        /// <summary>十连折扣（1.0 = 无折扣）。</summary>
        public static float TenDiscount
        {
            get { var r = Row; return r != null ? r.discount : 1f; }
        }

        public static float OfflineBonus { get { var r = Row; return r != null ? r.offlineBonus : 0f; } }
        public static float MeditationBonus { get { var r = Row; return r != null ? r.meditationBonus : 0f; } }
        public static float BuyBonus { get { var r = Row; return r != null ? r.buyBonus : 0f; } }
        public static float PickupBonus { get { var r = Row; return r != null ? r.pickupBonus : 0f; } }
        public static int BagSlots { get { var r = Row; return r != null ? r.bagSlots : 0; } }

        /// <summary>每日礼包：灵玉 + 缘签 + 丹药，一天一次。</summary>
        public static string ClaimDailyGift()
        {
            var st = St;
            if (st == null) return "未进入游戏";
            if (st.giftDay == Today) return "今日已领取";
            var r = VipGiftTable.At(Level);
            if (r == null) return "礼包配置缺失";

            var gm = GameManager.Instance;
            var player = gm != null ? gm.GetPlayer() : null;
            if (player == null) return "玩家未生成";

            var stats = player.GetComponent<Character.CharacterStats>();
            var inv = player.GetComponent<InventorySystem>();

            if (stats != null) stats.profile.jade += r.lingyu;
            if (gm.gacha != null) gm.gacha.tickets += r.ticket;
            if (inv != null && !string.IsNullOrEmpty(r.itemId))
            {
                foreach (var it in gm.itemDatabase)
                {
                    if (it != null && it.name == "CSV:" + r.itemId)
                    {
                        inv.AddItem(it, Mathf.Max(1, r.itemCount));
                        break;
                    }
                }
            }
            st.giftDay = Today;
            gm.AutoSave();
            return $"领取成功：灵玉+{r.lingyu} 缘签+{r.ticket} 丹药×{r.itemCount}";
        }

        public static void Report()
        {
            var r = Row;
            Debug.Log($"[仙缘] 等级 {Level}（累计充值 ¥{RechargeCny}）· 免费抽 {FreeDrawLeft}/{FreeDrawPerDay} · 十连折扣 {TenDiscount:F2} · 离线+{OfflineBonus * 100f:F0}% · 背包+{BagSlots} · 打坐+{MeditationBonus * 100f:F0}%");
        }
    }
}
