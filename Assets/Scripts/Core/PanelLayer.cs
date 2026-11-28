using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Core
{
    /// <summary>
    /// 玩法面板层（B 背包 / C 修炼 / E 装备 / K 技能 / 商店）：
    /// 统一抬到独立顶层 Canvas（sortingOrder 250，高于 HUD 与抽奖 200/仙缘 210/兑换 215/充值 220），
    /// 并放大尺寸、强制背景不透明。子物件的锚点多在左上角，放大只是多出右侧/下方留白，不会错位。
    /// </summary>
    public static class PanelLayer
    {
        public const int Order = 250;
        static readonly Vector2 Ref = new Vector2(1280f, 720f);
        static Canvas canvas;

        public static Canvas EnsureCanvas()
        {
            if (canvas != null) return canvas;

            // 复用已建好的层（重进 Play 后静态字段会丢，所以按名字兜底查找）
            var found = GameObject.Find("PanelTopCanvas");
            if (found != null)
            {
                canvas = found.GetComponent<Canvas>();
                if (canvas != null) return canvas;
            }

            var go = new GameObject("PanelTopCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Order;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Ref;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Debug.Log("[面板层] 已创建 PanelTopCanvas（sortingOrder " + Order + "）");
            return canvas;
        }

        /// <summary>把面板搬到顶层 Canvas，设为指定尺寸，背景不透明。可重复调用（幂等）。</summary>
        public static void Apply(GameObject panel, Vector2 size)
        {
            if (panel == null) return;
            var cv = EnsureCanvas();
            if (cv == null) return;

            if (panel.transform.parent != cv.transform)
            {
                panel.transform.SetParent(cv.transform, false);
                var rt0 = panel.GetComponent<RectTransform>();
                if (rt0 != null)
                {
                    rt0.anchorMin = rt0.anchorMax = rt0.pivot = new Vector2(0.5f, 0.5f);
                    rt0.anchoredPosition = Vector2.zero;
                }
            }

            var rt = panel.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = size;

            var img = panel.GetComponent<Image>();
            if (img != null)
            {
                var c = UITheme.C("ui.c084", new Color(0.06f, 0.07f, 0.1f, 1f));
                c.a = 1f;
                img.color = c;
                img.raycastTarget = true;
            }
        }
    }
}
