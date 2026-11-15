using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.UI
{
    /// <summary>
    /// 世界空间飘字管理器：伤害数字、暴击提示、奖励文案
    /// 用法：FloatingTextManager.Spawn(世界坐标, "文本", 颜色)
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        private static FloatingTextManager instance;
        private Canvas canvas;

        private void EnsureInstance()
        {
            if (instance != null) return;
            var go = new GameObject("FloatingTextManager");
            instance = go.AddComponent<FloatingTextManager>();
            DontDestroyOnLoad(go);
        }

        /// <summary>
        /// 在指定世界坐标生成一条飘字，自动上浮淡出
        /// </summary>
        public static void Spawn(Vector3 worldPos, string text, Color color, float size = 26f)
        {
            // 仅运行期可用；编辑器校验阶段无主循环，跳过
            if (!Application.isPlaying) return;

            var mgr = instance;
            if (mgr == null)
            {
                var bootstrap = new GameObject("FloatingTextManager");
                mgr = bootstrap.AddComponent<FloatingTextManager>();
                DontDestroyOnLoad(bootstrap);
            }
            mgr.SpawnInternal(worldPos, text, color, size);
        }

        private void SpawnInternal(Vector3 worldPos, string text, Color color, float size)
        {
            if (canvas == null)
            {
                var canvasGO = new GameObject("FloatingTextCanvas");
                canvasGO.transform.SetParent(transform, false);
                canvas = canvasGO.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvasGO.GetComponent<RectTransform>().sizeDelta = new Vector2(200f, 100f);
                canvasGO.transform.localScale = Vector3.one * 0.01f;
            }

            var go = new GameObject("FloatText", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.localPosition = Vector3.zero;
            rt.sizeDelta = new Vector2(200f, 60f);
            go.transform.position = worldPos;

            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = (int)size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;

            go.AddComponent<FloatingNumber>();
        }

        /// <summary>
        /// 单条飘字：上浮 + 淡出 + 自毁
        /// </summary>
        private class FloatingNumber : MonoBehaviour
        {
            private Text label;
            private float life = 1.0f;
            private float timer;

            private void Awake()
            {
                label = GetComponent<Text>();
                timer = life;
            }

            private void Update()
            {
                timer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(timer / life);

                transform.position += Vector3.up * (1.6f * Time.deltaTime);
                if (label != null)
                {
                    Color c = label.color;
                    c.a = Mathf.Clamp01(timer / (life * 0.4f));
                    label.color = c;
                }

                // 始终朝向主相机
                if (UnityEngine.Camera.main != null)
                    transform.rotation = UnityEngine.Camera.main.transform.rotation;

                // 前 20% 时间放大出场（子节点局部缩放即可，父画布已负责世界尺寸）
                float s = progress < 0.2f ? Mathf.Lerp(0.6f, 1.15f, progress / 0.2f) : Mathf.Lerp(1.15f, 1f, (progress - 0.2f) / 0.8f);
                transform.localScale = Vector3.one * s;

                if (timer <= 0f) Destroy(gameObject);
            }
        }
    }
}
