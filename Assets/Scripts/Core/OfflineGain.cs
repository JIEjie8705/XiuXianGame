using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Core
{
    /// <summary>
    /// 离线收益：关游戏/后台时记时间戳，下次进游戏按 离线收益表_Offline.csv 结算修为与灵石。
    /// </summary>
    public static class OfflineGain
    {
        static string Key => "XiuXian_Offline_" + SaveSlots.Current;

        /// <summary>退出/切后台时打时间戳</summary>
        public static void MarkExit()
        {
            PlayerPrefs.SetString(Key, System.DateTime.UtcNow.Ticks.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>登录时结算离线收益；返回结算的小时数（0 表示无结算）</summary>
        public static float ApplyOnLogin(XiuXian.Character.CharacterStats stats)
        {
            OfflineTable.Ensure();
            if (stats == null || stats.profile == null) return 0f;

            string raw = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(raw)) { MarkExit(); return 0f; }

            long ticks;
            if (!long.TryParse(raw, out ticks) || ticks <= 0) { MarkExit(); return 0f; }

            var last = new System.DateTime(ticks, System.DateTimeKind.Utc);
            double minutes = (System.DateTime.UtcNow - last).TotalMinutes;
            if (minutes < OfflineTable.MinMinutes) { MarkExit(); return 0f; }

            float hours = (float)minutes / 60f;
            hours = Mathf.Min(hours, Mathf.Max(0.1f, OfflineTable.CapHours));

            long cult = (long)(OfflineTable.CultPerHour * hours);
            int stones = (int)(OfflineTable.StonesPerHour * hours);

            // 仙缘离线加成（仙缘等级表 offline_bonus）
            float vipBonus = XiuXian.Vip.VipSystem.OfflineBonus;
            if (vipBonus > 0f)
            {
                cult = (long)(cult * (1f + vipBonus));
                stones = (int)(stones * (1f + vipBonus));
            }

            stats.profile.cultivationPoints += cult;
            stats.profile.spiritStones += stones;
            stats.OnStatsChanged?.Invoke();
            XiuXian.UI.UIManager.Instance?.UpdateHUD();
            XiuXian.UI.UIManager.Instance?.RefreshInventoryUI();

            XiuXian.UI.UIManager.Instance?.ShowNotification(
                $"离线 {hours:F1} 小时：修为 +{cult}，灵石 +{stones}");
            Debug.Log($"[离线] {hours:F1}h 修为+{cult} 灵石+{stones}（封顶 {OfflineTable.CapHours}h）");
            Log($"离线 {hours:F1} 小时，修为+{cult}，灵石+{stones}");

            MarkExit();
            return hours;
        }

        /// <summary>GM 调试：伪造 hours 小时前的退出时间并立刻结算</summary>
        public static float DebugSimulate(float hours, XiuXian.Character.CharacterStats stats)
        {
            var t = System.DateTime.UtcNow.AddHours(-Mathf.Max(0.1f, hours));
            PlayerPrefs.SetString(Key, t.Ticks.ToString());
            PlayerPrefs.Save();
            return ApplyOnLogin(stats);
        }

        static void Log(string msg)
        {
            try
            {
                string p = System.IO.Path.Combine(Application.persistentDataPath, "offline_state.log");
                System.IO.File.AppendAllText(p, $"{System.DateTime.Now:HH:mm:ss} [Offline] {msg}\n");
            }
            catch { }
        }
    }
}
