using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 安全区表：StreamingAssets/安全区_SafeZone.csv
    /// 表结构：ID,说明,值
    /// 用途：
    ///   1) safe_radius 以内的玩家不被野外怪主动仇恨（新手村中心不刷脸开打）；
    ///   2) 进游戏后 grace_seconds 秒内全图野外怪不主动仇恨（读档/传送落点兜底）。
    /// 只对 respectsSafeZone=true 的怪生效（目前只有 GameManager 按角色表生成的野外怪），
    /// 副本、秘境、爬塔、妖潮的怪不受影响。
    /// </summary>
    public static class SafeZone
    {
        static Dictionary<string, float> vals;
        static float graceUntil;

        public static int Count { get { Ensure(); return vals.Count; } }

        public static float Value(string id, float fallback)
        {
            Ensure();
            float v;
            if (vals.TryGetValue(id, out v)) return v;
            return fallback;
        }

        public static float Radius { get { return Value("safe_radius", 10f); } }

        /// <summary>世界坐标是否落在安全区圆圈内（只看 XZ 平面）</summary>
        public static bool IsProtected(Vector3 worldPos)
        {
            float r = Radius;
            if (r <= 0f) return false;
            float dx = worldPos.x - Value("safe_center_x", 0f);
            float dz = worldPos.z - Value("safe_center_z", 0f);
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>开局免仇恨剩余时间是否有效</summary>
        public static bool InGrace
        {
            get { return graceUntil > 0f && Time.time < graceUntil; }
        }

        /// <summary>开局起算免仇恨计时（GameManager 生成野外怪时调用一次）</summary>
        public static void StartGrace()
        {
            float g = Value("grace_seconds", 0f);
            graceUntil = g > 0f ? Time.time + g : 0f;
            Debug.Log($"[安全区] 开局免仇恨 {g:F1} 秒，安全半径 {Radius:F1}");
        }

        public static void Reload()
        {
            vals = null;
            Ensure();
        }

        static void Ensure()
        {
            if (vals == null) Load();
        }

        static void Load()
        {
            vals = new Dictionary<string, float>(System.StringComparer.Ordinal);
            string p = Path.Combine(Application.streamingAssetsPath, "安全区_SafeZone.csv");
            if (!File.Exists(p))
            {
                Debug.LogWarning($"[安全区] 找不到 {p}，按 0 半径 / 0 免仇恨处理");
                return;
            }

            var lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            int bad = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 3) { bad++; continue; }
                float v;
                if (!float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { bad++; continue; }
                vals[c[0].Trim()] = v;
            }
            Debug.Log($"[安全区] 加载 {vals.Count} 项" + (bad > 0 ? $"，跳过 {bad} 行" : ""));
        }

        public static void Report()
        {
            Ensure();
            Debug.Log($"[安全区] 安全半径 {Radius:F1}、中心 ({Value("safe_center_x", 0f):F1},{Value("safe_center_z", 0f):F1})、开局免仇恨 {Value("grace_seconds", 0f):F1}s，来源 安全区_SafeZone.csv");
        }
    }
}
