using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XiuXian.Data
{
    /// <summary>
    /// 职业表（StreamingAssets/职业表_Class.csv）一条记录：
    /// 职业名、对应枚举、初始技能ID、初始属性、角色模型。
    /// 加新职业只要在表里加一行，不用改代码（枚举里没有对应值时按剑修处理）。
    /// </summary>
    public class ClassRow
    {
        public int id;
        public string className = "剑修";
        public string desc = "";
        public string enumName = "Swordsman";
        public List<int> initialSkills = new List<int>();
        public float hp = 200f;
        public float mp = 80f;
        public float atk = 18f;
        public float def = 10f;
        public float speed = 5f;
        public string modelPath = "";

        public string SkillSummary()
        {
            if (initialSkills.Count == 0) return "无";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < initialSkills.Count && i < 10; i++)
            {
                if (i > 0) sb.Append(" ");
                sb.Append(initialSkills[i]);
            }
            return sb.ToString();
        }
    }

    public static class ClassTable
    {
        static List<ClassRow> rows;

        public const string NewClassKey = "XiuXian_NewCharClassId";

        public static List<ClassRow> Rows()
        {
            if (rows != null) return rows;
            rows = new List<ClassRow>();
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "职业表_Class.csv");
                if (!File.Exists(path))
                {
                    Debug.LogWarning("[职业] 找不到 职业表_Class.csv，按默认剑修处理");
                    return rows;
                }

                var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var cols = lines[i].Split(',');
                    if (cols.Length < 20) continue;

                    var r = new ClassRow();
                    r.id = ParseInt(cols[0]);
                    r.className = cols[1].Trim();
                    r.desc = cols[2].Trim();
                    r.enumName = cols[3].Trim();
                    for (int k = 4; k <= 13; k++)
                    {
                        int sid = ParseInt(cols[k]);
                        if (sid > 0) r.initialSkills.Add(sid);
                    }
                    r.hp = ParseFloat(cols[14]);
                    r.mp = ParseFloat(cols[15]);
                    r.atk = ParseFloat(cols[16]);
                    r.def = ParseFloat(cols[17]);
                    r.speed = ParseFloat(cols[18]);
                    r.modelPath = cols[19].Trim();
                    rows.Add(r);
                }
                Debug.Log($"[职业] 已载入 {rows.Count} 个职业：" +
                          string.Join("、", rows.ConvertAll(x => x.className)));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[职业] 职业表读取失败：" + e.Message);
            }
            return rows;
        }

        static int ParseInt(string s)
        {
            int v = 0;
            int.TryParse((s ?? "").Trim(), out v);
            return v;
        }

        static float ParseFloat(string s)
        {
            float v = 0f;
            float.TryParse((s ?? "").Trim(), out v);
            return v;
        }

        public static ClassRow ById(int id)
        {
            var list = Rows();
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id) return list[i];
            return list.Count > 0 ? list[0] : null;
        }

        public static ClassRow ByEnumName(string enumName)
        {
            var list = Rows();
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i].enumName, enumName, System.StringComparison.OrdinalIgnoreCase))
                    return list[i];
            return null;
        }

        /// <summary>表里的枚举名 → CharacterClass；表里写了不认识的枚举名就当剑修</summary>
        public static CharacterClass ToClass(string enumName)
        {
            switch ((enumName ?? "").Trim())
            {
                case "Mage": return CharacterClass.Mage;
                case "Body": return CharacterClass.Body;
                case "Alchemist": return CharacterClass.Alchemist;
                case "Talisman": return CharacterClass.Talisman;
                default: return CharacterClass.Swordsman;
            }
        }

        public static void ClearCache() { rows = null; }
    }
}
