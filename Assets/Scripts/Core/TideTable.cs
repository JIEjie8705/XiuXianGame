using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>妖潮中的一波配置（一行 = 一波）</summary>
    public class TideWave
    {
        public int wave = 1;
        public string monster = "";
        public int count = 1;
        public float hpMul = 1f;        // 血量倍率（在角色表基础上缩放，避免照搬野外数值）
        public float atkMul = 1f;
        public float radius = 12f;      // 绕玩家生成半径
        public float gap = 3f;          // 本波清完到下一波的间隔
        public float eliteChance = 0.1f;
        public int levelBonus = 0;
        public bool isBoss = false;
        public long rewardStones = 0;
        public string desc = "";
    }

    /// <summary>妖潮节奏与奖励配置</summary>
    public class TideConfig
    {
        public float autoFirstDelay = 180f;
        public bool manualOnly = false;
        public float daySeconds = 240f;
        public float warnSeconds = 15f;
        public float nightFade = 1.2f;
        public float nightAlpha = 0.45f;
        public float waveGap = 3f;
        public float clearCooldown = 120f;
        public float waveTimeout = 150f;
        public long rewardStones = 200;
        public string rewardItem = "";
        public int rewardItemCount = 1;
    }

    /// <summary>
    /// 妖潮表读取（StreamingAssets/妖潮表_Tide.csv + 妖潮周期_TideCycle.csv）。
    /// 改表重启即生效；GM 面板的“重载CSV配置”也会顺带重载。
    /// </summary>
    public static class TideTable
    {
        public const string WaveFile = "妖潮表_Tide.csv";
        public const string CycleFile = "妖潮周期_TideCycle.csv";

        static List<TideWave> waves;
        static TideConfig cfg;

        public static List<TideWave> Waves { get { Ensure(); return waves; } }
        public static TideConfig Config { get { Ensure(); return cfg; } }

        public static void Reload()
        {
            waves = null;
            cfg = null;
            Ensure();
        }

        static void Ensure()
        {
            if (waves != null && cfg != null) return;
            LoadWaves();
            LoadConfig();
        }

        static void LoadWaves()
        {
            waves = new List<TideWave>();
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, WaveFile);
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[妖潮] 找不到 {path}，本次运行不启用妖潮");
                    return;
                }
                var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i].TrimStart('\uFEFF');
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var c = line.Split(',');
                    if (c.Length < 11) continue;

                    var w = new TideWave();
                    w.wave = Mathf.Max(1, (int)Num(c[0], 1f));
                    w.monster = c[1].Trim();
                    w.count = Mathf.Max(1, (int)Num(c[2], 1f));
                    w.hpMul = Mathf.Max(0.01f, Num(c[3], 1f));
                    w.atkMul = Mathf.Max(0.01f, Num(c[4], 1f));
                    w.radius = Mathf.Max(1f, Num(c[5], 12f));
                    w.gap = Mathf.Max(0f, Num(c[6], 3f));
                    w.eliteChance = Mathf.Clamp01(Num(c[7], 0.1f));
                    w.levelBonus = (int)Num(c[8], 0f);
                    w.isBoss = Num(c[9], 0f) > 0.5f;
                    w.rewardStones = (long)Num(c[10], 0f);
                    w.desc = c.Length > 11 ? c[11].Trim() : "";
                    if (string.IsNullOrEmpty(w.monster)) continue;
                    waves.Add(w);
                }
                waves.Sort((a, b) => a.wave.CompareTo(b.wave));
                Debug.Log($"[妖潮] 读取 {waves.Count} 波配置（{WaveFile}）");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[妖潮] {WaveFile} 读取失败: {e.Message}");
            }
        }

        static void LoadConfig()
        {
            cfg = new TideConfig();
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, CycleFile);
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[妖潮] 找不到 {path}，使用默认节奏");
                    return;
                }
                var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i].TrimStart('\uFEFF');
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var c = line.Split(',');
                    if (c.Length < 2) continue;
                    string key = c[0].Trim();
                    string val = c[1].Trim();
                    switch (key)
                    {
                        case "autoFirstDelay": cfg.autoFirstDelay = Num(val, cfg.autoFirstDelay); break;
                        case "manualOnly": cfg.manualOnly = Num(val, 0f) > 0.5f; break;
                        case "daySeconds": cfg.daySeconds = Num(val, cfg.daySeconds); break;
                        case "warnSeconds": cfg.warnSeconds = Num(val, cfg.warnSeconds); break;
                        case "nightFade": cfg.nightFade = Mathf.Max(0.05f, Num(val, cfg.nightFade)); break;
                        case "nightAlpha": cfg.nightAlpha = Mathf.Clamp01(Num(val, cfg.nightAlpha)); break;
                        case "waveGap": cfg.waveGap = Num(val, cfg.waveGap); break;
                        case "clearCooldown": cfg.clearCooldown = Num(val, cfg.clearCooldown); break;
                        case "waveTimeout": cfg.waveTimeout = Num(val, cfg.waveTimeout); break;
                        case "rewardStones": cfg.rewardStones = (long)Num(val, (float)cfg.rewardStones); break;
                        case "rewardItem": cfg.rewardItem = val; break;
                        case "rewardItemCount": cfg.rewardItemCount = Mathf.Max(0, (int)Num(val, 1f)); break;
                    }
                }
                Debug.Log($"[妖潮] 节奏配置已加载（{CycleFile}）");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[妖潮] {CycleFile} 读取失败: {e.Message}");
            }
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            float v;
            if (float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return dft;
        }
    }
}
