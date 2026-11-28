using System.Text;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.UI
{
    /// <summary>
    /// 仙缘等级面板（单机 VIP）：经验进度、十级权益表、每日礼包。
    /// 数值全读 仙缘等级_VipLevel.csv / 仙缘礼包_VipGift.csv。
    /// </summary>
    public class VipPanel : MonoBehaviour
    {
        static VipPanel inst;
        public static VipPanel Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("VipPanel");
                    inst = go.AddComponent<VipPanel>();
                }
                return inst;
            }
        }

        GameObject panel;
        Text headText;
        Text bodyText;
        Text giftLabel;
        bool visible;
        float timer;

        void Awake()
        {
            if (inst != null && inst != this) { Destroy(gameObject); return; }
            inst = this;
            Build();
            if (panel != null) panel.SetActive(false);
        }

        void Update()
        {
            if (visible && KeyBindings.Down("Close")) { Hide(); return; }
            if (!visible) return;
            timer += Time.deltaTime;
            if (timer >= 0.25f) { timer = 0f; Refresh(); }
        }

        public void Show()
        {
            if (panel == null) Build();
            visible = true;
            if (panel != null) panel.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            visible = false;
            if (panel != null) panel.SetActive(false);
        }

        Canvas ownCanvas;

        Canvas FindScreenCanvas()
        {
            if (ownCanvas != null) return ownCanvas;
            var cgo = new GameObject("VipCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            ownCanvas = cgo.GetComponent<Canvas>();
            ownCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ownCanvas.sortingOrder = 210;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            return ownCanvas;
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
            t.supportRichText = true;
            return t;
        }

        Text MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, System.Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = UITheme.C("pal.btn_bg");
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick());

            var t = MakeText(go.transform, "Label", label, 18, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return t;
        }

        void Build()
        {
            var canvas = FindScreenCanvas();
            if (canvas == null) { Debug.LogWarning("[仙缘] 找不到 Canvas"); return; }

            panel = new GameObject("VipPanelUI", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(880f, 640f);
            rt.anchoredPosition = Vector2.zero;
            var canvasRect = canvas.GetComponent<RectTransform>().rect;
            float fit = Mathf.Min(1f, canvasRect.width * 0.94f / 880f, canvasRect.height * 0.94f / 640f);
            panel.transform.localScale = new Vector3(fit, fit, 1f);
            var bg = panel.AddComponent<Image>();
            var bgc = UITheme.C("ui.c200");
            bgc.a = 1f;
            bg.color = bgc;

            var title = MakeText(panel.transform, "Title", "仙 缘 等 级", 30, UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -52f); trt.offsetMax = Vector2.zero;

            headText = MakeText(panel.transform, "Head", "", 17, UITheme.C("pal.gold_light"), TextAnchor.UpperLeft);
            var hrt = headText.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.offsetMin = new Vector2(30f, -128f); hrt.offsetMax = new Vector2(-30f, -60f);
            headText.lineSpacing = 1.2f;

            bodyText = MakeText(panel.transform, "Body", "", 13, UITheme.C("ui.c050"), TextAnchor.UpperLeft);
            var brt = bodyText.rectTransform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(30f, 104f); brt.offsetMax = new Vector2(-30f, -134f);
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            bodyText.lineSpacing = 1.2f;

            giftLabel = MakeButton(panel.transform, "领每日礼包", new Vector2(30f, -562f), new Vector2(220f, 50f), ClaimGift);
            MakeButton(panel.transform, "◂ 回仙缘阁", new Vector2(264f, -562f), new Vector2(190f, 50f), BackToGacha);
            MakeButton(panel.transform, "关闭 Esc", new Vector2(468f, -562f), new Vector2(150f, 50f), Hide);
        }

        void ClaimGift()
        {
            string r = XiuXian.Vip.VipSystem.ClaimDailyGift();
            if (UIManager.Instance != null) UIManager.Instance.ShowNotification("仙缘礼包：" + r);
            Refresh();
        }

        void BackToGacha()
        {
            Hide();
            GachaPanel.Instance.Show();
        }

        void Refresh()
        {
            if (headText == null) return;

            int level = XiuXian.Vip.VipSystem.Level;
            long cny = XiuXian.Vip.VipSystem.RechargeCny;
            var row = XiuXian.Vip.VipSystem.Row;
            var next = XiuXian.Core.VipLevelTable.At(level + 1);

            var hb = new StringBuilder();
            hb.Append($"<color=#FFE066>{level} 级 · {row?.title}</color>    累计充值 ¥{cny}");
            if (next != null) hb.Append($"    距 {next.level} 级还差 <color=#7CE0FF>¥{Mathf.Max(0, next.rechargeCny - cny)}</color>");
            else hb.Append("    <color=#FFE066>已至满级</color>");
            hb.AppendLine();
            hb.Append($"免费抽 {XiuXian.Vip.VipSystem.FreeDrawLeft}/{XiuXian.Vip.VipSystem.FreeDrawPerDay}    十连折扣 {XiuXian.Vip.VipSystem.TenDiscount:F2}    每日礼包 {(UIManager.Instance != null && GameManager.Instance != null && GameManager.Instance.vip != null && GameManager.Instance.vip.giftDay == XiuXian.Vip.VipSystem.Today ? "<color=#8A93A6>今日已领</color>" : "<color=#6EE87A>可领取</color>")}");
            headText.text = hb.ToString();

            var sb = new StringBuilder();
            var maxRow = XiuXian.Core.VipLevelTable.MaxLevelRow;
            sb.AppendLine($"<color=#9FB6D8>等级按累计充值金额判定，充得越多等级越高；仙缘只给便利，不给战力。累计 ¥{(maxRow != null ? maxRow.rechargeCny : 0)} 满级。</color>");
            sb.AppendLine();
            foreach (var r in XiuXian.Core.VipLevelTable.All)
            {
                bool cur = r.level == level;
                string nameColor = cur ? "#FFE066" : r.level < level ? "#8A93A6" : "#E4E9F5";
                string mark = cur ? "◀" : r.level < level ? "✔" : " ";

                var b = new StringBuilder();
                if (r.freeDraw > 0) b.Append($"免费抽+{r.freeDraw} ");
                b.Append($"十连{(r.discount < 0.999f ? r.discount.ToString("F2") : "原价")} ");
                if (r.offlineBonus > 0f) b.Append($"离线+{r.offlineBonus * 100f:F0}% ");
                if (r.meditationBonus > 0f) b.Append($"打坐+{r.meditationBonus * 100f:F0}% ");
                if (r.buyBonus > 0f) b.Append($"收购+{r.buyBonus * 100f:F0}% ");
                if (r.pickupBonus > 0f) b.Append($"拾取+{r.pickupBonus:F1}m ");
                if (r.bagSlots > 0) b.Append($"背包+{r.bagSlots}格 ");
                if (r.reviveFree > 0) b.Append("免罚复活 ");

                sb.AppendLine($"{mark} <color={nameColor}>L{r.level} {r.title}</color> <color=#7C879B>[¥{r.rechargeCny}]</color>  <color=#9FB6D8>{b.ToString().Trim()}</color>");
            }
            bodyText.text = sb.ToString();

            if (giftLabel != null)
            {
                var gift = XiuXian.Core.VipGiftTable.At(level);
                bool claimed = GameManager.Instance != null && GameManager.Instance.vip != null &&
                               GameManager.Instance.vip.giftDay == XiuXian.Vip.VipSystem.Today;
                giftLabel.text = claimed ? "今日已领" : gift != null ? $"领礼包 · {gift.lingyu}玉{gift.ticket}签" : "领每日礼包";
            }
        }
    }
}
