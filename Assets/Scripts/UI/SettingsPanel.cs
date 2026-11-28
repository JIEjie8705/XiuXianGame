using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.UI
{
    /// <summary>
    /// 设置面板（分辨率 / 显示模式 / 画质 / 主音量）。主菜单与游戏内共用，纯运行时生成。
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        static SettingsPanel inst;

        public static void Show()
        {
            if (inst == null)
            {
                var go = new GameObject("SettingsPanelHost");
                inst = go.AddComponent<SettingsPanel>();
            }
            inst.Build();
        }

        public static void Hide()
        {
            if (inst != null)
            {
                if (inst.root != null) Destroy(inst.root);
                inst.root = null;
            }
        }

        GameObject root;
        Text resValue;
        Text modeValue;
        Text qualityValue;
        Text volumeValue;

        void Build()
        {
            if (root != null) Destroy(root);

            var canvas = FindCanvas();
            if (canvas == null)
            {
                var cgo = new GameObject("SettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                var c = cgo.GetComponent<Canvas>();
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas = c;
            }

            root = new GameObject("SettingsPanel", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            root.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c075");

            var box = new GameObject("Box", typeof(RectTransform));
            box.transform.SetParent(root.transform, false);
            var brt = box.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(560f, 440f);
            box.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c076");

            var title = MakeText(box.transform, "Title", "设  置", 26, XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -56f); trt.offsetMax = Vector2.zero;

            float y = -100f;
            AddRow(box.transform, "分辨率", y, out resValue, () => GameSettings.SetResolutionIndex(GameSettings.ResolutionIndex - 1),
                () => GameSettings.SetResolutionIndex(GameSettings.ResolutionIndex + 1), DisplayResolution);
            y -= 62f;
            AddRow(box.transform, "显示模式", y, out modeValue, () => GameSettings.SetFullscreen(!GameSettings.Fullscreen),
                () => GameSettings.SetFullscreen(!GameSettings.Fullscreen), () => GameSettings.Fullscreen ? "全屏" : "窗口");
            y -= 62f;
            AddRow(box.transform, "画质", y, out qualityValue, () => GameSettings.SetQuality(GameSettings.Quality - 1),
                () => GameSettings.SetQuality(GameSettings.Quality + 1), () => GameSettings.QualityName);
            y -= 62f;
            AddRow(box.transform, "主音量", y, out volumeValue, () => GameSettings.SetVolume(GameSettings.Volume - 0.1f),
                () => GameSettings.SetVolume(GameSettings.Volume + 0.1f), () => $"{Mathf.RoundToInt(GameSettings.Volume * 100f)}%");

            // 底部按钮
            MakeButton(box.transform, "Reset", "恢复默认", new Vector2(0.5f, 0f), new Vector2(160f, 42f), new Vector2(-100f, 24f), () =>
            {
                GameSettings.ResetToDefault();
                Refresh();
            });
            MakeButton(box.transform, "Close", "关闭", new Vector2(0.5f, 0f), new Vector2(160f, 42f), new Vector2(100f, 24f), Hide);

            Refresh();
        }

        delegate string ValueGetter();

        void AddRow(Transform parent, string label, float y, out Text valueText, System.Action left, System.Action right, ValueGetter getter)
        {
            var l = MakeText(parent, "Label_" + label, label, 20, XiuXian.Core.UITheme.C("ui.c077"), TextAnchor.MiddleLeft);
            var lrt = l.rectTransform;
            lrt.anchorMin = new Vector2(0f, 1f); lrt.anchorMax = new Vector2(0f, 1f);
            lrt.pivot = new Vector2(0f, 1f);
            lrt.sizeDelta = new Vector2(160f, 44f);
            lrt.anchoredPosition = new Vector2(36f, y);

            var v = MakeText(parent, "Value_" + label, getter(), 20, XiuXian.Core.UITheme.C("pal.text_title"), TextAnchor.MiddleCenter);
            var vrt = v.rectTransform;
            vrt.anchorMin = new Vector2(0.5f, 1f); vrt.anchorMax = new Vector2(0.5f, 1f);
            vrt.pivot = new Vector2(0.5f, 1f);
            vrt.sizeDelta = new Vector2(220f, 44f);
            vrt.anchoredPosition = new Vector2(0f, y);

            MakeButton(parent, "L_" + label, "◀", new Vector2(0.5f, 1f), new Vector2(46f, 40f), new Vector2(-160f, y - 2f), () =>
            {
                left();
                Refresh();
            });
            MakeButton(parent, "R_" + label, "▶", new Vector2(0.5f, 1f), new Vector2(46f, 40f), new Vector2(160f, y - 2f), () =>
            {
                right();
                Refresh();
            });

            valueText = v;
        }

        void Refresh()
        {
            if (resValue != null) resValue.text = DisplayResolution();
            if (modeValue != null) modeValue.text = GameSettings.Fullscreen ? "全屏" : "窗口";
            if (qualityValue != null) qualityValue.text = GameSettings.QualityName;
            if (volumeValue != null) volumeValue.text = $"{Mathf.RoundToInt(GameSettings.Volume * 100f)}%";
        }

        string DisplayResolution() => $"{GameSettings.Width} × {GameSettings.Height}";

        // ============ UI 构建小工具 ============

        static Canvas FindCanvas()
        {
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            return null;
        }

        static Text MakeText(Transform parent, string name, string content, int size, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        static Button MakeButton(Transform parent, string name, string label, Vector2 anchor, Vector2 size, Vector2 pos, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            var img = go.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("pal.btn_bg");
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = XiuXian.Core.UITheme.C("ui.c078");
            cb.pressedColor = XiuXian.Core.UITheme.C("pal.text_soft");
            b.colors = cb;

            var t = MakeText(go.transform, "Label", label, 18, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;

            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        void Update()
        {
            if (root != null && XiuXian.Core.KeyBindings.Down("Close")) Hide();
        }
    }
}
