using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.Gacha
{
    /// <summary>
    /// 缘签 / 灵玉 的游戏内产出。
    /// 全部触发点与数量写在 抽奖产出_GachaIncome.csv，改表重进 Play 即生效。
    /// 周期限额（day/week/month/once）记在 gacha.incomeLog，重开存档仍生效。
    /// </summary>
    public static class GachaIncome
    {
        /// <summary>
        /// 结算一次产出。targetKey 用于 once 类（如副本ID）区分对象。
        /// 返回本次发放成功的条目数。
        /// </summary>
        public static int Award(string trigger, string targetKey = "", bool quiet = true)
        {
            var gm = GameManager.Instance;
            if (gm == null) return 0;
            if (gm.gacha == null) gm.gacha = new GachaState();
            var st = gm.gacha;
            if (st.incomeLog == null) st.incomeLog = new List<string>();

            var player = gm.GetPlayer();
            var stats = player != null ? player.GetComponent<XiuXian.Character.CharacterStats>() : null;

            var granted = new List<string>();
            foreach (var row in GachaIncomeTable.All)
            {
                if (row.trigger != trigger) continue;
                if (row.amount <= 0) continue;

                string key = row.id + "|" + CycleKey(row.cycle, targetKey);
                int used = Used(st.incomeLog, key);
                if (row.cap > 0 && used >= row.cap) continue;
                if (row.currency == "TICKET")
                {
                    st.tickets += row.amount;
                }
                else if (row.currency == "JADE")
                {
                    if (stats == null) continue;
                    stats.profile.jade += row.amount;
                }
                else
                {
                    Debug.LogWarning($"[抽奖] 产出 {row.id} 货币类型未知：{row.currency}");
                    continue;
                }
                Bump(st.incomeLog, key);
                granted.Add($"{Short(row.currency)}+{row.amount}");
            }

            if (granted.Count == 0) return 0;
            if (stats != null) stats.OnStatsChanged?.Invoke();
            gm.AutoSave();

            string text = string.Join(" ", granted);
            Debug.Log($"[抽奖] 产出 {trigger}{(string.IsNullOrEmpty(targetKey) ? "" : "(" + targetKey + ")")}：{text}");
            if (!quiet && XiuXian.UI.UIManager.Instance != null)
                XiuXian.UI.UIManager.Instance.ShowNotification($"仙缘所得：{text}");
            return granted.Count;
        }

        static string Short(string currency)
        {
            return currency == "TICKET" ? "缘签" : currency == "JADE" ? "灵玉" : currency;
        }

        static int Used(List<string> log, string key)
        {
            string p = key + "|";
            foreach (var e in log)
            {
                if (e == null || !e.StartsWith(p, StringComparison.Ordinal)) continue;
                int v;
                string tail = e.Substring(p.Length);
                if (int.TryParse(tail, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            }
            return 0;
        }

        static void Bump(List<string> log, string key)
        {
            string p = key + "|";
            for (int i = 0; i < log.Count; i++)
            {
                if (log[i] == null || !log[i].StartsWith(p, StringComparison.Ordinal)) continue;
                int v;
                if (int.TryParse(log[i].Substring(p.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                {
                    log[i] = p + (v + 1).ToString(CultureInfo.InvariantCulture);
                    return;
                }
            }
            log.Add(p + "1");
        }

        /// <summary>周期键：day=yyyy-MM-dd，week=yyyy-Www，month=yyyy-MM，once=once。</summary>
        public static string CycleKey(string cycle, string targetKey)
        {
            var now = DateTime.Now;
            switch ((cycle ?? "").ToLowerInvariant())
            {
                case "week":
                    int wy;
                    int wk = IsoWeek(now, out wy);
                    return $"{wy}-W{wk:00}";
                case "month":
                    return now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                case "once":
                    return "once" + (string.IsNullOrEmpty(targetKey) ? "" : "-" + targetKey);
                default:
                    return now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>手算 ISO 周（避免依赖 .NET 5 的 ISOWeek，老版本 Mono 未必有）。</summary>
        static int IsoWeek(DateTime d, out int year)
        {
            int dow = d.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)d.DayOfWeek;
            var thursday = d.AddDays(4 - dow);
            year = thursday.Year;
            var jan4 = new DateTime(year, 1, 4);
            int jdow = jan4.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)jan4.DayOfWeek;
            var firstThursday = jan4.AddDays(4 - jdow);
            return 1 + (int)((thursday - firstThursday).TotalDays / 7);
        }

        /// <summary>产出总览，供 GM 与面板展示。</summary>
        public static string Report()
        {
            var gm = GameManager.Instance;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"产出表 {GachaIncomeTable.Count} 条 · 缘签 {gm?.gacha?.tickets ?? 0}");
            foreach (var row in GachaIncomeTable.All)
            {
                int used = gm?.gacha?.incomeLog != null ? Used(gm.gacha.incomeLog, row.id + "|" + CycleKey(row.cycle, "")) : 0;
                sb.AppendLine($"{row.id} {row.trigger} {Short(row.currency)}+{row.amount}/{row.cycle} 上限{row.cap} 本期已{used}");
            }
            return sb.ToString();
        }
    }
}
