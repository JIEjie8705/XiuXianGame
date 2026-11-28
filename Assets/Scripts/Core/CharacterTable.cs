using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 角色表一行（怪物 / Boss / NPC 共用）
    /// 表格：Assets/StreamingAssets/角色表_Character.csv
    /// </summary>
    public class CharacterRow
    {
        public string id = "";
        public string name = "";
        public string category = "";     // 野外怪 / 子图怪 / 子图Boss / 副本怪 / 副本Boss / 副本小怪 / 任务NPC / 商店NPC / 功能NPC / 长老NPC
        public string modelPath = "";    // Assets/... 空表示用胶囊占位
        public float bodyScale = 1f;     // 体型倍率（1.0 = 角色标准身高 1.9 米）
        public int level = 1;
        public float hp = 100f;
        public float atk = 10f;
        public float def = 0f;
        public float moveSpeed = 2f;
        public long exp = 0;
        public string dropTableId = "";
        public string region = "";       // 新手村 / 寒潭冰谷 / 熔岩地穴 / 妖兽洞窟 / 幽冥地宫
        public int count = 1;
        public float x, y, z;
        public float respawn = 15f;
        public string function = "talk"; // talk / shop / craft / quest
        public string dialogue = "";
        public string param = "";        // 任务链 ID，多个用 | 分隔
        public string desc = "";
        public XiuXian.Data.Element element = XiuXian.Data.Element.None;   // 五行属性

        public bool IsNpc { get { return category.EndsWith("NPC"); } }
        public bool IsBoss { get { return category.Contains("Boss"); } }
    }

    /// <summary>
    /// 角色表加载器：全项目所有角色（野外怪、子图怪、图主、副本怪、NPC）的唯一数据源。
    /// 改 CSV 重启即生效，不用碰代码。
    /// </summary>
    public static class CharacterTable
    {
        public const string FileName = "角色表_Character.csv";

        private static List<CharacterRow> rows;
        private static bool loaded;

        private static void Ensure()
        {
            if (loaded) return;
            loaded = true;
            rows = new List<CharacterRow>();

            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, FileName);
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning($"[角色表] 找不到 {FileName}");
                    return;
                }
                var lines = System.IO.File.ReadAllLines(path);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var c = lines[i].Split(',');
                    if (c.Length < 18) continue;

                    var r = new CharacterRow();
                    r.id = c[0].Trim();
                    r.name = c[1].Trim();
                    r.category = c[2].Trim();
                    r.modelPath = c[3].Trim();
                    r.bodyScale = ParseF(c[4], 1f);
                    r.level = Mathf.Max(1, (int)ParseF(c[5], 1f));
                    r.hp = ParseF(c[6], 100f);
                    r.atk = ParseF(c[7], 10f);
                    r.def = ParseF(c[8], 0f);
                    r.moveSpeed = ParseF(c[9], 2f);
                    r.exp = (long)ParseF(c[10], 0f);
                    r.dropTableId = c[11].Trim();
                    r.region = c[12].Trim();
                    r.count = Mathf.Max(1, (int)ParseF(c[13], 1f));
                    r.x = ParseF(c[14], 0f);
                    r.y = ParseF(c[15], 0f);
                    r.z = ParseF(c[16], 0f);
                    r.respawn = ParseF(c[17], 15f);
                    if (c.Length > 18) r.function = Safe(c[18], "talk");
                    if (c.Length > 19) r.dialogue = c[19].Trim();
                    if (c.Length > 20) r.param = c[20].Trim();
                    if (c.Length > 21) r.desc = c[21].Trim();
                    if (c.Length > 22) r.element = XiuXian.Combat.ElementSystem.Parse(c[22]);

                    if (!string.IsNullOrEmpty(r.name)) rows.Add(r);
                }
                Debug.Log($"[角色表] 已载入 {rows.Count} 个角色（{FileName}）");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[角色表] 读取失败: {e.Message}");
            }
        }

        private static string Safe(string s, string def)
        {
            s = (s ?? "").Trim();
            return string.IsNullOrEmpty(s) ? def : s;
        }

        private static float ParseF(string s, float def)
        {
            float v;
            if (!string.IsNullOrEmpty(s) && float.TryParse(s.Trim(), out v)) return v;
            return def;
        }

        public static List<CharacterRow> All { get { Ensure(); return rows; } }

        /// <summary>按名字找第一个匹配行（同名多处时用于取模型/体型）</summary>
        public static CharacterRow Get(string name)
        {
            Ensure();
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var r in rows) if (r.name == name) return r;
            return null;
        }

        /// <summary>按名字 + 区域精确定位（同名怪在不同图数值不同时用这个）</summary>
        public static CharacterRow Get(string name, string region)
        {
            Ensure();
            foreach (var r in rows) if (r.name == name && r.region == region) return r;
            return Get(name);
        }

        /// <summary>取某个区域里某一类角色（类别前缀匹配，如 "子图怪"、"NPC"）</summary>
        public static List<CharacterRow> InRegion(string region, string categoryPrefix)
        {
            Ensure();
            var list = new List<CharacterRow>();
            foreach (var r in rows)
            {
                if (r.region != region) continue;
                if (!string.IsNullOrEmpty(categoryPrefix) && !r.category.Contains(categoryPrefix)) continue;
                list.Add(r);
            }
            return list;
        }

        /// <summary>取某个区域的全部角色</summary>
        public static List<CharacterRow> InRegion(string region) => InRegion(region, null);

        /// <summary>模型路径（空 = 用胶囊占位）</summary>
        public static string GetModelPath(string name)
        {
            var r = Get(name);
            return r != null ? r.modelPath : "";
        }

        /// <summary>体型倍率（1.0 = 标准身高）</summary>
        public static float GetBodyScale(string name)
        {
            var r = Get(name);
            return r != null && r.bodyScale > 0f ? r.bodyScale : 1f;
        }

        /// <summary>任务链 ID（| 分隔）</summary>
        public static string[] GetQuestIds(string name)
        {
            var r = Get(name);
            if (r == null || string.IsNullOrEmpty(r.param)) return new string[0];
            return r.param.Split('|');
        }
    }
}
