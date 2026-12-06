using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Pet
{
    /// <summary>
    /// 灵兽袋面板（按 X 开关）：列出已收服的灵兽、属性、成长进度，点一下切换出战/收回。
    /// 独立顶层画布（sortingOrder 255），不吃背包/HUD 的射线，和物品弹窗同一套做法。
    /// </summary>
    public class PetPanel : MonoBehaviour
    {
        public static PetPanel Instance { get; private set; }

        const int SortingOrder = 255;

        GameObject canvasObj;
        GameObject panel;
        RectTransform listRoot;
        Text emptyText;
        Text countText;
        bool visible;

        public bool IsOpen { get { return visible; } }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
            panel.SetActive(false);
        }

        void Update()
        {
            if (XiuXian.Core.KeyBindings.Down("PanelPet")) Toggle();
            if (visible && XiuXian.Core.KeyBindings.Down("Close")) Close();
        }

        public void Toggle()
        {
            if (visible) Close(); else Open();
        }

        public void Open()
        {
            if (panel == null) Build();
            visible = true;
            if (canvasObj != null) canvasObj.SetActive(true);
            if (panel != null) panel.SetActive(true);
            Refresh();
            XiuXian.Core.AudioSystem.Play("ui_open");
        }

        public void Close()
        {
            visible = false;
            if (panel != null) panel.SetActive(false);
            XiuXian.Core.AudioSystem.Play("ui_close");
        }

        void Build()
        {
            canvasObj = new GameObject("PetPanelCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            panel = new GameObject("PetPanelUI", typeof(RectTransform));
            panel.transform.SetParent(canvasObj.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(620f, 470f);
            rt.anchoredPosition = Vector2.zero;

            var bg = panel.AddComponent<Image>();
            bg.color = XiuXian.Core.UITheme.C("ui.c156");

            // 标题
            var title = MakeText(panel.transform, "Title", "灵 兽 袋", 24,
                XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(20f, -46f); trt.offsetMax = new Vector2(-20f, -10f);

            // 副标题（数量/出战提示）
            countText = MakeText(panel.transform, "Count", "", 15,
                XiuXian.Core.UITheme.C("ui.c051"), TextAnchor.MiddleLeft);
            var crt = countText.rectTransform;
            crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = new Vector2(22f, -72f); crt.offsetMax = new Vector2(-22f, -48f);

            // 列表容器
            var listGO = new GameObject("List", typeof(RectTransform));
            listGO.transform.SetParent(panel.transform, false);
            listRoot = listGO.GetComponent<RectTransform>();
            listRoot.anchorMin = new Vector2(0f, 0f); listRoot.anchorMax = new Vector2(1f, 1f);
            listRoot.offsetMin = new Vector2(18f, 46f); listRoot.offsetMax = new Vector2(-18f, -78f);
            var layout = listGO.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            // 空态提示
            emptyText = MakeText(panel.transform, "Empty", "", 16,
                XiuXian.Core.UITheme.C("ui.c051"), TextAnchor.MiddleCenter);
            var ert = emptyText.rectTransform;
            ert.anchorMin = new Vector2(0f, 0f); ert.anchorMax = new Vector2(1f, 1f);
            ert.offsetMin = new Vector2(30f, 60f); ert.offsetMax = new Vector2(-30f, -90f);
            emptyText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 关闭按钮（除了 X 还能点）
            var closeGO = new GameObject("CloseBtn", typeof(RectTransform));
            closeGO.transform.SetParent(panel.transform, false);
            var closert = closeGO.GetComponent<RectTransform>();
            closert.anchorMin = closert.anchorMax = new Vector2(1f, 1f);
            closert.pivot = new Vector2(1f, 1f);
            closert.sizeDelta = new Vector2(34f, 30f);
            closert.anchoredPosition = new Vector2(-10f, -8f);
            var closeImg = closeGO.AddComponent<Image>();
            closeImg.color = XiuXian.Core.UITheme.C("ui.c137");
            var closeBtn = closeGO.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(Close);
            var closeTxt = MakeText(closeGO.transform, "X", "×", 20, Color.white, TextAnchor.MiddleCenter);
            closeTxt.rectTransform.anchorMin = Vector2.zero;
            closeTxt.rectTransform.anchorMax = Vector2.one;
            closeTxt.rectTransform.offsetMin = closeTxt.rectTransform.offsetMax = Vector2.zero;

            var tip = MakeText(panel.transform, "Tip", "X 关闭　·　点灵兽切换出战/收回", 14,
                XiuXian.Core.UITheme.C("ui.c051"), TextAnchor.MiddleCenter);
            var trt2 = tip.rectTransform;
            trt2.anchorMin = new Vector2(0f, 0f); trt2.anchorMax = new Vector2(1f, 0f);
            trt2.pivot = new Vector2(0.5f, 0f);
            trt2.offsetMin = new Vector2(18f, 12f); trt2.offsetMax = new Vector2(-18f, 38f);
        }

        void Refresh()
        {
            if (listRoot == null) return;
            var mgr = PetManager.Instance;
            for (int i = listRoot.childCount - 1; i >= 0; i--)
                Destroy(listRoot.GetChild(i).gameObject);

            if (mgr == null || mgr.Roster.Count == 0)
            {
                if (emptyText != null)
                {
                    emptyText.gameObject.SetActive(true);
                    emptyText.text = "灵兽袋还是空的。\n击杀下面这些妖兽时有概率收服：\n" + SourceHint();
                }
                if (countText != null) countText.text = "已收服 0 只";
                return;
            }
            if (emptyText != null) emptyText.gameObject.SetActive(false);

            int n = 0;
            foreach (var inst in mgr.Roster)
            {
                if (inst == null) continue;
                var row = PetTable.Get(inst.id);
                if (row == null) continue;
                bool active = mgr.ActiveId == inst.id;
                BuildRow(inst, row, active);
                n++;
            }
            if (countText != null)
            {
                int max = Mathf.RoundToInt(XiuXian.Core.CombatTable.Value("pet_max", 6f));
                countText.text = $"已收服 {n}/{max} 只　·　一次只能带一只出阵";
            }
        }

        static string SourceHint()
        {
            var rows = PetTable.All;
            var sb = new System.Text.StringBuilder();
            int shown = 0;
            foreach (var r in rows)
            {
                if (shown >= 6) break;
                if (sb.Length > 0) sb.Append("　");
                sb.Append(r.source).Append("→").Append(r.name).Append($"({Mathf.RoundToInt(r.captureChance * 100f)}%)");
                shown++;
            }
            return sb.Length == 0 ? "（灵兽表_Pet.csv 为空，请检查表）" : sb.ToString();
        }

        void BuildRow(PetManager.PetInstance inst, PetTable.Row row, bool active)
        {
            var mgr = PetManager.Instance;
            float atk = mgr != null ? mgr.AttackOf(inst) : row.baseAttack;
            float hp = mgr != null ? mgr.HealthOf(inst) : row.baseHealth;
            float def = mgr != null ? mgr.DefenseOf(inst) : row.baseDefense;
            long need = mgr != null ? mgr.ExpNeed(inst) : 100;
            float expPct = need > 0 ? Mathf.Clamp01((float)inst.exp / need) : 0f;

            var rowGO = new GameObject("Pet_" + row.id, typeof(RectTransform));
            rowGO.transform.SetParent(listRoot, false);
            var rt = rowGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, 62f);
            var img = rowGO.AddComponent<Image>();
            img.color = active ? XiuXian.Core.UITheme.C("ui.c137") : XiuXian.Core.UITheme.C("ui.c180");

            var name = MakeText(rowGO.transform, "Name", row.name + (active ? "　【出战中】" : ""), 18,
                active ? Color.white : XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleLeft);
            var nrt = name.rectTransform;
            nrt.anchorMin = new Vector2(0f, 1f); nrt.anchorMax = new Vector2(0.62f, 1f);
            nrt.pivot = new Vector2(0f, 1f);
            nrt.offsetMin = new Vector2(12f, -30f); nrt.offsetMax = new Vector2(0f, -4f);

            var detail = MakeText(rowGO.transform, "Detail",
                $"Lv.{inst.level} · {row.tier} · 攻 {atk:F0} / 防 {def:F0} / 血 {hp:F0} · 经验 {expPct * 100f:F0}%",
                14, XiuXian.Core.UITheme.C("ui.c050"), TextAnchor.MiddleLeft);
            var drt = detail.rectTransform;
            drt.anchorMin = new Vector2(0f, 0f); drt.anchorMax = new Vector2(0.72f, 0f);
            drt.pivot = new Vector2(0f, 0f);
            drt.offsetMin = new Vector2(12f, 8f); drt.offsetMax = new Vector2(0f, 32f);

            // 出战/收回按钮
            var btnGO = new GameObject("ActBtn", typeof(RectTransform));
            btnGO.transform.SetParent(rowGO.transform, false);
            var brt = btnGO.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 0.5f);
            brt.pivot = new Vector2(1f, 0.5f);
            brt.sizeDelta = new Vector2(92f, 34f);
            brt.anchoredPosition = new Vector2(-10f, 0f);
            var bimg = btnGO.AddComponent<Image>();
            bimg.color = active ? XiuXian.Core.UITheme.C("ui.c163") : XiuXian.Core.UITheme.C("ui.c156");
            var btn = btnGO.AddComponent<Button>();
            btn.targetGraphic = bimg;
            string pid = inst.id;
            btn.onClick.AddListener(() =>
            {
                if (PetManager.Instance != null) PetManager.Instance.SetActive(pid);
                Refresh();
            });
            var label = MakeText(btnGO.transform, "Label", active ? "收回" : "出战", 16, Color.white, TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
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
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }
    }
}
