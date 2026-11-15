using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.UI
{
    /// <summary>
    /// 小地图：屏幕右上角小框，显示玩家位置点。
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        public static Minimap Instance { get; private set; }
        RectTransform mapRect;
        RectTransform playerDot;
        UnityEngine.Camera mainCam;

        // 地图范围（世界坐标）
        public Vector2 mapSize = new Vector2(30f, 30f);

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void Start()
        {
            BuildUI();
        }

        void BuildUI()
        {
            Canvas canvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) { canvas = c; break; }
            if (canvas == null) return;

            // 小地图背景
            var mapGO = new GameObject("Minimap", typeof(RectTransform));
            mapGO.transform.SetParent(canvas.transform, false);
            mapRect = (RectTransform)mapGO.transform;
            mapRect.anchorMin = new Vector2(1f, 1f);
            mapRect.anchorMax = new Vector2(1f, 1f);
            mapRect.pivot = new Vector2(1f, 1f);
            mapRect.anchoredPosition = new Vector2(-15f, -15f);
            mapRect.sizeDelta = new Vector2(160f, 160f);
            var bg = mapGO.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.12f, 0.15f, 0.8f);

            // 边框线
            var outline = mapGO.AddComponent<Outline>();
            outline.effectColor = new Color(0.5f, 0.6f, 0.7f, 1f);
            outline.effectDistance = new Vector2(2f, 2f);

            // 标题
            var titleGO = new GameObject("Title", typeof(RectTransform));
            titleGO.transform.SetParent(mapRect, false);
            var trt = (RectTransform)titleGO.transform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -20f);
            trt.offsetMax = new Vector2(0f, -2f);
            var title = titleGO.AddComponent<Text>();
            title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title.text = "小地图";
            title.fontSize = 12;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = new Color(0.8f, 0.85f, 0.9f);
            title.raycastTarget = false;

            // 玩家位置点
            var dotGO = new GameObject("PlayerDot", typeof(RectTransform));
            dotGO.transform.SetParent(mapRect, false);
            playerDot = (RectTransform)dotGO.transform;
            playerDot.anchorMin = playerDot.anchorMax = playerDot.pivot = new Vector2(0.5f, 0.5f);
            playerDot.sizeDelta = new Vector2(10f, 10f);
            var dot = dotGO.AddComponent<Image>();
            dot.color = new Color(0.3f, 1f, 0.4f);

            mainCam = UnityEngine.Camera.main;
        }

        void Update()
        {
            if (playerDot == null) return;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            // 把世界坐标映射到小地图
            float x = (player.transform.position.x / mapSize.x) + 0.5f;
            float y = (player.transform.position.z / mapSize.y) + 0.5f;
            x = Mathf.Clamp01(x);
            y = Mathf.Clamp01(y);
            playerDot.anchoredPosition = new Vector2(
                Mathf.Lerp(-mapRect.rect.width / 2 + 10, mapRect.rect.width / 2 - 10, x),
                Mathf.Lerp(-mapRect.rect.height / 2 + 20, mapRect.rect.height / 2 - 10, y)
            );
        }
    }
}
