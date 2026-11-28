using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>精英怪词缀类型。新增类型时在 EliteAffix.cs 里补一条分支即可。</summary>
    public enum EliteKind
    {
        LifeSteal,  // 吸血：命中回复伤害的一定比例
        Rage,       // 狂暴：残血时攻击力提升
        Tough,      // 坚韧：受到伤害减免
        Haste,      // 疾行：移动速度提升
        Split,      // 分裂：死亡时分裂出小怪
    }

    public class EliteAffixDef
    {
        public string id;
        public string name;
        public string desc;
        public EliteKind kind;
        public float value;
        public int weight = 10;
        public int minLevel = 1;
        public Color color = Color.white;
    }

    /// <summary>
    /// 精英词缀表（StreamingAssets/词缀表_Elite.csv）
    /// 列：id,name,type,value,weight,minLevel,desc,color
    /// 精英怪按权重抽 1~2 条词缀，数值全部来自表，改表重启即生效。
    /// </summary>
    public static class EliteAffixTable
    {
        static List<EliteAffixDef> rows;
        static Dictionary<string, EliteAffixDef> byId;

        public static List<EliteAffixDef> All { get { EnsureLoaded(); return rows; } }

        static void EnsureLoaded()
        {
            if (rows != null) return;
            Load();
        }

        public static void Reload()
        {
            rows = null;
            byId = null;
            EnsureLoaded();
        }

        static void Load()
        {
            rows = new List<EliteAffixDef>();
            byId = new Dictionary<string, EliteAffixDef>();
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "词缀表_Elite.csv");
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[词缀] 找不到 {path}，本次运行不生成精英词缀");
                    return;
                }
                var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var c = lines[i].Split(',');
                    if (c.Length < 6) continue;

                    var d = new EliteAffixDef
                    {
                        id = c[0].Trim(),
                        name = c[1].Trim(),
                        kind = ParseKind(c[2].Trim()),
                        value = ParseFloat(c[3], 0f),
                        weight = Mathf.Max(1, (int)ParseFloat(c[4], 10f)),
                        minLevel = Mathf.Max(1, (int)ParseFloat(c[5], 1f)),
                        desc = c.Length > 6 ? c[6].Trim() : "",
                        color = c.Length > 7 ? ParseColor(c[7].Trim()) : Color.white,
                    };
                    if (string.IsNullOrEmpty(d.id) || string.IsNullOrEmpty(d.name)) continue;
                    rows.Add(d);
                    byId[d.id] = d;
                }
                Debug.Log($"[词缀] 加载 {rows.Count} 条精英词缀配置");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[词缀] 读取失败: {e.Message}");
            }
        }

        public static EliteAffixDef Get(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id)) return null;
            return byId.TryGetValue(id, out var d) ? d : null;
        }

        /// <summary>按等级与权重抽 count 条不重复词缀</summary>
        public static List<EliteAffixDef> Roll(int level, int count)
        {
            EnsureLoaded();
            var result = new List<EliteAffixDef>();
            if (rows.Count == 0 || count <= 0) return result;

            var pool = new List<EliteAffixDef>();
            foreach (var d in rows) if (level >= d.minLevel) pool.Add(d);
            if (pool.Count == 0) return result;

            for (int n = 0; n < count && pool.Count > 0; n++)
            {
                int total = 0;
                foreach (var d in pool) total += d.weight;
                int pick = UnityEngine.Random.Range(0, Mathf.Max(1, total));
                foreach (var d in pool)
                {
                    pick -= d.weight;
                    if (pick < 0) { result.Add(d); pool.Remove(d); break; }
                }
            }
            return result;
        }

        static EliteKind ParseKind(string s)
        {
            switch (s.ToLower())
            {
                case "lifesteal": return EliteKind.LifeSteal;
                case "rage": return EliteKind.Rage;
                case "tough": return EliteKind.Tough;
                case "haste": return EliteKind.Haste;
                case "split": return EliteKind.Split;
                default: return EliteKind.Tough;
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
