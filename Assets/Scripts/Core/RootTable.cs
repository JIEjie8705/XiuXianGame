using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 灵根表（StreamingAssets/灵根表_Root.csv）
    /// 开局灵根决定修炼速度倍率与同系法术伤害加成，改表重启即生效。
    /// </summary>
    public static class RootTable
    {
        public class Row
        {
            public string id;          // 灵根 ID（存进角色档案，读档不变）
            public string name;        // 金灵根 / 雷灵根 / 杂灵根…
            public string desc;
            public XiuXian.Data.Element element = XiuXian.Data.Element.None;
            public float cultSpeed = 1f;       // 修炼速度倍率
            public float elementBonus = 0f;    // 同系伤害加成（0.2 = +20%）
            public int weight = 10;            // 开局抽签权重
            public Color color = Color.white;
        }

        static List<Row> rows;
        static Dictionary<string, Row> byId;

        public static List<Row> All { get { EnsureLoaded(); return rows; } }

        static void EnsureLoaded()
        {
            if (rows != null) return;
            Load();
        }

        /// <summary>改完 CSV 想热更时调用（编辑器调试用）</summary>
        public static void Reload()
        {
            rows = null;
            byId = null;
            EnsureLoaded();
        }

        static void Load()
        {
            rows = new List<Row>();
            byId = new Dictionary<string, Row>();
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "灵根表_Root.csv");
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[灵根] 找不到 {path}，所有角色按无灵根处理");
                    return;
                }
                var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var c = lines[i].Split(',');
                    if (c.Length < 6) continue;

                    var r = new Row
                    {
                        id = c[0].Trim(),
                        name = c[1].Trim(),
                        element = ParseElement(c[2].Trim()),
                        cultSpeed = ParseFloat(c[3], 1f),
                        elementBonus = ParseFloat(c[4], 0f),
                        weight = Mathf.Max(1, (int)ParseFloat(c[5], 10f)),
                        desc = c.Length > 6 ? c[6].Trim() : "",
                        color = c.Length > 7 ? ParseColor(c[7].Trim()) : Color.white,
                    };
                    if (string.IsNullOrEmpty(r.id) || string.IsNullOrEmpty(r.name)) continue;
                    rows.Add(r);
                    byId[r.id] = r;
                }
                Debug.Log($"[灵根] 加载 {rows.Count} 条灵根配置");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[灵根] 读取失败: {e.Message}");
            }
        }

        public static Row Get(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id)) return null;
            return byId.TryGetValue(id, out var r) ? r : null;
        }

        public static Row FindByName(string name)
        {
            EnsureLoaded();
            foreach (var r in rows) if (r.name == name) return r;
            return null;
        }

        /// <summary>按 CSV 权重随机抽一个灵根（新档开局用）</summary>
        public static Row RollRandom()
        {
            EnsureLoaded();
            if (rows.Count == 0) return null;
            int total = 0;
            foreach (var r in rows) total += r.weight;
            int pick = UnityEngine.Random.Range(0, Mathf.Max(1, total));
            foreach (var r in rows)
            {
                pick -= r.weight;
                if (pick < 0) return r;
            }
            return rows[rows.Count - 1];
        }

        /// <summary>修炼速度倍率（配置缺失按 1 倍）</summary>
        public static float CultSpeedMul(string rootId)
        {
            var r = Get(rootId);
            return (r != null && r.cultSpeed > 0f) ? r.cultSpeed : 1f;
        }

        /// <summary>同系伤害加成：灵根元素与攻击元素相同才给；无属性灵根给 35% 的全系小幅加成</summary>
        public static float ElementBonus(string rootId, XiuXian.Data.Element attackElement)
        {
            var r = Get(rootId);
            if (r == null || r.elementBonus <= 0f) return 0f;
            if (r.element == XiuXian.Data.Element.None) return r.elementBonus * 0.35f;
            return r.element == attackElement ? r.elementBonus : 0f;
        }

        static XiuXian.Data.Element ParseElement(string s)
        {
            switch (s)
            {
                case "Metal": return XiuXian.Data.Element.Metal;
                case "Wood": return XiuXian.Data.Element.Wood;
                case "Water": return XiuXian.Data.Element.Water;
                case "Fire": return XiuXian.Data.Element.Fire;
                case "Earth": return XiuXian.Data.Element.Earth;
                case "Lightning": return XiuXian.Data.Element.Lightning;
                case "Wind": return XiuXian.Data.Element.Wind;
                case "Ice": return XiuXian.Data.Element.Ice;
                default: return XiuXian.Data.Element.None;
            }
        }

        static float ParseFloat(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : dft;
        }

        static Color ParseColor(string hex)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c)) return c;
            return Color.white;
        }
    }
}
