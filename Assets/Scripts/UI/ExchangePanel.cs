using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.UI
{
    /// <summary>
    /// 碎片兑换面板：拿器魂换装备/缘签/丹药，限购读 碎片兑换_Exchange.csv。
    /// </summary>
    public class ExchangePanel : MonoBehaviour
    {
        static ExchangePanel inst;
        public static ExchangePanel Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("ExchangePanel");
                    inst = go.AddComponent<ExchangePanel>();
                }
                return inst;
            }
        }

        Canvas ownCanvas;
        GameObject panel;
        Text headText;
        Text gapBtnLabel;
        bool visible;
        bool onlyGaps;
        float timer;
        readonly Dictionary<string, GameObject> rowsById = new Dictionary<string, GameObject>();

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
            var cgo = new GameObject("ExchangeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            ownCanvas = cgo.GetComponent<Canvas>();
            ownCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ownCanvas.sortingOrder = 215;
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

            var t = MakeText(go.transform, "Label", label, 17, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return t;
        }

        string CycleName(string cycle)
        {
            switch ((cycle ?? "").ToLowerInvariant())
            {
                case "day": return "每日限购";
                case "month": return "每月限购";
                default: return "每周限购";
            }
        }

        void Build()
        {
            var canvas = FindScreenCanvas();
            panel = new GameObject("ExchangePanelUI", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(780f, 560f);
            rt.anchoredPosition = Vector2.zero;
            var bgc = UITheme.C("ui.c200");
            bgc.a = 1f;
            panel.AddComponent<Image>().color = bgc;

            var canvasRect = canvas.GetComponent<RectTransform>().rect;
            float fit = Mathf.Min(1f, canvasRect.width * 0.94f / 780f, canvasRect.height * 0.94f / 560f);
            panel.transform.localScale = new Vector3(fit, fit, 1f);

            var title = MakeText(panel.transform, "Title", "碎 片 兑 换", 28, UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -50f); trt.offsetMax = Vector2.zero;

            headText = MakeText(panel.transform, "Head", "", 16, UITheme.C("ui.c051"), TextAnchor.MiddleCenter);
            var hrt = headText.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.offsetMin = new Vector2(20f, -86f); hrt.offsetMax = new Vector2(-20f, -52f);

            float rowH = 82f;
            int i = 0;
            foreach (var row in ExchangeTable.All)
            {
                var rowGo = new GameObject("Ex_" + row.id, typeof(RectTransform));
                rowGo.transform.SetParent(panel.transform, false);
                var rr = rowGo.GetComponent<RectTransform>();
                rr.anchorMin = new Vector2(0f, 1f); rr.anchorMax = new Vector2(1f, 1f);
                rr.pivot = new Vector2(0.5f, 1f);
                rr.offsetMin = new Vector2(24f, -100f - rowH * (i + 1) + 10f);
                rr.offsetMax = new Vector2(-24f, -100f - rowH * i);
                rowGo.AddComponent<Image>().color = UITheme.C("ui.c202");

                var nameTxt = MakeText(rowGo.transform, "Name", row.itemName, 18, UITheme.C("pal.gold_light"), TextAnchor.MiddleLeft);
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.42f, 1f);
                nameTxt.rectTransform.offsetMin = new Vector2(16f, 0f);
                nameTxt.rectTransform.offsetMax = Vector2.zero;

                var costTxt = MakeText(rowGo.transform, "Cost", $"耗器魂 {row.cost}", 16, UITheme.C("ui.c050"), TextAnchor.MiddleLeft);
                costTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
                costTxt.rectTransform.anchorMax = new Vector2(0.42f, 0.5f);
                costTxt.rectTransform.offsetMin = new Vector2(16f, 0f);
                costTxt.rectTransform.offsetMax = Vector2.zero;

                var leftTxt = MakeText(rowGo.transform, "Left", "", 15, UITheme.C("ui.c051"), TextAnchor.MiddleLeft);
                leftTxt.rectTransform.anchorMin = new Vector2(0.42f, 0f);
                leftTxt.rectTransform.anchorMax = new Vector2(0.80f, 1f);
                leftTxt.rectTransform.offsetMin = Vector2.zero;
                leftTxt.rectTransform.offsetMax = Vector2.zero;

                string rid = row.id;
                var btn = MakeButton(rowGo.transform, "兑换", new Vector2(606f, -19f), new Vector2(80f, 44f), () => DoExchange(rid));
                rowsById[row.id] = rowGo;

                i++;
            }

            MakeButton(panel.transform, "关闭 Esc", new Vector2(24f, -500f), new Vector2(140f, 46f), Hide);
            gapBtnLabel = MakeButton(panel.transform, "只看缺口", new Vector2(184f, -500f), new Vector2(150f, 46f), ToggleGaps);
            MakeButton(panel.transform, "一键补齐图鉴", new Vector2(356f, -500f), new Vector2(180f, 46f), FillGaps);
        }

        /// <summary>是否已拥有（图鉴里记过，或背包/已装备里正拿着）。</summary>
        bool Owned(ExchangeTable.Row row)
        {
            var gm = GameManager.Instance;
            if (gm == null) return false;
            if (gm.gacha != null && gm.gacha.collection.Contains(row.itemId)) return true;
            var player = gm.GetPlayer();
            var inv = player != null ? player.GetComponent<XiuXian.Inventory.InventorySystem>() : null;
            if (inv != null)
            {
                foreach (var slot in inv.inventory)
                    if (slot != null && slot.itemData != null && slot.itemData.name == "CSV:" + row.itemId) return true;
            }
            return false;
        }

        public void ToggleGaps()
        {
            onlyGaps = !onlyGaps;
            if (gapBtnLabel != null) gapBtnLabel.text = onlyGaps ? "显示全部" : "只看缺口";
            Refresh();
        }

        /// <summary>按限购与器魂余额，把还没拥有的兑换项挨个买一遍（贵的最后）。</summary>
        public void FillGaps()
        {
            var todo = new List<ExchangeTable.Row>();
            foreach (var r in ExchangeTable.All)
                if (!Owned(r) && XiuXian.Gacha.ExchangeSystem.Left(r) > 0) todo.Add(r);
            todo.Sort((a, b) => a.cost.CompareTo(b.cost));

            int okCount = 0, spent = 0;
            foreach (var r in todo)
            {
                string msg;
                if (!XiuXian.Gacha.ExchangeSystem.Buy(r.id, out msg)) continue;
                okCount++;
                spent += r.cost;
            }

            string note = okCount > 0
                ? $"已补齐 {okCount} 件缺口，耗器魂 {spent}"
                : (todo.Count == 0 ? "图鉴没有缺口（或限购已满）" : "器魂不足，一件也补不了");
            if (UIManager.Instance != null) UIManager.Instance.ShowNotification(note);
            Refresh();
        }

        void DoExchange(string id)
        {
            string msg;
            bool ok = XiuXian.Gacha.ExchangeSystem.Buy(id, out msg);
            if (UIManager.Instance != null) UIManager.Instance.ShowNotification(msg);
            Refresh();
        }

        void Refresh()
        {
            if (headText == null) return;
            var gm = GameManager.Instance;
            int frags = gm != null && gm.gacha != null ? gm.gacha.fragments : 0;
            int gaps = 0;
            foreach (var r in ExchangeTable.All) if (!Owned(r)) gaps++;
            headText.text = $"当前器魂 <color=#C08CFF>{frags}</color>    <color=#8A93A6>图鉴缺口 {gaps} 件 · 抽到重复装备转器魂，这里能换回指定藏品</color>";

            foreach (var row in ExchangeTable.All)
            {
                var go = rowsById.ContainsKey(row.id) ? rowsById[row.id] : null;
                if (go == null) continue;
                bool owned = Owned(row);
                go.SetActive(!onlyGaps || !owned);

                var leftTxt = go.transform.Find("Left")?.GetComponent<Text>();
                if (leftTxt == null) continue;
                int left = XiuXian.Gacha.ExchangeSystem.Left(row);
                string leftStr = left == int.MaxValue ? "不限购" : $"{CycleName(row.cycle)} 剩 {left}/{row.limit}";
                if (owned) leftStr += " · 已有";
                string color = owned ? "#8A93A6" : (left == 0 ? "#8A93A6" : "#6EE87A");
                leftTxt.text = $"<color={color}>{leftStr}</color>";
            }
        }
    }
}
