using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>音频表_Audio.csv 的一行配置</summary>
    public class AudioRow
    {
        public string id;
        public string key;      // 代码里用的用途键
        public bool isBgm;
        public string wave;     // sine / square / triangle / noise / sweep / chord
        public float freq;
        public float freqEnd;
        public float duration;
        public float volume;
        public string desc;
    }

    /// <summary>
    /// 程序化音频系统：项目里没有任何 wav/mp3 素材，所有音效按
    /// 音频表_Audio.csv 的波形/频率/时长在运行时现场合成 AudioClip，
    /// 所以不依赖资源文件也能出声。改 CSV 重启即生效。
    /// 主音量统一由 GameSettings 控制 AudioListener.volume，这里不再单独缩放。
    /// </summary>
    public static class AudioSystem
    {
        public const string TableFile = "音频表_Audio.csv";
        const int SampleRate = 44100;
        const int SfxSourceCount = 10;

        static List<AudioRow> rows;
        static Dictionary<string, AudioRow> byKey;
        static Dictionary<string, AudioClip> clips;
        static Dictionary<string, float> lastPlay;
        static AudioSource[] sfx;
        static AudioSource bgm;
        static GameObject root;
        static int rr;
        static string currentBgm;
        static bool warnedMissing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            LoadTable();
        }

        static float Num(string s, float dft)
        {
            if (string.IsNullOrEmpty(s)) return dft;
            float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v);
            return v;
        }

        /// <summary>读音频表（可运行期重复调用，会清空已生成片段的缓存）</summary>
        public static void LoadTable()
        {
            rows = new List<AudioRow>();
            byKey = new Dictionary<string, AudioRow>();
            clips = new Dictionary<string, AudioClip>();
            lastPlay = new Dictionary<string, float>();
            currentBgm = null;

            string path = Path.Combine(Application.streamingAssetsPath, TableFile);
            try
            {
                if (File.Exists(path))
                {
                    var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
                    for (int i = 1; i < lines.Length; i++)
                    {
                        var c = lines[i].TrimStart('\uFEFF').Split(',');
                        if (c.Length < 8) continue;
                        var r = new AudioRow();
                        r.id = c[0].Trim();
                        r.key = c[1].Trim();
                        if (string.IsNullOrEmpty(r.key)) continue;
                        string kind = c[2].Trim().ToLower();
                        r.isBgm = kind.Contains("音乐") || kind == "bgm";
                        r.wave = c[3].Trim().ToLower();
                        r.freq = Num(c[4], 440f);
                        r.freqEnd = Num(c[5], 0f);
                        r.duration = Mathf.Clamp(Num(c[6], 0.2f), 0.03f, 20f);
                        r.volume = Mathf.Clamp01(Num(c[7], 0.7f));
                        r.desc = c.Length > 8 ? c[8].Trim() : "";
                        rows.Add(r);
                        byKey[r.key] = r;
                    }
                    Debug.Log($"[音频] 音频表加载 {rows.Count} 条");
                }
                else
                {
                    Debug.LogWarning($"[音频] 找不到 {path}，改用内置兜底音效");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[音频] 音频表读取失败：{e.Message}");
            }

            if (byKey.Count == 0) BuildFallback();
        }

        /// <summary>CSV 缺失时的最小可用音效，保证游戏不哑</summary>
        static void BuildFallback()
        {
            AddFallback("ui_click", "square", 880f, 0f, 0.06f, 0.35f);
            AddFallback("hit", "noise", 700f, 340f, 0.10f, 0.7f);
            AddFallback("hurt", "square", 240f, 120f, 0.16f, 0.6f);
            AddFallback("kill", "sweep", 480f, 900f, 0.22f, 0.7f);
            AddFallback("pickup", "sine", 700f, 1100f, 0.12f, 0.55f);
            AddFallback("levelup", "sweep", 500f, 1400f, 0.55f, 0.85f);
            AddFallback("achieve", "sweep", 900f, 1500f, 0.45f, 0.8f);
            AddFallback("bgm_menu", "chord", 220f, 0f, 12f, 0.32f, true);
            AddFallback("bgm_field", "chord", 196f, 0f, 14f, 0.28f, true);
            Debug.Log($"[音频] 使用内置兜底音效 {byKey.Count} 条");
        }

        static void AddFallback(string key, string wave, float f0, float f1, float dur, float vol, bool bgmToo = false)
        {
            var r = new AudioRow
            {
                id = "FALLBACK_" + key, key = key, wave = wave, freq = f0, freqEnd = f1,
                duration = dur, volume = vol, desc = "兜底", isBgm = bgmToo,
            };
            rows.Add(r);
            byKey[key] = r;
        }

        // ================= 播放 =================

        public static void Play(string key)
        {
            Play(key, 1f);
        }

        /// <summary>播放一个音效（同名自动节流，避免群怪同时命中爆音）</summary>
        public static void Play(string key, float volumeScale)
        {
            if (!Application.isPlaying) return;
            if (byKey == null) LoadTable();

            AudioRow row = byKey.TryGetValue(key, out var r) ? r : null;
            if (row == null)
            {
                if (!warnedMissing)
                {
                    warnedMissing = true;
                    Debug.LogWarning($"[音频] 音频表里没有键 “{key}”");
                }
                return;
            }
            if (row.isBgm) { PlayBgm(key); return; }

            float gap = row.duration >= 0.3f ? 0.12f : 0.04f;
            float last = lastPlay.TryGetValue(key, out var t) ? t : -99f;
            if (Time.unscaledTime - last < gap) return;
            lastPlay[key] = Time.unscaledTime;

            EnsureRoot();
            AudioClip clip = GetClip(row);
            if (clip == null) return;

            AudioSource src = sfx[rr++ % sfx.Length];
            src.PlayOneShot(clip, Mathf.Clamp01(row.volume * volumeScale));
        }

        /// <summary>切背景音乐（同一个键不会重头再放）</summary>
        public static void PlayBgm(string key)
        {
            if (!Application.isPlaying) return;
            if (byKey == null) LoadTable();
            if (currentBgm == key && bgm != null && bgm.isPlaying) return;

            AudioRow row = byKey.TryGetValue(key, out var r) ? r : null;
            if (row == null)
            {
                if (!warnedMissing)
                {
                    warnedMissing = true;
                    Debug.LogWarning($"[音频] 音频表里没有键 “{key}”");
                }
                return;
            }

            EnsureRoot();
            AudioClip clip = GetClip(row);
            if (clip == null) return;
            bgm.clip = clip;
            bgm.loop = true;
            bgm.volume = Mathf.Clamp01(row.volume);
            bgm.Play();
            currentBgm = key;
        }

        public static void StopBgm()
        {
            if (bgm != null) bgm.Stop();
            currentBgm = null;
        }

        /// <summary>是否已经加载到音频表（调试用）</summary>
        public static int LoadedCount => byKey != null ? byKey.Count : 0;

        // ================= 合成 =================

        static void EnsureRoot()
        {
            if (root != null) return;
            root = new GameObject("AudioSystem(程序化音频)");
            UnityEngine.Object.DontDestroyOnLoad(root);

            sfx = new AudioSource[SfxSourceCount];
            for (int i = 0; i < SfxSourceCount; i++)
            {
                var s = root.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.loop = false;
                s.spatialBlend = 0f;     // 纯 2D，2.5D 视角不需要衰减
                s.volume = 1f;
                sfx[i] = s;
            }

            var b = root.AddComponent<AudioSource>();
            b.playOnAwake = false;
            b.loop = true;
            b.spatialBlend = 0f;
            b.volume = 0.3f;
            bgm = b;

            root.AddComponent<AudioUiClickWatcher>();
        }

        static AudioClip GetClip(AudioRow row)
        {
            if (clips == null) clips = new Dictionary<string, AudioClip>();
            AudioClip cached = clips.TryGetValue(row.key, out var c) ? c : null;
            if (cached != null) return cached;
            AudioClip clip = BuildClip(row);
            if (clip != null) clips[row.key] = clip;
            return clip;
        }

        static AudioClip BuildClip(AudioRow row)
        {
            int len = Mathf.Max(64, Mathf.RoundToInt(row.duration * SampleRate));
            var data = new float[len];
            float f0 = Mathf.Max(20f, row.freq);
            float f1 = row.freqEnd > 0f ? Mathf.Max(20f, row.freqEnd) : f0;

            if (row.isBgm)
            {
                // 循环背景：三重谐波 + 缓慢呼吸。频率吸附到整数周期，循环接缝不出杂音
                float lf = Mathf.Max(20f, Mathf.Round(f0 * row.duration) / row.duration);
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / SampleRate;
                    float v = Mathf.Sin(2f * Mathf.PI * lf * t) * 0.6f
                            + Mathf.Sin(2f * Mathf.PI * lf * 2f * t) * 0.22f
                            + Mathf.Sin(2f * Mathf.PI * lf * 3f * t) * 0.1f;
                    float lfo = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * (t / row.duration) * 2f);
                    data[i] = v * lfo * 0.55f;
                }
            }
            else
            {
                float phase = 0f, lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float u = (float)i / len;                 // 0→1，同时用于扫频与包络
                    float freq = Mathf.Lerp(f0, f1, u);
                    phase += 2f * Mathf.PI * freq / SampleRate;

                    float s;
                    switch (row.wave)
                    {
                        case "square":
                            s = Mathf.Sign(Mathf.Sin(phase)) * 0.55f;
                            break;
                        case "triangle":
                            s = (2f / Mathf.PI) * Mathf.Asin(Mathf.Sin(phase)) * 0.7f;
                            break;
                        case "noise":
                            lp = Mathf.Lerp(lp, UnityEngine.Random.Range(-1f, 1f), 0.35f);
                            s = lp * 0.9f;
                            break;
                        default:   // sine / sweep
                            s = Mathf.Sin(phase);
                            break;
                    }

                    float env = Mathf.Min(1f, u / 0.08f) * Mathf.Pow(1f - u, 1.1f);
                    data[i] = s * env;
                }
            }

            var clip = AudioClip.Create("gen_" + row.key, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
