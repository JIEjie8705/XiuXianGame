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
        System.Collections.Generic.List<RectTransform> monsterDots = new System.Collections.Generic.List<RectTransform>();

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
            bg.color = XiuXian.Core.UITheme.C("ui.c080");

            // 边框线
            var outline = mapGO.AddComponent<Outline>();
            outline.effectColor = XiuXian.Core.UITheme.C("ui.c067");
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
            title.color = XiuXian.Core.UITheme.C("pal.text_sub");
            title.raycastTarget = false;

            // 玩家位置点
            var dotGO = new GameObject("PlayerDot", typeof(RectTransform));
            dotGO.transform.SetParent(mapRect, false);
            playerDot = (RectTransform)dotGO.transform;
            playerDot.anchorMin = playerDot.anchorMax = playerDot.pivot = new Vector2(0.5f, 0.5f);
            playerDot.sizeDelta = new Vector2(10f, 10f);
            var dot = dotGO.AddComponent<Image>();
            dot.color = XiuXian.Core.UITheme.C("ui.c073");

            // 小地图开关按钮（独立的，不跟小地图一起隐藏）
            var toggleGO = new GameObject("MinimapToggle", typeof(RectTransform));
            toggleGO.transform.SetParent(mapRect.parent, false); // 放在小地图外面
            var toggleRt = (RectTransform)toggleGO.transform;
            toggleRt.anchorMin = new Vector2(1f, 1f);
            toggleRt.anchorMax = new Vector2(1f, 1f);
            toggleRt.pivot = new Vector2(1f, 1f);
            toggleRt.anchoredPosition = new Vector2(-15f, -15f);
            toggleRt.sizeDelta = new Vector2(36f, 36f);
            var timg = toggleGO.AddComponent<Image>();
            timg.color = XiuXian.Core.UITheme.C("ui.c081"); // 深蓝色，明显
            var tbtn = toggleGO.AddComponent<Button>();
            tbtn.onClick.AddListener(() => {
                mapRect.gameObject.SetActive(!mapRect.gameObject.activeSelf);
                // 按钮文字切换：显示小地图时是"-"，隐藏时是"+"
                var ttext = toggleGO.transform.Find("Text").GetComponent<Text>();
                ttext.text = mapRect.gameObject.activeSelf ? "-" : "+";
            });
            var ttxt = new GameObject("Text", typeof(RectTransform));
            ttxt.transform.SetParent(toggleGO.transform, false);
            var ttxtrt = (RectTransform)ttxt.transform;
            ttxtrt.anchorMin = ttxtrt.anchorMax = Vector2.one;
            ttxtrt.offsetMin = Vector2.zero;
            ttxtrt.offsetMax = Vector2.zero;
            var ttext = ttxt.AddComponent<Text>();
            ttext.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ttext.fontSize = 16;
            ttext.fontStyle = FontStyle.Bold;
            ttext.alignment = TextAnchor.MiddleCenter;
            ttext.color = Color.white;
            ttext.text = "地图"; // 直接写"地图"两个字

            mainCam = UnityEngine.Camera.main;
        }

        void Update()
        {
            if (playerDot == null) return;
            // 小地图隐藏的时候不更新，省性能
            if (!mapRect.gameObject.activeSelf) return;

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

            UpdateMonsterDots(player.transform.position);
        }

        float updateTimer = 0f;
        const float updateInterval = 0.5f; // 每0.5秒更新一次怪物列表

        // 更新怪物红点
        void UpdateMonsterDots(Vector3 playerPos)
        {
            updateTimer += Time.deltaTime;
            if (updateTimer < updateInterval) return;
            updateTimer = 0f;

            // 找所有怪物（不是每帧都找，每隔0.5秒找一次）
            var allStats = FindObjectsOfType<Character.CharacterStats>();
            int dotIndex = 0;

            foreach (var stats in allStats)
            {
                // 跳过玩家自己和死了的怪
                if (stats.CompareTag("Player")) continue;
                if (stats.profile == null || stats.profile.currentHealth <= 0) continue;

                // 只显示附近的怪（距离小于20米）
                float dist = Vector3.Distance(playerPos, stats.transform.position);
                if (dist > 20f) continue;

                // 确保有足够的红点
                while (monsterDots.Count <= dotIndex)
                {
                    var dotGO = new GameObject("MonsterDot", typeof(RectTransform));
                    dotGO.transform.SetParent(mapRect, false);
                    var rt = (RectTransform)dotGO.transform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = new Vector2(6f, 6f);
                    var img = dotGO.AddComponent<Image>();
                    img.color = XiuXian.Core.UITheme.C("ui.c074"); // 亮红色
                    monsterDots.Add(rt);
                }

                // 计算怪物在小地图上的位置
                float mx = (stats.transform.position.x / mapSize.x) + 0.5f;
                float my = (stats.transform.position.z / mapSize.y) + 0.5f;
                mx = Mathf.Clamp01(mx);
                my = Mathf.Clamp01(my);

                monsterDots[dotIndex].anchoredPosition = new Vector2(
                    Mathf.Lerp(-mapRect.rect.width / 2 + 8, mapRect.rect.width / 2 - 8, mx),
                    Mathf.Lerp(-mapRect.rect.height / 2 + 18, mapRect.rect.height / 2 - 8, my)
                );
                monsterDots[dotIndex].gameObject.SetActive(true);
                dotIndex++;
            }

            // 隐藏多余的红点
            for (int i = dotIndex; i < monsterDots.Count; i++)
            {
                monsterDots[i].gameObject.SetActive(false);
            }
        }
    }
}
