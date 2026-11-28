using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 全局画面/音频设置：分辨率、全屏、画质、主音量。
    /// 存 PlayerPrefs，进游戏自动应用；主菜单和游戏内设置面板共用。
    /// </summary>
    public static class GameSettings
    {
        const string K_ResW = "xx_res_w";
        const string K_ResH = "xx_res_h";
        const string K_Full = "xx_fullscreen";
        const string K_Quality = "xx_quality";
        const string K_Volume = "xx_volume";
        const string K_FirstRun = "xx_settings_inited";

        public static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1280, 720),
            new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080),
            new Vector2Int(2560, 1440),
            new Vector2Int(3840, 2160),
        };

        public static int Width { get; private set; } = 1920;
        public static int Height { get; private set; } = 1080;
        public static bool Fullscreen { get; private set; } = true;
        public static int Quality { get; private set; } = 2;
        public static float Volume { get; private set; } = 1f;

        public static int ResolutionIndex
        {
            get
            {
                for (int i = 0; i < Resolutions.Length; i++)
                    if (Resolutions[i].x == Width && Resolutions[i].y == Height) return i;
                return 2;   // 默认 1080p
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Load();
            Apply();
        }

        public static void Load()
        {
            bool inited = PlayerPrefs.GetInt(K_FirstRun, 0) == 1;
            if (!inited)
            {
                // 首次启动：按当前屏幕给个合理默认值
                Width = Screen.currentResolution.width > 1920 ? 1920 : Screen.currentResolution.width;
                Height = Screen.currentResolution.height > 1080 ? 1080 : Screen.currentResolution.height;
                Fullscreen = true;
                Quality = QualitySettings.GetQualityLevel();
                Volume = 1f;
                return;
            }

            Width = PlayerPrefs.GetInt(K_ResW, 1920);
            Height = PlayerPrefs.GetInt(K_ResH, 1080);
            Fullscreen = PlayerPrefs.GetInt(K_Full, 1) == 1;
            Quality = PlayerPrefs.GetInt(K_Quality, 2);
            Volume = PlayerPrefs.GetFloat(K_Volume, 1f);
        }

        public static void Apply()
        {
            try
            {
                if (Width > 0 && Height > 0)
                    Screen.SetResolution(Width, Height, Fullscreen);
                QualitySettings.SetQualityLevel(Mathf.Clamp(Quality, 0, QualitySettings.names.Length - 1), true);
                AudioListener.volume = Mathf.Clamp01(Volume);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[设置] 应用失败: {e.Message}");
            }
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(K_ResW, Width);
            PlayerPrefs.SetInt(K_ResH, Height);
            PlayerPrefs.SetInt(K_Full, Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(K_Quality, Quality);
            PlayerPrefs.SetFloat(K_Volume, Volume);
            PlayerPrefs.SetInt(K_FirstRun, 1);
            PlayerPrefs.Save();
        }

        public static void SetResolutionIndex(int idx)
        {
            idx = Mathf.Clamp(idx, 0, Resolutions.Length - 1);
            Width = Resolutions[idx].x;
            Height = Resolutions[idx].y;
            Apply();
            Save();
        }

        public static void SetFullscreen(bool on)
        {
            Fullscreen = on;
            Apply();
            Save();
        }

        public static void SetQuality(int q)
        {
            Quality = Mathf.Clamp(q, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            Apply();
            Save();
        }

        public static void SetVolume(float v)
        {
            Volume = Mathf.Clamp01(v);
            AudioListener.volume = Volume;
            Save();
        }

        public static string QualityName
        {
            get
            {
                int q = Mathf.Clamp(Quality, 0, QualitySettings.names.Length - 1);
                return QualitySettings.names.Length > 0 ? QualitySettings.names[q] : "默认";
            }
        }

        public static void ResetToDefault()
        {
            Width = 1920; Height = 1080; Fullscreen = true;
            Quality = 2; Volume = 1f;
            Apply(); Save();
        }
    }
}
