using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.UI
{
    /// <summary>
    /// 世界空间飘字管理器：伤害数字、暴击提示、奖励文案。
    /// 用法：FloatingTextManager.Spawn(世界坐标, "文本", 颜色)
    /// 已改为对象池：一条飘字生命周期结束只回池不销毁，连打几十下也不产生 GC 垃圾。
    /// </summary>
    public class FloatingTextManager : MonoBehaviour
    {
        private static FloatingTextManager instance;
        private Canvas canvas;
        // 池：复用组件，SetActive(false) 即回收
        private readonly List<FloatingNumber> pool = new List<FloatingNumber>();
        private int poolCursor;

        /// <summary>
        /// 在指定世界坐标生成一条飘字，自动上浮淡出
        /// </summary>
        public static void Spawn(Vector3 worldPos, string text, Color color, float size = 26f)
        {
            // 仅运行期可用；编辑器校验阶段无主循环，跳过
            if (!Application.isPlaying) return;

            if (instance == null)
            {
                var go = new GameObject("FloatingTextManager");
                instance = go.AddComponent<FloatingTextManager>();
                DontDestroyOnLoad(go);
            }
            instance.SpawnInternal(worldPos, text, color, size);
        }

        private void EnsureCanvas()
        {
            if (canvas != null) return;
            var canvasGO = new GameObject("FloatingTextCanvas");
            canvasGO.transform.SetParent(transform, false);
            canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGO.GetComponent<RectTransform>().sizeDelta = new Vector2(200f, 100f);
            canvasGO.transform.localScale = Vector3.one * 0.01f;
        }

        private void SpawnInternal(Vector3 worldPos, string text, Color color, float size)
        {
            EnsureCanvas();
            var item = Rent();
            item.transform.SetParent(canvas.transform, false);
            item.transform.position = worldPos;
            item.transform.localScale = Vector3.one;
            item.gameObject.SetActive(true);
            item.Play(text, color, size);
        }

        /// <summary>取一条可用飘字：优先拿池里空闲的，池空才新建</summary>
        private FloatingNumber Rent()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                int idx = (poolCursor + i) % pool.Count;
                if (!pool[idx].gameObject.activeSelf)
                {
                    poolCursor = (idx + 1) % pool.Count;
                    return pool[idx];
                }
            }

            var go = new GameObject("FloatText", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.localPosition = Vector3.zero;
            rt.sizeDelta = new Vector2(200f, 60f);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            var fn = go.AddComponent<FloatingNumber>();
            fn.owner = this;
            pool.Add(fn);
            poolCursor = pool.Count - 1;
            return fn;
        }

        private void Return(FloatingNumber f)        {
            if (f == null) return;
            f.gameObject.SetActive(false);
        }

        /// <summary>
        /// 单条飘字：上浮 + 淡出 + 回池
        /// </summary>
        private class FloatingNumber : MonoBehaviour
        {
            public FloatingTextManager owner;
            private Text label;
            private const float life = 1.0f;
            private float timer;

            private void Awake()
            {
                label = GetComponent<Text>();
            }

            public void Play(string text, Color color, float size)
            {
                if (label == null) label = GetComponent<Text>();
                label.text = text;
                label.color = color;
                label.fontSize = (int)size;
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

                if (timer <= 0f)
                {
                    if (owner != null) owner.Return(this);
                    else gameObject.SetActive(false);
                }
            }
        }
    }
}
