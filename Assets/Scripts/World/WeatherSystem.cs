using UnityEngine;
using XiuXian.Core;

namespace XiuXian.World
{
    /// <summary>
    /// 天候/昼夜系统：按 天候表_Weather.csv 定时切换天气，
    /// 影响光照、雾、修炼速度、怪物侦测范围与妖潮规模。改表重启即生效。
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        public static WeatherSystem Instance { get; private set; }

        WeatherTable.Row row;
        float timer;

        Light sun;
        float sunBaseIntensity = 1f;
        Color sunBaseColor = Color.white;

        public static WeatherTable.Row Current => Instance != null ? Instance.row : null;
        public static float CultSpeedMul => Current != null && Current.cultMul > 0f ? Current.cultMul : 1f;
        public static float DetectMul => Current != null && Current.detectMul > 0f ? Current.detectMul : 1f;
        public static int TideWaveBonus => Current != null ? Mathf.Max(0, Current.tideWaveBonus) : 0;
        public static string CurrentName => Current != null ? Current.name : "晴";

        void Awake()
        {
            Instance = this;
            sun = FindSun();
        }

        void Start()
        {
            if (sun != null)
            {
                sunBaseIntensity = sun.intensity;
                sunBaseColor = sun.color;
            }
            var first = WeatherTable.All.Count > 0 ? WeatherTable.All[0] : null;
            Apply(first);
        }

        void Update()
        {
            if (row == null) return;
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                Apply(WeatherTable.RollRandom(row.id));
            }
        }

        Light FindSun()
        {
            var lights = FindObjectsOfType<Light>();
            foreach (var l in lights)
                if (l.type == LightType.Directional) return l;
            return null;
        }

        void Apply(WeatherTable.Row r)
        {
            if (r == null) return;
            row = r;
            timer = Mathf.Max(10f, r.duration);

            // 雾
            RenderSettings.fog = r.fogDensity > 0.0005f;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = r.fogDensity;
            RenderSettings.fogColor = r.fogColor;

            // 光照：妖潮夜晚期间交给 TideSystem 控制，避免两套压暗打架
            bool tideNight = XiuXian.Combat.TideSystem.Instance != null && XiuXian.Combat.TideSystem.Instance.NightActive;
            if (sun != null && !tideNight)
            {
                sun.intensity = sunBaseIntensity * r.lightIntensity;
                sun.color = Color.Lerp(sunBaseColor, XiuXian.Core.UITheme.C("ui.c229"), Mathf.Clamp01(1f - r.lightIntensity));
            }

            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("WEATHER_Change", "天候转「{0}」：{1}", r.name, r.desc));
            LogState($"天候切换：{r.name} 修炼×{r.cultMul} 侦测×{r.detectMul} 光强{r.lightIntensity} 雾{r.fogDensity} 妖潮+{r.tideWaveBonus}");
        }

        /// <summary>调试用：立刻切到指定天候</summary>
        public bool ForceWeather(string id)
        {
            WeatherTable.Reload();
            foreach (var r in WeatherTable.All)
                if (r.id == id) { Apply(r); return true; }
            return false;
        }

        void LogState(string msg)
        {
            try
            {
                string p = System.IO.Path.Combine(Application.persistentDataPath, "weather_state.log");
                System.IO.File.AppendAllText(p, $"{System.DateTime.Now:HH:mm:ss} [Weather] {msg}\n");
            }
            catch { }
        }
    }
}
