using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 玩家可见文案表（StreamingAssets/文案表_Text.csv）。
    /// 用法：TextTable.Get("SAVE_Ok") 或 TextTable.Format("DUNGEON_NeedEntrance", "走近…按 {0}", key)。
    /// 表里找不到就退回调用处传的 fallback，保证删表/漏行也不会出现空提示。
    /// 支持中英两列，SwitchLanguage 切换后立即生效（英文列为空时回退中文）。
    /// </summary>
    public static class TextTable
    {
        public class Row
        {
            public string id, cn, en;
        }

        static List<Row> rows;
        static bool english;

        public static List<Row> All { get { Ensure(); return rows; } }
        public static bool IsEnglish => english;

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "文案表_Text.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[文案] 找不到 {p}"); return; }

            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 2) continue;
                rows.Add(new Row
                {
                    id = c[0].Trim(),
                    cn = c[1].Trim(),
                    en = c.Length > 2 ? c[2].Trim() : "",
                });
            }
            Debug.Log($"[文案] 加载 {rows.Count} 条文案");
        }

        public static void SetLanguage(bool en)
        {
            english = en;
            Debug.Log($"[文案] 语言切换为 {(en ? "英文" : "中文")}");
        }

        public static string Get(string id, string fallback = null)
        {
            Ensure();
            foreach (var r in rows)
            {
                if (r.id != id) continue;
                var txt = english && !string.IsNullOrEmpty(r.en) ? r.en : r.cn;
                return string.IsNullOrEmpty(txt) ? (fallback ?? id) : txt;
            }
            return fallback ?? id;
        }

        /// <summary>带占位符的文案：Format("DUNGEON_NeedEntrance", "走近…按 {0}", keyLabel)。</summary>
        public static string Format(string id, string fallback, params object[] args)
        {
            string tpl = Get(id, fallback);
            if (args == null || args.Length == 0) return tpl;
            try { return string.Format(tpl, args); }
            catch { return tpl; }   // 占位符和参数对不上时不要让提示直接炸掉
        }

        public static void Report() { Ensure(); }
    }
}
