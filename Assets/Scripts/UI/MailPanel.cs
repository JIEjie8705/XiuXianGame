using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.UI
{
    /// <summary>
    /// 邮箱面板（N 键）：后台 GM 发放的物品/灵玉/金币先到邮件，这里逐封或一键领取。
    /// 存档在 GameManager.mails，随 AutoSave 落盘。
    /// </summary>
    public class MailPanel : MonoBehaviour
    {
        static MailPanel inst;
        public static MailPanel Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("MailPanel");
                    inst = go.AddComponent<MailPanel>();
                }
                return inst;
            }
        }

        const int MaxRows = 6;

        class Row
        {
            public GameObject go;
            public Image bg;
            public Text title;
            public Text sub;
            public Button btn;
            public Text btnLabel;
            public string mailId;
        }

        GameObject panel;
        Text headText;
        Text emptyText;
        readonly Row[] rows = new Row[MaxRows];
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
            if (timer >= 0.4f) { timer = 0f; Refresh(); }
        }

        public void Toggle()
        {
            if (visible) Hide(); else Show();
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
            var cgo = new GameObject("MailCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            ownCanvas = cgo.GetComponent<Canvas>();
            ownCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ownCanvas.sortingOrder = 245;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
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

        static Text Place(Text t, Vector2 pos, Vector2 size)
        {
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return t;
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, System.Action onClick, int fontSize = 17)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = UITheme.C("pal.btn_bg", new Color(0.22f, 0.18f, 0.10f, 1f));
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { if (onClick != null) onClick(); });

            var t = MakeText(go.transform, "Label", label, fontSize, new Color(0.95f, 0.90f, 0.78f, 1f), TextAnchor.MiddleCenter);
            var lrt = t.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            return btn;
        }

        void Build()
        {
            var canvas = FindScreenCanvas();
            panel = new GameObject("MailPanelUI", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            PanelLayer.Apply(panel, new Vector2(800f, 600f));

            var title = Place(MakeText(panel.transform, "Head", "邮箱", 26, new Color(0.96f, 0.86f, 0.60f, 1f), TextAnchor.MiddleLeft), new Vector2(20f, -14f), new Vector2(240f, 36f));
            title.fontStyle = FontStyle.Bold;

            headText = Place(MakeText(panel.transform, "HeadInfo", "", 15, new Color(0.72f, 0.74f, 0.80f, 1f), TextAnchor.MiddleLeft), new Vector2(230f, -18f), new Vector2(420f, 28f));

            MakeButton(panel.transform, "✕", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(38f, 34f), Hide, 18);

            // 分隔线
            var line = new GameObject("Line", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(panel.transform, false);
            var lrt = line.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 1f); lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -54f);
            lrt.sizeDelta = new Vector2(-32f, 2f);
            line.GetComponent<Image>().color = new Color(0.95f, 0.80f, 0.45f, 0.35f);
            line.GetComponent<Image>().raycastTarget = false;

            for (int i = 0; i < MaxRows; i++)
            {
                int idx = i;
                var rowGo = new GameObject("Row" + i, typeof(RectTransform), typeof(Image));
                rowGo.transform.SetParent(panel.transform, false);
                var rrt = rowGo.GetComponent<RectTransform>();
                rrt.anchorMin = rrt.anchorMax = new Vector2(0f, 1f);
                rrt.pivot = new Vector2(0f, 1f);
                rrt.anchoredPosition = new Vector2(16f, -64f - i * 76f);
                rrt.sizeDelta = new Vector2(768f, 70f);
                var bg = rowGo.GetComponent<Image>();
                bg.color = new Color(0.13f, 0.13f, 0.16f, 1f);
                bg.raycastTarget = false;

                var r = new Row();
                r.go = rowGo;
                r.bg = bg;
                r.title = Place(MakeText(rowGo.transform, "Title", "", 17, new Color(0.94f, 0.92f, 0.86f, 1f), TextAnchor.MiddleLeft), new Vector2(14f, -8f), new Vector2(560f, 24f));
                r.sub = Place(MakeText(rowGo.transform, "Sub", "", 12, new Color(0.66f, 0.68f, 0.74f, 1f), TextAnchor.UpperLeft), new Vector2(14f, -32f), new Vector2(630f, 34f));
                r.sub.lineSpacing = 1.05f;

                var btnGo = new GameObject("Btn_Claim", typeof(RectTransform));
                btnGo.transform.SetParent(rowGo.transform, false);
                var brt = btnGo.GetComponent<RectTransform>();
                brt.anchorMin = brt.anchorMax = new Vector2(1f, 0.5f);
                brt.pivot = new Vector2(1f, 0.5f);
                brt.anchoredPosition = new Vector2(-12f, 0f);
                brt.sizeDelta = new Vector2(104f, 34f);
                var bimg = btnGo.AddComponent<Image>();
                bimg.color = UITheme.C("pal.btn_bg", new Color(0.24f, 0.19f, 0.10f, 1f));
                var btn = btnGo.AddComponent<Button>();
                btn.targetGraphic = bimg;
                btn.onClick.AddListener(() => OnClaim(r.mailId));
                var lbl = MakeText(btnGo.transform, "Label", "领取", 16, new Color(1f, 0.94f, 0.80f, 1f), TextAnchor.MiddleCenter);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = lbl.rectTransform.offsetMax = Vector2.zero;
                r.btn = btn;
                r.btnLabel = lbl;
                rows[i] = r;
            }

            emptyText = Place(MakeText(panel.transform, "Empty", "暂时没有邮件\n后台发东西时会先送到这里，再来领取", 20, new Color(0.60f, 0.62f, 0.68f, 1f), TextAnchor.MiddleCenter), new Vector2(0f, -200f), new Vector2(800f, 120f));
            emptyText.alignment = TextAnchor.MiddleCenter;

            MakeButton(panel.transform, "一键领取全部", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 16f), new Vector2(190f, 44f), () =>
            {
                var r = MailSystem.ClaimAll();
                if (UIManager.Instance != null) UIManager.Instance.ShowNotification(r);
                Refresh();
            }, 18);

            MakeButton(panel.transform, "清空已领", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(218f, 16f), new Vector2(140f, 44f), () =>
            {
                int n = MailSystem.ClearClaimed();
                if (UIManager.Instance != null) UIManager.Instance.ShowNotification("已清掉 " + n + " 封已领取的邮件");
                Refresh();
            }, 18);

            MakeButton(panel.transform, "关闭", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 16f), new Vector2(120f, 44f), Hide, 18);
        }

        void OnClaim(string mailId)
        {
            if (string.IsNullOrEmpty(mailId)) return;
            var r = MailSystem.Claim(mailId);
            if (UIManager.Instance != null)
            {
                var m = MailSystem.Find(mailId);
                if (r == "ok") UIManager.Instance.ShowNotification("已领取：" + (m != null ? MailSystem.Display(m) : ""));
                else UIManager.Instance.ShowNotification(r);
            }
            Refresh();
        }

        void Refresh()
        {
            if (headText != null)
            {
                var listAll = MailSystem.List;
                headText.text = "未领 " + MailSystem.Unclaimed + " 封　共 " + listAll.Count + " 封";
            }

            // 未领的排前面（新→旧），已领取的随后
            var pool = new System.Collections.Generic.List<MailItem>();
            var list = MailSystem.List;
            for (int i = list.Count - 1; i >= 0; i--) if (list[i] != null && list[i].claimed == 0) pool.Add(list[i]);
            for (int i = list.Count - 1; i >= 0; i--) if (list[i] != null && list[i].claimed == 1) pool.Add(list[i]);

            for (int i = 0; i < MaxRows; i++)
            {
                var r = rows[i];
                if (r == null) continue;
                if (i < pool.Count)
                {
                    var m = pool[i];
                    r.go.SetActive(true);
                    r.mailId = m.id;
                    r.title.text = (m.claimed == 0 ? "● " : "") + m.title;
                    r.title.color = m.claimed == 0 ? new Color(0.98f, 0.90f, 0.70f, 1f) : new Color(0.80f, 0.80f, 0.84f, 1f);
                    r.sub.text = MailSystem.Display(m) + "　·　" + m.time + (string.IsNullOrEmpty(m.body) ? "" : "\n" + m.body);
                    r.bg.color = m.claimed == 0 ? new Color(0.17f, 0.16f, 0.13f, 1f) : new Color(0.11f, 0.11f, 0.13f, 1f);
                    r.btnLabel.text = m.claimed == 0 ? "领取" : "已领取";
                    r.btn.interactable = m.claimed == 0;
                    var img = r.btn.targetGraphic as Image;
                    if (img != null) img.color = m.claimed == 0
                        ? UITheme.C("pal.btn_bg", new Color(0.26f, 0.20f, 0.10f, 1f))
                        : new Color(0.16f, 0.16f, 0.18f, 1f);
                }
                else
                {
                    r.go.SetActive(false);
                    r.mailId = null;
                }
            }

            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(pool.Count == 0);
                emptyText.text = "暂时没有邮件\n后台发东西时会先送到这里，再来领取";
            }
        }
    }
}
