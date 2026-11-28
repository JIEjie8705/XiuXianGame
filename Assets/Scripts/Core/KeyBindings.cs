using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 按键表（StreamingAssets/按键表_KeyBindings.csv）。
    /// 所有热键集中在这张表里，改 CSV 即可换键（重进 Play 生效），不用重编译。
    /// 同时提供冲突检查：同键且至少一方是「面板」= 硬冲突（同帧抢输入）；全是「交互」= 共用，按距离/上下文触发。
    /// </summary>
    public static class KeyBindings
    {
        public class Row
        {
            public string id, name, keyName, kind, system, note;
            public KeyCode key;
        }

        static List<Row> rows;

        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "按键表_KeyBindings.csv");
            if (!File.Exists(p)) { Debug.LogWarning($"[按键] 找不到 {p}"); return; }

            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 4) continue;

                var key = ParseKey(c[2]);
                if (key == KeyCode.None)
                {
                    Debug.LogWarning($"[按键] 无法识别按键「{c[2].Trim()}」（{c[1].Trim()}）");
                    continue;
                }

                rows.Add(new Row
                {
                    id = c[0].Trim(),
                    name = c[1].Trim(),
                    keyName = c[2].Trim(),
                    key = key,
                    kind = c[3].Trim(),
                    system = c.Length > 4 ? c[4].Trim() : "",
                    note = c.Length > 5 ? c[5].Trim() : "",
                });
            }
            Debug.Log($"[按键] 加载 {rows.Count} 条按键绑定");
        }

        public static KeyCode ParseKey(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return KeyCode.None;
            s = s.Trim();
            if (s.Length == 1 && char.IsDigit(s[0])) s = "Alpha" + s;            // 1..9、0 → Alpha1..Alpha0
            if (s.Equals("Esc", StringComparison.OrdinalIgnoreCase)) s = "Escape";
            if (Enum.TryParse(s, true, out KeyCode k)) return k;
            return KeyCode.None;
        }

        public static bool TryGet(string id, out KeyCode key)
        {
            Ensure();
            foreach (var r in rows) if (r.id == id) { key = r.key; return true; }
            key = KeyCode.None;
            return false;
        }

        /// <summary>取按键；表里没配就返回 fallback（默认 None，不会误触发）。</summary>
        public static KeyCode Get(string id, KeyCode fallback = KeyCode.None)
        {
            return TryGet(id, out var k) ? k : fallback;
        }

        /// <summary>统一的按键判定入口，替换掉散落各处的 Input.GetKeyDown(KeyCode.X)。</summary>
        public static bool Down(string id)
        {
            var k = Get(id);
            return k != KeyCode.None && Input.GetKeyDown(k);
        }

        /// <summary>按住判定（移动键这类需要持续按下的用它）。</summary>
        public static bool Held(string id)
        {
            var k = Get(id);
            return k != KeyCode.None && Input.GetKey(k);
        }

        /// <summary>取按键显示名（给 UI 提示文案用，例如「按 Y 提前/再次召来」）。</summary>
        public static string Label(string id, string fallback = "?")
        {
            Ensure();
            foreach (var r in rows) if (r.id == id) return r.keyName;
            return fallback;
        }

        static bool IsExclusive(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return true;
            return kind.Contains("面板") || kind.Contains("系统");
        }

        /// <summary>
        /// 冲突检查。hard：同键且有「面板/系统」参与（会抢输入，必须改）；
        /// shared：同键但全是「交互」（按距离/上下文触发，允许共用，仅提示）。
        /// </summary>
        public static List<string> CheckConflicts(out List<string> shared)
        {
            Ensure();
            var hard = new List<string>();
            shared = new List<string>();

            for (int i = 0; i < rows.Count; i++)
            {
                for (int j = i + 1; j < rows.Count; j++)
                {
                    if (rows[i].key != rows[j].key) continue;

                    string line = $"{rows[i].keyName}　{rows[i].name}（{rows[i].system}） ↔ {rows[j].name}（{rows[j].system}）";
                    if (IsExclusive(rows[i].kind) || IsExclusive(rows[j].kind)) hard.Add(line);
                    else shared.Add(line);
                }
            }
            return hard;
        }

        /// <summary>启动时跑一遍，结果进 Console 与 Editor.log。</summary>
        public static void Report()
        {
            var hard = CheckConflicts(out var shared);
            if (hard.Count == 0)
                Debug.Log($"[按键] 冲突检查通过：{All.Count} 条绑定，无硬冲突");
            else
                foreach (var l in hard) Debug.LogWarning("[按键] 硬冲突 " + l);

            foreach (var l in shared) Debug.Log("[按键] 共用（按上下文触发） " + l);
        }
    }
}
