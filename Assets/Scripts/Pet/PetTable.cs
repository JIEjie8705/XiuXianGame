using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Pet
{
    /// <summary>
    /// 灵兽表（StreamingAssets/灵兽表_Pet.csv）。
    /// 所有灵兽的名称/品阶/捕捉来源/成长数值全部在这张表里，改表重进 Play 生效，代码里不写死任何一只兽。
    /// </summary>
    public static class PetTable
    {
        public class Row
        {
            public string id;              // 灵兽ID（PS001）
            public string name;            // 灵兽名
            public string tier;            // 品阶（凡兽/灵兽/仙兽）
            public string source;          // 捕捉来源＝角色表里的怪物名
            public float captureChance;    // 每击杀一次触发捕捉判定的成功率（0~1）
            public float baseHealth;
            public float baseAttack;
            public float baseDefense;
            public float moveSpeed;
            public float attackInterval;
            public float attackRange;
            public float followDistance;
            public float growth;           // 成长倍率：每级提升比例
            public Element element;
            public string colorHex;        // 主色 #RRGGBB
            public string sizeScale;       // 体型倍率（字符串形式，兼容 0.8 这类小数）
            public string skill;           // 灵兽技（显示用，未做技能逻辑时只作说明）
            public string desc;

            public Color BodyColor
            {
                get
                {
                    Color c;
                    if (!string.IsNullOrEmpty(colorHex) && ColorUtility.TryParseHtmlString(colorHex, out c)) return c;
                    return new Color(0.55f, 0.62f, 0.72f, 1f);
                }
            }

            /// <summary>体型倍率：空/非法退回 1.0</summary>
            public float SizeMul
            {
                get
                {
                    float v;
                    if (float.TryParse(sizeScale, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0f) return v;
                    return 1f;
                }
            }
        }

        static List<Row> rows;
        static Dictionary<string, Row> bySource;
        static Dictionary<string, Row> byId;

        public static List<Row> All { get { Ensure(); return rows; } }

        static void Ensure() { if (rows == null) Load(); }
        public static void Reload() { rows = null; Ensure(); }

        static void Load()
        {
            rows = new List<Row>();
            bySource = new Dictionary<string, Row>();
            byId = new Dictionary<string, Row>();

            string p = Path.Combine(Application.streamingAssetsPath, "灵兽表_Pet.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning("[灵兽] 找不到 " + p);
                return;
            }

            string[] lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                string[] c = lines[i].Split(',');
                if (c.Length < 13) continue;

                var r = new Row
                {
                    id = c[0].Trim(),
                    name = c[1].Trim(),
                    tier = c[2].Trim(),
                    source = c[3].Trim(),
                    captureChance = F(c[4], 0.05f),
                    baseHealth = F(c[5], 200f),
                    baseAttack = F(c[6], 10f),
                    baseDefense = F(c[7], 5f),
                    moveSpeed = F(c[8], 4f),
                    attackInterval = F(c[9], 1.6f),
                    attackRange = F(c[10], 2.2f),
                    followDistance = F(c[11], 2.6f),
                    growth = F(c[12], 1f),
                    element = ParseElement(c.Length > 13 ? c[13] : ""),
                    colorHex = c.Length > 14 ? c[14].Trim() : "",
                    sizeScale = c.Length > 15 ? c[15].Trim() : "1",
                    skill = c.Length > 16 ? c[16].Trim() : "",
                    desc = c.Length > 17 ? c[17].Trim() : "",
                };

                rows.Add(r);
                if (!string.IsNullOrEmpty(r.source) && !bySource.ContainsKey(r.source)) bySource[r.source] = r;
                if (!string.IsNullOrEmpty(r.id) && !byId.ContainsKey(r.id)) byId[r.id] = r;
            }

            Debug.Log($"[灵兽] 加载 {rows.Count} 只灵兽，可捕捉来源 {bySource.Count} 种");
        }

        public static Row BySource(string monsterName)
        {
            Ensure();
            if (string.IsNullOrEmpty(monsterName)) return null;
            Row r;
            return bySource.TryGetValue(monsterName, out r) ? r : null;
        }

        public static Row Get(string id)
        {
            Ensure();
            if (string.IsNullOrEmpty(id)) return null;
            Row r;
            return byId.TryGetValue(id, out r) ? r : null;
        }

        static float F(string s, float fb)
        {
            float v;
            return float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fb;
        }

        static Element ParseElement(string s)
        {
            switch ((s ?? "").Trim())
            {
                case "金": return Element.Metal;
                case "木": return Element.Wood;
                case "水": return Element.Water;
                case "火": return Element.Fire;
                case "土": return Element.Earth;
                case "雷": return Element.Lightning;
                case "风": return Element.Wind;
                case "冰": return Element.Ice;
                default: return Element.None;
            }
        }
    }
}
