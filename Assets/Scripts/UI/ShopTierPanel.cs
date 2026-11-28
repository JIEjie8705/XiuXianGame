using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;
using XiuXian.Shop;

namespace XiuXian.UI
{
    /// <summary>
    /// 充值档位面板：读 充值档位_ShopTier.csv 的 6 档（6/30/68/128/328/648）。
    /// 当前为内购模拟：点「购买」直接把应到账灵玉发到账，首充双倍每档只给一次。
    /// </summary>
    public class ShopTierPanel : MonoBehaviour
    {
        static ShopTierPanel inst;
        public static ShopTierPanel Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("ShopTierPanel");
                    inst = go.AddComponent<ShopTierPanel>();
                }
                return inst;
            }
        }

        Canvas ownCanvas;
        GameObject panel;
        Text headText;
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
            if (timer >= 0.3f) { timer = 0f; Refresh(); }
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

        Canvas FindScreenCanvas()
        {
            if (ownCanvas != null) return ownCanvas;
            var cgo = new GameObject("ShopTierCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            ownCanvas = cgo.GetComponent<Canvas>();
            ownCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ownCanvas.sortingOrder = 220;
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

        Text MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, System.Action onClick, Color? bg = null, Color? fg = null)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = bg.HasValue ? bg.Value : UITheme.C("pal.btn_bg");
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick());

            var t = MakeText(go.transform, "Label", label, 17, fg.HasValue ? fg.Value : Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return t;
        }

        void Build()
        {
            var canvas = FindScreenCanvas();
            panel = new GameObject("ShopTierPanelUI", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(820f, 600f);
            rt.anchoredPosition = Vector2.zero;
            var bgc = UITheme.C("ui.c200");
            bgc.a = 1f;
            panel.AddComponent<Image>().color = bgc;

            var canvasRect = canvas.GetComponent<RectTransform>().rect;
            float fit = Mathf.Min(1f, canvasRect.width * 0.94f / 820f, canvasRect.height * 0.94f / 600f);
            panel.transform.localScale = new Vector3(fit, fit, 1f);

            var title = MakeText(panel.transform, "Title", "充 值 档 位", 28, UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -50f); trt.offsetMax = Vector2.zero;

            headText = MakeText(panel.transform, "Head", "", 15, UITheme.C("ui.c051"), TextAnchor.MiddleCenter);
            var hrt = headText.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.offsetMin = new Vector2(20f, -84f); hrt.offsetMax = new Vector2(-20f, -52f);

            // 6 档：每行 68 高，从 -96 开始
            float rowH = 68f;
            int i = 0;
            foreach (var row in ShopTierTable.All)
            {
                var rowGo = new GameObject("Tier_" + row.id, typeof(RectTransform));
                rowGo.transform.SetParent(panel.transform, false);
                var rr = rowGo.GetComponent<RectTransform>();
                rr.anchorMin = new Vector2(0f, 1f); rr.anchorMax = new Vector2(1f, 1f);
                rr.pivot = new Vector2(0.5f, 1f);
                rr.offsetMin = new Vector2(24f, -96f - rowH * (i + 1) + 8f);
                rr.offsetMax = new Vector2(-24f, -96f - rowH * i);
                var rimg = rowGo.AddComponent<Image>();
                rimg.color = UITheme.C("ui.c202");

                string label = row.label;
                string price = $"¥{row.priceCny}";
                int arrive = TierShopSystem.ArriveWithDouble(row);
                string arriveTxt = $"到账灵玉 {arrive}" +
                                   (TierShopSystem.IsFirstDouble(row) ? "  <color=#FFE066>首充双倍</color>" : "");

                var nameTxt = MakeText(rowGo.transform, "Name", label, 19, UITheme.C("pal.gold_light"), TextAnchor.MiddleLeft);
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.30f, 1f);
                nameTxt.rectTransform.offsetMin = new Vector2(16f, 0f);
                nameTxt.rectTransform.offsetMax = Vector2.zero;

                var priceTxt = MakeText(rowGo.transform, "Price", price, 18, UITheme.C("ui.c050"), TextAnchor.MiddleLeft);
                priceTxt.rectTransform.anchorMin = new Vector2(0.30f, 0f);
                priceTxt.rectTransform.anchorMax = new Vector2(0.45f, 1f);
                priceTxt.rectTransform.offsetMin = Vector2.zero;
                priceTxt.rectTransform.offsetMax = Vector2.zero;

                var arriveT = MakeText(rowGo.transform, "Arrive", arriveTxt, 15, UITheme.C("ui.c050"), TextAnchor.MiddleLeft);
                arriveT.rectTransform.anchorMin = new Vector2(0.45f, 0f);
                arriveT.rectTransform.anchorMax = new Vector2(0.80f, 1f);
                arriveT.rectTransform.offsetMin = Vector2.zero;
                arriveT.rectTransform.offsetMax = Vector2.zero;

                string tid = row.id;
                var btnLabel = MakeButton(rowGo.transform, "购买", new Vector2(686f, -10f), new Vector2(76f, 44f), () => BuyTier(tid), UITheme.C("pal.gold"), UITheme.C("ui.c200"));
                btnLabel.fontSize = 16;

                i++;
            }

            MakeButton(panel.transform, "关闭 Esc", new Vector2(24f, -540f), new Vector2(140f, 46f), Hide);
        }

        void BuyTier(string id)
        {
            var r = TierShopSystem.Buy(id);
            if (UIManager.Instance != null && !r.ok) UIManager.Instance.ShowNotification(r.message);
            Refresh();
        }

        void Refresh()
        {
            if (headText == null) return;
            var gm = GameManager.Instance;
            var player = gm != null ? gm.GetPlayer() : null;
            var stats = player != null ? player.GetComponent<XiuXian.Character.CharacterStats>() : null;
            long jade = stats != null ? stats.profile.jade : 0;
            int doubled = gm != null && gm.vip != null ? gm.vip.firstDoubled.Count : 0;
            long cny = gm != null && gm.vip != null ? gm.vip.rechargeCny : 0;
            int count = gm != null && gm.vip != null && gm.vip.rechargeLog != null ? gm.vip.rechargeLog.Count : 0;
            headText.text = $"当前灵玉 <color=#FFE066>{jade}</color>    首充双倍 <color=#FFE066>{doubled}</color>/{ShopTierTable.Count} 档    累计模拟充值 <color=#FFE066>¥{cny}</color>（{count} 笔）    <color=#8A93A6>内购模拟，点击直接到账</color>";
        }
    }
}
