using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Data;
using XiuXian.Character;
using XiuXian.Cultivation;

namespace XiuXian.UI
{
    /// <summary>
    /// 全局 UI 管理器 —— 挂在 Canvas 上
    /// 管理所有面板的开关、HUD 数据绑定
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("HUD 元素")]
        public Slider healthBar;
        public Slider manaBar;
        public Slider expBar;
        public Slider cultivationBar;
        public Text healthBarText;      // 条内进度数字（运行时自动创建）
        public Text manaBarText;
        public Text expBarText;
        public Text cultivationBarText;
        public Text levelText;
        public Text realmText;
        public Text classNameText;
        public Text spiritStoneText;
        public Text goldText;

        [Header("修炼状态")]
        public GameObject meditationIndicator; // 打坐中显示的指示器
        public Text cultivationRateText;

        [Header("面板（按对应按键开关）")]
        public GameObject inventoryPanel;  // B 键
        public GameObject cultivationPanel; // C 键
        public GameObject equipmentPanel;  // E 键
        public GameObject skillPanel;      // K 键

        [Header("背包列表")]
        public Transform inventoryContent; // 物品条目的父容器（由搭建脚本生成）

        [Header("装备列表")]
        public Transform equipmentContent; // 已穿戴槽位条目的父容器（由搭建脚本生成）

        [Header("商店（走近商人按 F）")]
        public GameObject shopPanel;        // 商店面板
        public Transform shopBuyContent;    // 买列表容器
        public Transform shopSellContent;   // 卖列表容器
        public Text shopTitleText;          // 商店名/货币显示
        public Button shopCloseButton;      // 商城关闭按钮

        [Header("技能栏")]
        public Image[] skillIcons = new Image[6];
        public Image[] skillCooldownOverlays = new Image[6]; // 冷却遮罩
        public Text[] skillNameTexts = new Text[6];          // 槽位上的技能名（旧场景可为空）
        public Text[] skillCostTexts = new Text[6];          // 槽位下的耗蓝/冷却秒数

        [Header("提示")]
        public Text notificationText;
        public float notificationDuration = 3f;

        public CharacterStats playerStats;
        private CultivationSystem cultivation;
        private Inventory.InventorySystem inventory;
        private SkillManager skillManager;
        private float notificationTimer;
        private readonly List<GameObject> inventoryRows = new List<GameObject>();
        private readonly List<GameObject> equipmentRows = new List<GameObject>();
        private readonly List<GameObject> shopBuyRows = new List<GameObject>();
        private readonly List<GameObject> shopSellRows = new List<GameObject>();

        // 缓存货币栏引用，避免每次Find
        private Text _cachedGoldTxt;
        private Text _cachedStoneTxt;
        private Text _cachedJadeTxt;
        private Shop.ShopSystem currentShop; // 当前正在交易的商人

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            // 动态创建通知文字，不用手动拖
            if (notificationText == null)
            {
                // 通知挂在独立最顶层画布（270，高于背包 250 / 物品弹窗 260），
                // 否则背包/弹窗打开时提示被不透明面板压住，玩家看不到失败原因。
                var nCanvasGo = new GameObject("NotifyCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                var ncv = nCanvasGo.GetComponent<Canvas>();
                ncv.renderMode = RenderMode.ScreenSpaceOverlay;
                ncv.sortingOrder = 270;
                var nsc = nCanvasGo.GetComponent<CanvasScaler>();
                nsc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                nsc.referenceResolution = new Vector2(1280f, 720f);

                var notiGo = new GameObject("NotificationText", typeof(RectTransform));
                notiGo.transform.SetParent(ncv.transform, false);
                var notiRt = (RectTransform)notiGo.transform;
                notiRt.anchorMin = new Vector2(0.5f, 1f);
                notiRt.anchorMax = new Vector2(0.5f, 1f);
                notiRt.pivot = new Vector2(0.5f, 1f);
                notiRt.anchoredPosition = new Vector2(0, -80f);
                notiRt.sizeDelta = new Vector2(500f, 50f);
                var notiImg = notiGo.AddComponent<Image>();
                notiImg.color = XiuXian.Core.UITheme.C("ui.c055");
                notiImg.raycastTarget = false;
                var notiTxt = notiGo.AddComponent<Text>();
                notiTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                notiTxt.fontSize = 18;
                notiTxt.alignment = TextAnchor.MiddleCenter;
                notiTxt.color = Color.white;
                notiTxt.text = "";
                notiTxt.raycastTarget = false;
                notiGo.SetActive(false);
                notificationText = notiTxt;
            }

            // 初始隐藏所有面板
            if (inventoryPanel) inventoryPanel.SetActive(false);
            if (cultivationPanel) cultivationPanel.SetActive(false);
            if (equipmentPanel) equipmentPanel.SetActive(false);
            if (skillPanel) skillPanel.SetActive(false);
            if (shopPanel) shopPanel.SetActive(false);
            if (shopCloseButton) shopCloseButton.onClick.AddListener(CloseShop);
            if (meditationIndicator) meditationIndicator.SetActive(false);
            if (notificationText) notificationText.gameObject.SetActive(false);

            NormalizeBars();
            NormalizePanelTitles();
            ExtendSkillBarToTen();

            // 玩法面板统一抬到顶层 Canvas 并放大（B/C/E/K 与商店）
            XiuXian.Core.PanelLayer.Apply(cultivationPanel, new Vector2(640f, 500f));
            XiuXian.Core.PanelLayer.Apply(equipmentPanel, new Vector2(940f, 600f));
            XiuXian.Core.PanelLayer.Apply(skillPanel, new Vector2(820f, 580f));
            XiuXian.Core.PanelLayer.Apply(shopPanel, new Vector2(960f, 600f));
        }

        /// <summary>动态创建10格技能栏，全部用代码控制，不用Editor拖的。</summary>
        void ExtendSkillBarToTen()
        {
            var canvas = GetComponentInParent<Canvas>() ?? FindObjectOfType<Canvas>();
            if (canvas == null) return;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var icons = new Image[10];
            var overlays = new Image[10];
            var nameTexts = new Text[10];
            var costTexts = new Text[10];

            for (int i = 0; i < 10; i++)
            {
                var slot = new GameObject("SkillSlot_" + (i + 1), typeof(RectTransform));
                slot.transform.SetParent(canvas.transform, false);
                var srt = (RectTransform)slot.transform;
                srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0f);
                srt.anchoredPosition = new Vector2(-234f + i * 52f, 40f);
                srt.sizeDelta = new Vector2(48f, 60f);

                // 格子背景
                var bg = slot.AddComponent<Image>();
                bg.color = XiuXian.Core.UITheme.C("ui.c053");

                // 技能图标层
                var iconGO = new GameObject("Icon", typeof(RectTransform));
                iconGO.transform.SetParent(slot.transform, false);
                var irt = (RectTransform)iconGO.transform;
                irt.anchorMin = new Vector2(0.5f, 1f);
                irt.anchorMax = new Vector2(0.5f, 1f);
                irt.pivot = new Vector2(0.5f, 1f);
                irt.anchoredPosition = new Vector2(0f, -2f);
                irt.sizeDelta = new Vector2(44f, 44f);
                var icon = iconGO.AddComponent<Image>();
                icon.enabled = false;
                icon.raycastTarget = false;
                icons[i] = icon;

                // 冷却遮罩
                var ovGO = new GameObject("Cooldown", typeof(RectTransform));
                ovGO.transform.SetParent(slot.transform, false);
                var ort = (RectTransform)ovGO.transform;
                ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one;
                ort.offsetMin = ort.offsetMax = Vector2.zero;
                var ov = ovGO.AddComponent<Image>();
                ov.color = XiuXian.Core.UITheme.C("ui.c024");
                ov.type = Image.Type.Filled;
                ov.fillMethod = Image.FillMethod.Vertical;
                ov.fillAmount = 0f;
                overlays[i] = ov;
                ovGO.SetActive(false);

                // 键位角标
                var keyGO = new GameObject("KeyHint", typeof(RectTransform));
                keyGO.transform.SetParent(slot.transform, false);
                var krt = (RectTransform)keyGO.transform;
                krt.anchorMin = new Vector2(0f, 1f); krt.anchorMax = new Vector2(0f, 1f);
                krt.pivot = new Vector2(0f, 1f);
                krt.offsetMin = new Vector2(2f, -2f); krt.offsetMax = new Vector2(18f, -16f);
                var kt = keyGO.AddComponent<Text>();
                kt.font = font;
                kt.text = i == 9 ? "0" : (i + 1).ToString();
                kt.fontSize = 12;
                kt.alignment = TextAnchor.UpperLeft;
                kt.color = XiuXian.Core.UITheme.C("ui.c066");
                kt.raycastTarget = false;

                // 技能名
                var nGO = new GameObject("SkillName", typeof(RectTransform));
                nGO.transform.SetParent(slot.transform, false);
                var nrt = (RectTransform)nGO.transform;
                nrt.anchorMin = new Vector2(0f, 0f); nrt.anchorMax = new Vector2(1f, 0f);
                nrt.pivot = new Vector2(0.5f, 0f);
                nrt.anchoredPosition = new Vector2(0f, 16f);
                nrt.sizeDelta = new Vector2(48f, 14f);
                var nt = nGO.AddComponent<Text>();
                nt.font = font;
                nt.fontSize = 10;
                nt.alignment = TextAnchor.LowerCenter;
                nt.color = Color.white;
                nt.raycastTarget = false;
                nameTexts[i] = nt;

                // 耗蓝
                var cGO = new GameObject("SkillCost", typeof(RectTransform));
                cGO.transform.SetParent(slot.transform, false);
                var crt = (RectTransform)cGO.transform;
                crt.anchorMin = new Vector2(0f, 0f); crt.anchorMax = new Vector2(1f, 0f);
                crt.pivot = new Vector2(0.5f, 0f);
                crt.anchoredPosition = new Vector2(0f, 2f);
                crt.sizeDelta = new Vector2(48f, 12f);
                var ct = cGO.AddComponent<Text>();
                ct.font = font;
                ct.fontSize = 9;
                ct.alignment = TextAnchor.LowerCenter;
                ct.color = XiuXian.Core.UITheme.C("ui.c108");
                ct.raycastTarget = false;
                costTexts[i] = ct;
            }

            skillIcons = icons;
            skillCooldownOverlays = overlays;
            skillNameTexts = nameTexts;
            skillCostTexts = costTexts;
            Debug.Log("[技能栏] 10格技能栏全部用代码重建完成");
        }

        /// <summary>
        /// 修正面板标题：旧搭建脚本把标题轴心留在左上角，文字框从面板顶部中心
        /// 向右延伸 560px，标题画出面板外。运行时统一改为居中轴心。
        /// </summary>
        private void NormalizePanelTitles()
        {
            FixPanelTitle(inventoryPanel);
            FixPanelTitle(equipmentPanel);
            FixPanelTitle(cultivationPanel);
            FixPanelTitle(skillPanel);
        }

        int selectedSkillSlot = 0;
        GameObject[] skillSlotButtons;
        SkillManager sm; // 缓存SkillManager引用，避免每次都FindObjectOfType
        System.Collections.Generic.Dictionary<string, Sprite> iconCache; // 缓存技能图标
        string tempMsg = ""; // 临时提示信息，升级后显示

        // ===== 修炼面板（C 键）内容 =====
        Text cultInfoText, cultExpLabel, cultBrkLabel, cultStateText, cultBreakText, cultGainText;
        Image cultExpFill, cultBrkFill;
        float cultRefreshAt;

        void BuildCultivationPanelContent()
        {
            if (cultivationPanel == null) return;
            XiuXian.Core.PanelLayer.Apply(cultivationPanel, new Vector2(640f, 500f));
            var bg = cultivationPanel.GetComponent<Image>();
            if (bg == null) bg = cultivationPanel.AddComponent<Image>();
            bg.color = XiuXian.Core.UITheme.C("ui.c084");

            for (int i = cultivationPanel.transform.childCount - 1; i >= 0; i--)
            {
                var ch = cultivationPanel.transform.GetChild(i);
                if (ch.name != "Title") Destroy(ch.gameObject);
            }

            cultInfoText = MakeCultText("CultInfo", 14, new Vector2(20f, -48f), new Vector2(600f, 168f), TextAnchor.UpperLeft);
            var cultTitle = MakeCultText("CultHead", 16, new Vector2(20f, -12f), new Vector2(600f, 26f), TextAnchor.MiddleLeft);
            cultTitle.text = "修炼 · 境界与修为";
            cultTitle.color = XiuXian.Core.UITheme.C("pal.gold_soft");

            cultExpLabel = MakeCultText("ExpLabel", 13, new Vector2(20f, -216f), new Vector2(600f, 20f), TextAnchor.MiddleLeft);
            cultExpFill = MakeCultBar("ExpBar", new Vector2(20f, -240f), new Vector2(600f, 16f), "ui.c111", "pal.gold_soft");
            cultBrkLabel = MakeCultText("BrkLabel", 13, new Vector2(20f, -268f), new Vector2(600f, 20f), TextAnchor.MiddleLeft);
            cultBrkFill = MakeCultBar("BrkBar", new Vector2(20f, -292f), new Vector2(600f, 16f), "ui.c111", "ui.c226");

            MakeCultButton("打坐/停 (M)", new Vector2(20f, -338f), new Vector2(150f, 42f), () =>
            {
                if (cultivation != null) cultivation.ToggleMeditation();
                RefreshCultivationPanelContent();
            });
            MakeCultButton("突破 (Tab)", new Vector2(182f, -338f), new Vector2(150f, 42f), () =>
            {
                if (cultivation == null) return;
                var p = playerStats != null ? playerStats.profile : null;
                if (p != null && p.level < 9)
                    ShowNotification(XiuXian.Core.TextTable.Format("BREAK_NeedLevel", "升满本境界 9 级才能突破（当前 {0}/9）", p.level));
                else
                    ShowNotification(cultivation.TryBreakthrough()
                        ? XiuXian.Core.TextTable.Get("BREAK_Ok", "突破成功！")
                        : XiuXian.Core.TextTable.Get("BREAK_Fail", "突破失败，心境不稳…"));
                RefreshCultivationPanelContent();
            });

            cultStateText = MakeCultText("State", 12, new Vector2(344f, -338f), new Vector2(156f, 42f), TextAnchor.MiddleLeft);

            // 下半区：突破门槛 + 修为构成（两块信息卡填满面板）
            MakeCultBox("CultLowerBox", new Vector2(16f, -388f), new Vector2(608f, 100f));
            cultBreakText = MakeCultText("BreakCond", 13, new Vector2(20f, -396f), new Vector2(292f, 88f), TextAnchor.UpperLeft);
            cultGainText = MakeCultText("CultGain", 13, new Vector2(320f, -396f), new Vector2(292f, 88f), TextAnchor.UpperLeft);
            var divGo = new GameObject("CultDivider", typeof(RectTransform));
            divGo.transform.SetParent(cultivationPanel.transform, false);
            var divRt = (RectTransform)divGo.transform;
            divRt.anchorMin = divRt.anchorMax = new Vector2(0f, 1f);
            divRt.pivot = new Vector2(0f, 1f);
            divRt.anchoredPosition = new Vector2(312f, -392f);
            divRt.sizeDelta = new Vector2(1f, 92f);
            var divImg = divGo.AddComponent<Image>();
            divImg.color = XiuXian.Core.UITheme.C("pal.gold_soft");
            divImg.raycastTarget = false;

            RefreshCultivationPanelContent();
        }

        Text MakeCultText(string name, int size, Vector2 pos, Vector2 size2, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(cultivationPanel.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size2;
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.alignment = anchor;
            t.color = XiuXian.Core.UITheme.C("ui.c050");
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        Image MakeCultBar(string name, Vector2 pos, Vector2 size2, string bgKey, string fillKey)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(cultivationPanel.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size2;
            var bgImg = go.AddComponent<Image>();
            bgImg.color = XiuXian.Core.UITheme.C(bgKey);

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(go.transform, false);
            var frt = (RectTransform)fillGo.transform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(0f, 1f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            frt.sizeDelta = new Vector2(0f, 0f);
            frt.anchoredPosition = Vector2.zero;
            var fill = fillGo.AddComponent<Image>();
            fill.color = XiuXian.Core.UITheme.C(fillKey);
            return fill;
        }

        void MakeCultBox(string name, Vector2 pos, Vector2 size2)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(cultivationPanel.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size2;
            var img = go.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("ui.c111");
            img.raycastTarget = false;
        }

        void MakeCultButton(string label, Vector2 pos, Vector2 size2, UnityEngine.Events.UnityAction act)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform));
            go.transform.SetParent(cultivationPanel.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size2;
            var img = go.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("ui.c111");
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(act);

            var tGo = new GameObject("Text", typeof(RectTransform));
            tGo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)tGo.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tGo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 14;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.text = label;
        }

        void SetCultBar(Image fill, float ratio)
        {
            if (fill == null) return;
            var rt = fill.rectTransform;
            var parent = rt.parent as RectTransform;
            float w = parent != null ? parent.rect.width : 480f;
            rt.sizeDelta = new Vector2(w * Mathf.Clamp01(ratio), 0f);
        }

        void RefreshCultivationPanelContent()
        {
            if (cultivationPanel == null || cultInfoText == null) return;
            var p = playerStats != null ? playerStats.profile : null;

            string realmLine = "境界：未知";
            long cur = 0, need = 0;
            float rate = 0f, brk = 0f;
            bool meditating = false;
            if (p != null)
                realmLine = "境界：" + p.realm.GetName() + " · " + p.stage + "　本境界 " + p.level + "/9 级";
            if (cultivation != null)
            {
                cultivation.GetCultivationDisplay(out cur, out need);
                rate = cultivation.GetCultivationRate();
                brk = cultivation.GetBreakthroughProgress();
                meditating = cultivation.isMeditating;
            }

            var root = p != null && !string.IsNullOrEmpty(p.rootId) ? XiuXian.Core.RootTable.Get(p.rootId) : null;
            string rootLine = root != null
                ? "灵根：" + root.name + "（修炼 x" + XiuXian.Core.RootTable.CultSpeedMul(p.rootId).ToString("0.0") + "）"
                : "灵根：未觉醒（可去灵根台测灵根）";

            var meridian = FindObjectOfType<XiuXian.Cultivation.MeridianSystem>();
            string meridianLine = meridian != null
                ? "经脉：已通 " + meridian.Count + " / " + XiuXian.Core.MeridianTable.All.Count + " 穴"
                : "经脉：未初始化";

            string vipLine = "仙缘 " + XiuXian.Vip.VipSystem.Level + " 级 · 打坐加成 +" +
                             Mathf.RoundToInt(XiuXian.Vip.VipSystem.MeditationBonus * 100f) + "%";

            cultInfoText.text = realmLine + "\n" + rootLine + "\n" + meridianLine + "\n" + vipLine +
                                "\n修炼速度：" + (rate > 0f ? rate.ToString("0") + "/秒" : "未打坐（按 M 或下方按钮开始）");
            cultInfoText.color = XiuXian.Core.UITheme.C("ui.c050");

            cultExpLabel.text = "修为：" + cur + " / " + need + "　（" + (need > 0 ? (cur * 100f / need).ToString("0.0") : "0") + "%）";
            SetCultBar(cultExpFill, need > 0 ? cur / (float)need : 0f);

            cultBrkLabel.text = "突破进度：" + (brk * 100f).ToString("0.0") + "%　" +
                                (p != null && p.level >= 9 ? "（已满 9 级，可按 Tab 突破）" : "（需先升满 9 级）");
            SetCultBar(cultBrkFill, brk);

            if (cultStateText != null)
            {
                cultStateText.text = meditating ? "状态：打坐中" : "状态：站立";
                cultStateText.color = meditating ? XiuXian.Core.UITheme.C("pal.gold_soft") : XiuXian.Core.UITheme.C("ui.c050");
            }

            // 突破门槛：下一境界 / 等级 / 境界经验 / 成功率（全部取自境界数据与存档，不写死）
            if (cultBreakText != null)
            {
                var nd = cultivation != null ? cultivation.GetNextRealmData() : null;
                long brkNeed = p != null ? p.GetRealmExpForBreakthrough() : 0;
                long brkHave = p != null ? p.realmExp : 0;
                float chance = 1f;
                bool tribulation = false;
                if (nd != null)
                {
                    tribulation = nd.requiresTribulation;
                    chance = p != null && p.realm == XiuXian.Data.CultivationRealm.Mortal
                        ? 1f
                        : Mathf.Clamp01(nd.baseBreakthroughChance + (p != null ? p.breakthroughChance : 0f));
                }
                string nextLine = nd != null
                    ? "下一境界：" + nd.realmName + (tribulation ? "（需渡劫）" : "")
                    : "下一境界：已至巅峰";
                string lvLine = p != null
                    ? "等级：" + p.level + "/9　境界经验：" + brkHave + " / " + brkNeed
                    : "等级：--";
                string chanceLine = nd != null
                    ? "成功率：" + (chance * 100f).ToString("0") + "%" + (p != null && p.level < 9 ? "（未满 9 级，尚不可突破）" : "")
                    : "成功率：--";
                cultBreakText.text = "◆ 突破门槛\n" + nextLine + "\n" + lvLine + "\n" + chanceLine;
            }

            // 修为构成：基础 × 角色 × 灵根 × 天候 × 仙缘，最终合计来自 GetCultivationRate
            if (cultGainText != null)
            {
                float baseRate = cultivation != null ? cultivation.baseCultivationRate : 0f;
                float charMul = playerStats != null ? playerStats.FinalCultivationSpeed : 1f;
                float rootMul = p != null ? XiuXian.Core.RootTable.CultSpeedMul(p.rootId) : 1f;
                float weatherMul = XiuXian.World.WeatherSystem.CultSpeedMul;
                float vipPct = XiuXian.Vip.VipSystem.MeditationBonus;
                cultGainText.text = "◆ 修为构成\n" +
                                    "基础：" + baseRate.ToString("0.#") + "/秒 × 角色 " + charMul.ToString("0.00") + "\n" +
                                    "× 灵根 " + rootMul.ToString("0.00") + " × 天候 " + weatherMul.ToString("0.00") + "\n" +
                                    "× 仙缘 +" + Mathf.RoundToInt(vipPct * 100f) + "%　合计 " +
                                    (rate > 0f ? rate.ToString("0.#") + "/秒" : "0（待打坐）");
            }
        }

        /// <summary>技能面板内容：5列2行网格小格子，点击选中显示详情</summary>
        void BuildSkillPanelContent()
        {
            if (skillPanel == null) return;
            XiuXian.Core.PanelLayer.Apply(skillPanel, new Vector2(820f, 580f));

            // 把面板背景改成不透明的深灰色
            var panelBg = skillPanel.GetComponent<Image>();
            if (panelBg == null) panelBg = skillPanel.AddComponent<Image>();
            panelBg.color = XiuXian.Core.UITheme.C("ui.c084"); // 不透明

            var sm = FindObjectOfType<SkillManager>();
            if (sm == null) return;
            // 清空旧内容
            for (int i = skillPanel.transform.childCount - 1; i >= 0; i--)
            {
                var child = skillPanel.transform.GetChild(i);
                if (child.name != "Title") Destroy(child.gameObject);
            }
            skillSlotButtons = new GameObject[10];
            // 5列2行网格：格子 90×70，间距 10；放大后整体居中
            float cellW = 90f;
            float cellH = 70f;
            var prt2 = skillPanel.GetComponent<RectTransform>();
            float panelW = prt2 != null ? prt2.sizeDelta.x : 820f;
            float gridW = 5f * cellW + 4f * 10f;
            float startX = Mathf.Max(20f, (panelW - gridW) * 0.5f);
            float startY = -70f;
            for (int i = 0; i < 10; i++)
            {
                int slot = i;
                int col = i % 5;
                int row = i / 5;
                float x = startX + col * (cellW + 10f);
                float y = startY - row * (cellH + 10f);
                // 格子背景
                var cellGo = new GameObject($"SkillCell_{i}", typeof(RectTransform));
                cellGo.transform.SetParent(skillPanel.transform, false);
                var crt = (RectTransform)cellGo.transform;
                crt.anchorMin = crt.anchorMax = new Vector2(0f, 1f);
                crt.pivot = new Vector2(0f, 1f);
                crt.anchoredPosition = new Vector2(x, y);
                crt.sizeDelta = new Vector2(cellW, cellH);
                var cimg = cellGo.AddComponent<Image>();
                cimg.color = XiuXian.Core.UITheme.C("ui.c111"); // 不透明背景
                // 格子文字（技能名+等级）
                var txtGo = new GameObject("Text", typeof(RectTransform));
                txtGo.transform.SetParent(cellGo.transform, false);
                var trt = (RectTransform)txtGo.transform;
                trt.anchorMin = new Vector2(0f, 0f);
                trt.anchorMax = new Vector2(1f, 0f);
                trt.offsetMin = new Vector2(0f, 0f);
                trt.offsetMax = new Vector2(0f, 20f);
                var txt = txtGo.AddComponent<Text>();
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                txt.fontSize = 11;
                txt.alignment = TextAnchor.LowerCenter;
                txt.color = Color.white;
                txt.text = ""; // 文字在RefreshSkillPanelContent里设置

                // 格子图标
                var iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.transform.SetParent(cellGo.transform, false);
                var irt = (RectTransform)iconGo.transform;
                irt.anchorMin = new Vector2(0.5f, 1f);
                irt.anchorMax = new Vector2(0.5f, 1f);
                irt.pivot = new Vector2(0.5f, 0.5f);
                irt.anchoredPosition = new Vector2(0f, -22f);
                irt.sizeDelta = new Vector2(40f, 40f);
                var icon = iconGo.AddComponent<Image>();
                icon.color = Color.white;
                // 点击选中
                var btn = cellGo.AddComponent<Button>();
                btn.onClick.AddListener(() => {
                    selectedSkillSlot = slot;
                    RefreshSkillPanelContent();
                });
                skillSlotButtons[i] = cellGo;
            }
            // 详情区：在网格下方
            var detailGo = new GameObject("SkillDetail", typeof(RectTransform));
            detailGo.transform.SetParent(skillPanel.transform, false);
            var drt = (RectTransform)detailGo.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0f, 1f);
            drt.pivot = new Vector2(0f, 1f);
            drt.anchoredPosition = new Vector2(20f, -250f);
            drt.sizeDelta = new Vector2(780f, 300f);
            var dimg = detailGo.AddComponent<Image>();
            dimg.color = XiuXian.Core.UITheme.C("ui.c112"); // 不透明
            // 详情文字
            var dtxtGo = new GameObject("DetailText", typeof(RectTransform));
            dtxtGo.transform.SetParent(detailGo.transform, false);
            var dtrt = (RectTransform)dtxtGo.transform;
            dtrt.anchorMin = new Vector2(0f, 1f);
            dtrt.anchorMax = new Vector2(1f, 1f);
            dtrt.pivot = new Vector2(0f, 1f);
            dtrt.anchoredPosition = new Vector2(15f, -15f);
            dtrt.sizeDelta = new Vector2(-30f, 120f);
            var dtxt = dtxtGo.AddComponent<Text>();
            dtxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            dtxt.fontSize = 14;
            dtxt.alignment = TextAnchor.UpperLeft;
            dtxt.color = Color.white;
            dtxt.text = "";
            // 升级按钮
            var upBtnGo = new GameObject("UpgradeBtn", typeof(RectTransform));
            upBtnGo.transform.SetParent(detailGo.transform, false);
            var urt = (RectTransform)upBtnGo.transform;
            urt.anchorMin = urt.anchorMax = new Vector2(1f, 0f);
            urt.pivot = new Vector2(1f, 0f);
            urt.anchoredPosition = new Vector2(-15f, 15f);
            urt.sizeDelta = new Vector2(100f, 40f); // 按钮小一点，就放"升级"两个字
            var uimg = upBtnGo.AddComponent<Image>();
            uimg.color = XiuXian.Core.UITheme.C("ui.c113"); // 绿色按钮
            // 升级失败提示文字，紧跟在详情文字下面一行
            var costGo = new GameObject("CostText", typeof(RectTransform));
            costGo.transform.SetParent(detailGo.transform, true);
            var costRt = (RectTransform)costGo.transform;
            costRt.anchorMin = new Vector2(0, 1);
            costRt.anchorMax = new Vector2(1, 1);
            costRt.pivot = new Vector2(0, 1);
            costRt.anchoredPosition = new Vector2(15f, -118f); // 紧挨着升级消耗下面一行
            costRt.sizeDelta = new Vector2(-30f, 25f);
            var costTxt = costGo.AddComponent<Text>();
            costTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            costTxt.fontSize = 14;
            costTxt.alignment = TextAnchor.UpperLeft;
            costTxt.color = Color.yellow;
            costTxt.text = "";
            costTxt.raycastTarget = false;
            // 按钮里面的"升级"两个字
            var utxtGo = new GameObject("Text", typeof(RectTransform));
            utxtGo.transform.SetParent(upBtnGo.transform, true);
            var utrt = (RectTransform)utxtGo.transform;
            utrt.anchorMin = new Vector2(0,0);
            utrt.anchorMax = new Vector2(1,1);
            utrt.offsetMin = new Vector2(0,0);
            utrt.offsetMax = new Vector2(0,0);
            var utxt = utxtGo.AddComponent<Text>();
            utxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            utxt.fontSize = 16;
            utxt.fontStyle = FontStyle.Bold;
            utxt.alignment = TextAnchor.MiddleCenter;
            utxt.color = Color.white;
            utxt.text = "升级";
            utxt.raycastTarget = false;
            var ubtn = upBtnGo.AddComponent<Button>();
            ubtn.onClick.AddListener(() => {
                bool success = sm.UpgradeSkill(selectedSkillSlot);
                if (success)
                {
                    tempMsg = "升级成功！";
                }
                else
                {
                    tempMsg = $"升级失败：{sm.lastUpgradeFailReason}";
                }
                RefreshSkillPanelContent();
            });
            RefreshSkillPanelContent();
        }

        /// <summary>刷新技能面板内容显示</summary>
        void RefreshSkillPanelContent()
        {
            if (skillPanel == null) return;
            // 缓存SkillManager引用，不要每次都FindObjectOfType
            if (sm == null) sm = FindObjectOfType<SkillManager>();
            if (sm == null) return;
            // 更新格子显示
            for (int i = 0; i < 10; i++)
            {
                if (skillSlotButtons == null || i >= skillSlotButtons.Length) break;
                var cellGo = skillSlotButtons[i];
                if (cellGo == null) continue;
                var txt = cellGo.transform.Find("Text").GetComponent<Text>();
                var cimg = cellGo.GetComponent<Image>();
                var skill = sm.equippedSkills[i];
                if (skill == null)
                {
                    txt.text = $"{i+1}.\n(空)";
                    cimg.color = XiuXian.Core.UITheme.C("ui.c114");
                    continue;
                }
                txt.text = $"{skill.skillName}\nLv.{skill.skillLevel}";
                // 加载技能图标（缓存，不要每次都Resources.Load）
                var icon = cellGo.transform.Find("Icon").GetComponent<Image>();
                if (!string.IsNullOrEmpty(skill.iconPath))
                {
                    if (iconCache == null) iconCache = new System.Collections.Generic.Dictionary<string, Sprite>();
                    if (!iconCache.TryGetValue(skill.iconPath, out var sprite))
                    {
                        var tex = Resources.Load<Texture2D>(skill.iconPath);
                        if (tex != null)
                        {
                            Rect rect = new Rect(0, 0, tex.width, tex.height);
                            sprite = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f));
                        }
                        iconCache[skill.iconPath] = sprite;
                    }
                    icon.sprite = sprite;
                }
                // 选中高亮
                cimg.color = (i == selectedSkillSlot)
                    ? XiuXian.Core.UITheme.C("ui.c115")
                    : XiuXian.Core.UITheme.C("ui.c116");
            }
            // 更新详情
            var detailGo = skillPanel.transform.Find("SkillDetail");
            if (detailGo == null) return;
            var dtxt = detailGo.transform.Find("DetailText").GetComponent<Text>();
            var upBtn = detailGo.transform.Find("UpgradeBtn");
            var utxt = upBtn.transform.Find("Text").GetComponent<Text>();
            var costTxt = detailGo.transform.Find("CostText").GetComponent<Text>();
            var sk = sm.equippedSkills[selectedSkillSlot];
            if (sk == null)
            {
                dtxt.text = "空槽位";
                utxt.text = "升级";
                costTxt.text = "";
                return;
            }
            // 技能类型：攻击型 vs 辅助型
            string[] atkSkills = { "剑气斩", "横扫千军", "五雷诀", "火凤燎原", "万剑归宗" };
            bool isAttack = System.Array.Exists(atkSkills, s => s == sk.skillName);
            string typeStr = isAttack ? "攻击型" : "辅助型";
            string bonusStr = isAttack ? "每级伤害+15%" : "每级效果+15%";
            string desc = sk.skillName switch {
                "剑气斩" => "近身后挥剑造成物理伤害",
                "横扫千军" => "横扫周围敌人，AOE物理伤害",
                "铁甲术" => "穿上铁甲，提升防御值",
                "回春术" => "恢复自身生命值",
                "疾风步" => "向前快速冲刺一段距离",
                "五雷诀" => "召唤雷电轰击敌人",
                "火凤燎原" => "火凤灼烧大范围敌人",
                "金刚不坏" => "3秒内免疫所有伤害",
                "剑影分身" => "10秒内攻击+50%",
                "万剑归宗" => "终极技能，万剑齐发",
                _ => "未知技能"
            };
            float curCd = sk.cooldown * (1f - (sk.skillLevel - 1) * 0.05f);
            float nextCd = sk.cooldown * (1f - sk.skillLevel * 0.05f);
            // 计算当前和下一级的效果数值
            float curMult = 1 + (sk.skillLevel - 1) * 0.15f;
            float nextMult = 1 + sk.skillLevel * 0.15f;
            float curEff = sk.effectValue1 * curMult;
            float nextEff = sk.effectValue1 * nextMult;
            float addEff = nextEff - curEff;
            // 根据技能类型显示对应数值
            string effDesc;
            if (isAttack)
            {
                // 伤害型技能：根据攻击力计算伤害
                float atk = sm.GetComponent<XiuXian.Character.CharacterStats>().profile.attack;
                float curDmg = atk * 1.0f * curMult; // 基础伤害=攻击力
                float nextDmg = atk * 1.0f * nextMult;
                float addDmg = nextDmg - curDmg;
                effDesc = $"伤害：约{curDmg:F0} → 下一级约{nextDmg:F0} (+{addDmg:F0})";
            }
            else
            {
                effDesc = sk.effectType switch
                {
                    "治疗" => $"恢复生命：{curEff:F0}% → 下一级 {nextEff:F0}% (+{addEff:F0}%)",
                    "加防御" => $"防御加成：{curEff:F0} → 下一级 {nextEff:F0} (+{addEff:F0})",
                    "加攻击" => $"攻击加成：{curEff:F0}% → 下一级 {nextEff:F0}% (+{addEff:F0}%)",
                    "护盾" => $"护盾值：{curEff:F0} → 下一级 {nextEff:F0} (+{addEff:F0})",
                    "免伤" => $"免伤时间：{curEff:F0}秒 → 下一级 {nextEff:F0}秒 (+{addEff:F0}秒)",
                    "加速" => $"冲刺距离：{curEff:F0} → 下一级 {nextEff:F0} (+{addEff:F0})",
                    _ => $"效果提升：+15%每级"
                };
            }
            int goldCost; long expCost;
            sm.GetUpgradeCost(selectedSkillSlot, out goldCost, out expCost);
            string maxTag = sk.skillLevel >= sk.maxSkillLevel ? "（满级）" : "";
            dtxt.text = $"<b>{sk.skillName}</b>  Lv.{sk.skillLevel}/10 {maxTag}\n" +
                $"类型：{typeStr}　冷却：{curCd:F1}s → 下一级 {nextCd:F1}s\n" +
                $"{desc}\n" +
                $"{effDesc}\n" +
                $"升级消耗：{goldCost}金 / {expCost}修为";
            utxt.text = "升级";
            if (!string.IsNullOrEmpty(tempMsg))
            {
                costTxt.text = tempMsg;
                tempMsg = ""; // 显示完就清空
            }
            else
            {
                costTxt.text = sk.skillLevel >= sk.maxSkillLevel ? "已满级" : $"{goldCost}金/{expCost}经验";
            }
        }

        private static void FixPanelTitle(GameObject panel)
        {
            if (panel == null) return;
            var titles = panel.GetComponentsInChildren<Text>(true);
            foreach (var t in titles)
            {
                if (!t.name.EndsWith("_Title")) continue;
                var rt = t.rectTransform;
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -30f);
            }
        }

        /// <summary>
        /// 状态条统一化：四条条子长度一律固定，进度与条内文字只在固定长度内显示，
        /// 文字写不下会被裁掉，绝不因为文字长短把条子撑大或撑小。
        /// 兼容旧场景：旧搭建脚本给 Fill 留了固定宽度，会让填充溢出轨道。
        /// </summary>
        private void NormalizeBars()
        {
            FixBar(healthBar);
            FixBar(manaBar);
            FixBar(expBar);
            FixBar(cultivationBar);
        }

        private static void FixBar(Slider bar)
        {
            if (bar == null) return;
            var fill = bar.fillRect;
            if (fill != null)
            {
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0f, 1f);
                fill.pivot = new Vector2(0f, 0.5f);
                fill.sizeDelta = Vector2.zero;   // 关键：清掉残留固定宽度，填充宽度只由进度决定
                fill.anchoredPosition = Vector2.zero;
            }
            var mask = bar.gameObject.GetComponent<RectMask2D>();
            if (mask == null) mask = bar.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector2.zero;
        }

        /// <summary>
        /// 绑定玩家引用（游戏启动时调用）
        /// </summary>
        public void BindPlayer(GameObject player)
        {
            playerStats = player.GetComponent<CharacterStats>();
            cultivation = player.GetComponent<CultivationSystem>();
            inventory = player.GetComponent<Inventory.InventorySystem>();
            skillManager = player.GetComponent<SkillManager>();

            if (playerStats != null)
            {
                playerStats.OnHealthChanged += UpdateHealthBar;
                playerStats.OnManaChanged += UpdateManaBar;
                playerStats.OnLevelUp += UpdateHUD;
                playerStats.OnStatsChanged += UpdateHUD;
            }

            if (cultivation != null)
            {
                cultivation.OnCultivationChanged += UpdateCultivationBar;
                cultivation.OnRealmChanged += UpdateHUD;
                cultivation.OnStageChanged += UpdateHUD;
                cultivation.OnMeditationChanged += OnMeditationToggled;
            }

            if (inventory != null)
            {
                inventory.OnInventoryChanged += RefreshInventoryUI;
                inventory.OnInventoryChanged += RefreshOpenShop;
                inventory.OnEquipmentChanged += UpdateHUD;
                // 关键：装备变化必须同时重建装备面板条目，
                // 否则在背包里穿戴后，控制台显示成功但装备面板仍是打开前的旧状态。
                inventory.OnEquipmentChanged += RefreshEquipmentUI;
            }

            UpdateHUD();
            UpdateHealthBar();
            UpdateManaBar();
            RefreshInventoryUI();
            RefreshEquipmentUI();
        }

        private void Update()
        {
            HandlePanelToggle();
            HandleSystemPanels();
            if (cultivationPanel != null && cultivationPanel.activeSelf && cultInfoText != null &&
                Time.unscaledTime - cultRefreshAt > 0.35f)
            {
                cultRefreshAt = Time.unscaledTime;
                RefreshCultivationPanelContent();
            }
            UpdateSkillCooldowns();
            UpdateNotification();
            // 每帧强制刷新血条蓝条，确保掉血实时显示
            UpdateHealthBar();
            UpdateManaBar();

            // 修炼速率实时显示
            if (cultivation != null && cultivationRateText != null)
            {
                float rate = cultivation.GetCultivationRate();
                cultivationRateText.text = rate > 0 ? $"修炼速度: {rate:F0}/秒" : "";
            }
        }

        // ================== 面板切换 ==================

        private void HandlePanelToggle()
        {
            // H 键邮箱（后台 GM 发放的东西在这里领取）
            if (XiuXian.Core.KeyBindings.Down("PanelMail"))
                MailPanel.Instance.Toggle();

            // B 键背包由新 InventoryPanel.cs 自行处理，这里不再开关旧面板
            if (XiuXian.Core.KeyBindings.Down("PanelCultivate"))
            {
                if (cultivationPanel != null && !cultivationPanel.activeSelf)
                {
                    if (cultivationPanel.transform.childCount <= 1) BuildCultivationPanelContent();
                    else RefreshCultivationPanelContent();
                }
                TogglePanel(cultivationPanel);
            }
            if (XiuXian.Core.KeyBindings.Down("PanelEquip"))
                TogglePanel(equipmentPanel);
            if (XiuXian.Core.KeyBindings.Down("PanelSkill"))
            {
                Debug.Log($"[输入诊断] K 到达 UIManager，skillPanel={(skillPanel == null ? "null" : skillPanel.name + "/active=" + skillPanel.activeSelf)} enabled={enabled} goActive={gameObject.activeInHierarchy}");
                if (skillPanel == null)
                {
                    var found = GameObject.Find("SkillPanel");
                    if (found != null) skillPanel = found;
                    Debug.Log($"[输入诊断] K 兜底查找 SkillPanel = {(skillPanel == null ? "未找到" : "已绑定")}");
                }
                if (skillPanel != null && !skillPanel.activeSelf)
                {
                    // 只第一次打开时重建面板，以后只刷新，避免卡顿
                    if (skillPanel.transform.childCount <= 1) // 只有Title的话说明还没建过
                        BuildSkillPanelContent();
                    else
                        RefreshSkillPanelContent();
                }
                TogglePanel(skillPanel);
                if (skillPanel != null && skillPanel.activeSelf) RefreshSkillPanelContent();
            }

            // Tab 键尝试突破（需境界内升满 9 级）
            if (XiuXian.Core.KeyBindings.Down("PanelBreakthrough") && cultivation != null)
            {
                var p = playerStats != null ? playerStats.profile : null;
                if (p != null && p.level < 9)
                    ShowNotification(XiuXian.Core.TextTable.Format("BREAK_NeedLevel", "升满本境界 9 级才能突破（当前 {0}/9，按 {1} 升级）", p.level, XiuXian.Core.KeyBindings.Label("PanelPill", "U")));
                else
                    ShowNotification(cultivation.TryBreakthrough()
                        ? XiuXian.Core.TextTable.Get("BREAK_Ok", "突破成功！")
                        : XiuXian.Core.TextTable.Get("BREAK_Fail", "突破失败，心境不稳…"));
            }

            // U 键手动升级一级
            if (XiuXian.Core.KeyBindings.Down("PanelPill") && playerStats != null)
            {
                ShowNotification(playerStats.TryLevelUp()
                    ? XiuXian.Core.TextTable.Get("LEVEL_Ok", "升级成功！")
                    : XiuXian.Core.TextTable.Get("LEVEL_NoExp", "经验不足，无法升级"));
            }
        }

        private void TogglePanel(GameObject panel)
        {
            if (panel == null) return;
            bool willOpen = !panel.activeSelf;
            panel.SetActive(willOpen);

            // 打开时按最新数据重建列表，避免面板显示上一次打开时的旧状态
            if (willOpen)
            {
                if (panel == equipmentPanel) RefreshEquipmentUI();
                else if (panel == inventoryPanel) RefreshInventoryUI();
            }
        }

        // ================== 商店 ==================

        /// <summary>
        /// 商人 NPC 调用：打开/关闭与该商人的交易面板
        /// </summary>
        public void ToggleShop(Shop.ShopSystem shop)
        {
            if (shopPanel == null || shop == null) return;

            if (shopPanel.activeSelf && currentShop == shop)
            {
                CloseShop();
                return;
            }

            currentShop = shop;
            XiuXian.Core.PanelLayer.Apply(shopPanel, new Vector2(960f, 600f));
            shopPanel.SetActive(true);
            RefreshShopUI();
            ShowNotification(XiuXian.Core.TextTable.Format("SHOP_Welcome", "欢迎光临{0}（按 {1} 关闭）", shop.shopName, XiuXian.Core.KeyBindings.Label("Interact", "F")));
        }

        /// <summary>
        /// 关闭当前商店；关闭按钮和商人离开范围时共用此入口
        /// </summary>
        public void CloseShop()
        {
            if (shopPanel != null) shopPanel.SetActive(false);
            currentShop = null;
        }

        public void CloseShop(Shop.ShopSystem shop)
        {
            if (shop != null && currentShop == shop) CloseShop();
        }

        private void RefreshOpenShop()
        {
            if (shopPanel != null && shopPanel.activeSelf && currentShop != null)
                RefreshShopUI();
        }

        /// <summary>
        /// 重建商店买/卖两个列表
        /// </summary>
        public void RefreshShopUI()
        {
            if (!Application.isPlaying || currentShop == null || playerStats == null || playerStats.profile == null) return;
            if (shopTitleText != null)
                shopTitleText.text = XiuXian.Core.TextTable.Format("ui.shop_title", "{0}  金币:{1}  灵石:{2}", currentShop.shopName, playerStats.profile.gold, playerStats.profile.spiritStones);

            // 买列表
            if (shopBuyContent != null)
            {
                for (int i = shopBuyRows.Count - 1; i >= 0; i--)
                    if (shopBuyRows[i] != null) Destroy(shopBuyRows[i]);
                shopBuyRows.Clear();

                foreach (var entry in currentShop.stock)
                {
                    if (entry == null || entry.item == null) continue;
                    shopBuyRows.Add(CreateShopBuyRow(entry));
                }
            }

            // 卖列表：背包中所有非空物品
            if (shopSellContent != null && inventory != null)
            {
                for (int i = shopSellRows.Count - 1; i >= 0; i--)
                    if (shopSellRows[i] != null) Destroy(shopSellRows[i]);
                shopSellRows.Clear();

                for (int i = 0; i < inventory.inventory.Count; i++)
                {
                    var slot = inventory.inventory[i];
                    if (slot == null || slot.IsEmpty) continue;
                    shopSellRows.Add(CreateShopSellRow(i, slot.itemData, slot.count));
                }
                if (shopSellRows.Count == 0)
                {
                    var empty = CreateLabel(shopSellContent, "EmptyTip", "背包没有可卖的物件", 18, Color.gray);
                    shopSellRows.Add(empty.gameObject);
                }
            }
        }

        private GameObject CreateShopBuyRow(Shop.ShopEntry entry)
        {
            var item = entry.item;
            Color rarity = GetItemRarityColor(item);
            bool spirit = entry.currency == CurrencyType.SpiritStone;
            bool affordable = playerStats != null && playerStats.profile != null &&
                (spirit ? playerStats.profile.spiritStones : playerStats.profile.gold) >= item.buyPrice;

            var row = NewShopRow(shopBuyContent, "Buy_" + item.itemName,
                XiuXian.Core.UITheme.C("ui.c083"), rarity);

            CreateRowIcon(row.transform, rarity, GetItemGlyph(item));

            var label = CreateLabel(row.transform, "Name", item.itemName, 17, rarity);
            label.fontStyle = FontStyle.Bold;
            LayoutRowLabel(label, 0f, 0.56f, true, 56f, 0.5f, 1f);

            var desc = CreateLabel(row.transform, "Desc", DescribeItem(item), 13, XiuXian.Core.UITheme.C("ui.c032"));
            LayoutRowLabel(desc, 0f, 0.56f, true, 56f, 0f, 0.5f);

            var price = CreateLabel(row.transform, "Price", $"{item.buyPrice} {entry.currency.GetName()}", 16,
                affordable ? (spirit ? XiuXian.Core.UITheme.C("ui.c117") : XiuXian.Core.UITheme.C("ui.c118"))
                           : XiuXian.Core.UITheme.C("ui.c119"));
            price.fontStyle = FontStyle.Bold;
            LayoutRowLabel(price, 0.56f, 1f, false, 0f, 0.5f, 1f);
            price.alignment = TextAnchor.MiddleRight;

            var action = CreateLabel(row.transform, "Action", affordable ? "点击购买" : "钱不够", 12,
                affordable ? XiuXian.Core.UITheme.C("ui.c028") : XiuXian.Core.UITheme.C("ui.c120"));
            LayoutRowLabel(action, 0.56f, 1f, false, 0f, 0f, 0.5f);
            action.alignment = TextAnchor.MiddleRight;

            var btn = row.AddComponent<Button>();
            btn.targetGraphic = row.GetComponent<Image>();
            var colors = btn.colors;
            colors.highlightedColor = XiuXian.Core.UITheme.C("ui.c027");
            colors.pressedColor = XiuXian.Core.UITheme.C("pal.btn_highlight");
            btn.colors = colors;
            Shop.ShopEntry captured = entry;
            btn.onClick.AddListener(() =>
            {
                string msg;
                currentShop.Buy(captured, inventory, playerStats, out msg);
                if (!string.IsNullOrEmpty(msg)) ShowNotification(msg);
            });
            return row;
        }

        private GameObject CreateShopSellRow(int invIndex, ItemData item, int count)
        {
            Color rarity = GetItemRarityColor(item);

            var row = NewShopRow(shopSellContent, "Sell_" + invIndex + "_" + item.itemName,
                XiuXian.Core.UITheme.C("ui.c122"), rarity);

            CreateRowIcon(row.transform, rarity, GetItemGlyph(item));

            var label = CreateLabel(row.transform, "Name", $"{item.itemName}", 17, rarity);
            label.fontStyle = FontStyle.Bold;
            LayoutRowLabel(label, 0f, 0.56f, true, 56f, 0.5f, 1f);

            var countLabel = CreateLabel(row.transform, "Count", $"持有 x{count}", 13, XiuXian.Core.UITheme.C("ui.c032"));
            LayoutRowLabel(countLabel, 0f, 0.56f, true, 56f, 0f, 0.5f);

            var price = CreateLabel(row.transform, "Price", $"{item.sellPrice} 金币", 16, XiuXian.Core.UITheme.C("ui.c026"));
            price.fontStyle = FontStyle.Bold;
            LayoutRowLabel(price, 0.56f, 1f, false, 0f, 0.5f, 1f);
            price.alignment = TextAnchor.MiddleRight;

            var action = CreateLabel(row.transform, "Action", "点击出售", 12, XiuXian.Core.UITheme.C("ui.c028"));
            LayoutRowLabel(action, 0.56f, 1f, false, 0f, 0f, 0.5f);
            action.alignment = TextAnchor.MiddleRight;

            var btn = row.AddComponent<Button>();
            btn.targetGraphic = row.GetComponent<Image>();
            var colors = btn.colors;
            colors.highlightedColor = XiuXian.Core.UITheme.C("ui.c027");
            colors.pressedColor = XiuXian.Core.UITheme.C("pal.btn_highlight");
            btn.colors = colors;
            int captured = invIndex;
            btn.onClick.AddListener(() =>
            {
                string msg;
                currentShop.SellFromInventory(captured, inventory, playerStats, out msg);
                if (!string.IsNullOrEmpty(msg)) ShowNotification(msg);
            });
            return row;
        }

        private GameObject NewShopRow(Transform parent, string name, Color bgc, Color accent)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 56f);
            var img = row.AddComponent<Image>();
            img.color = bgc;

            // 左侧品质色条
            var stripeGO = new GameObject("Accent", typeof(RectTransform));
            stripeGO.transform.SetParent(row.transform, false);
            var srt = stripeGO.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.offsetMin = new Vector2(0f, 3f);
            srt.offsetMax = new Vector2(4f, -3f);
            var stripe = stripeGO.AddComponent<Image>();
            stripe.color = accent;
            stripe.raycastTarget = false;

            var layout = row.AddComponent<LayoutElement>();
            layout.minHeight = 56f;
            layout.preferredHeight = 56f;
            layout.flexibleWidth = 1f;
            return row;
        }

        private void CreateRowIcon(Transform row, Color rarity, string glyph)
        {
            var iconGO = new GameObject("Icon", typeof(RectTransform));
            iconGO.transform.SetParent(row, false);
            var irt = iconGO.GetComponent<RectTransform>();
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(12f, 0f);
            irt.sizeDelta = new Vector2(36f, 36f);
            var iconImg = iconGO.AddComponent<Image>();
            iconImg.color = new Color(rarity.r * 0.35f, rarity.g * 0.35f, rarity.b * 0.35f, 1f);
            iconImg.raycastTarget = false;

            var glyphText = CreateLabel(iconGO.transform, "Glyph", glyph, 22, rarity);
            var grt = glyphText.GetComponent<RectTransform>();
            grt.anchorMin = Vector2.zero;
            grt.anchorMax = Vector2.one;
            grt.offsetMin = grt.offsetMax = Vector2.zero;
            glyphText.alignment = TextAnchor.MiddleCenter;
            glyphText.fontStyle = FontStyle.Bold;
        }

        private static Color GetItemRarityColor(ItemData item)
        {
            if (item.itemType == ItemType.Equipment && item.linkedEquipment != null)
                return item.linkedEquipment.GetRarityColor();
            if (item.buyPrice >= 3000) return XiuXian.Core.UITheme.C("ui.c025");   // 橙：仙品丹药
            if (item.buyPrice >= 800) return XiuXian.Core.UITheme.C("ui.c023");    // 紫：贵重
            if (item.buyPrice >= 250) return XiuXian.Core.UITheme.C("ui.c133");    // 蓝：良品
            return XiuXian.Core.UITheme.C("pal.text_bright");                          // 白：普通
        }

        private static string GetItemGlyph(ItemData item)
        {
            switch (item.itemType)
            {
                case ItemType.Consumable:
                    switch (item.consumableType)
                    {
                        case ConsumableType.HealthPotion: return "♥";
                        case ConsumableType.ManaPotion: return "✦";
                        case ConsumableType.CultivationPill: return "气";
                        case ConsumableType.BreakthroughPill: return "破";
                        case ConsumableType.ExperiencePill: return "经";
                    }
                    return "丹";
                case ItemType.Equipment:
                    if (item.linkedEquipment != null)
                    {
                        switch (item.linkedEquipment.slot)
                        {
                            case EquipmentSlot.Weapon: return "剑";
                            case EquipmentSlot.Armor: return "甲";
                            case EquipmentSlot.Helmet: return "盔";
                            case EquipmentSlot.Boots: return "靴";
                            case EquipmentSlot.Necklace: return "坠";
                            case EquipmentSlot.Ring: return "戒";
                            default: return "宝";
                        }
                    }
                    return "装";
                case ItemType.Material: return "材";
                default: return "物";
            }
        }

        /// <summary>
        /// 行内标签定位：x 方向按锚点比例 + 内边距，y 方向按 yMin/yMax 比例分区（0=行底 1=行顶）
        /// </summary>
        private static void LayoutRowLabel(Text label, float xmin, float xmax, bool leftAlign,
            float xPad, float yMin, float yMax)
        {
            var rt = label.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(xmin, yMin);
            rt.anchorMax = new Vector2(xmax, yMax);
            rt.pivot = new Vector2(leftAlign ? 0f : 1f, 0.5f);
            rt.offsetMin = new Vector2(leftAlign ? xPad : 0f, 0f);
            rt.offsetMax = new Vector2(leftAlign ? 0f : -12f, 0f);
            rt.sizeDelta = Vector2.zero;
        }

        // ================== HUD 更新 ==================

        public void UpdateHealthBar()
        {
            if (playerStats == null || healthBar == null) return;
            healthBar.maxValue = Mathf.FloorToInt(playerStats.FinalMaxHealth);
            healthBar.value = Mathf.Floor(playerStats.profile.currentHealth);
            SetBarText(ref healthBarText, healthBar, XiuXian.Core.TextTable.Get("ui.hp", "血量") + " " + FmtPair(
                Mathf.FloorToInt(healthBar.value), Mathf.FloorToInt(healthBar.maxValue)));
        }

        public void UpdateManaBar()
        {
            if (playerStats == null || manaBar == null) return;
            manaBar.maxValue = playerStats.FinalMaxMana;
            manaBar.value = playerStats.profile.currentMana;
            SetBarText(ref manaBarText, manaBar, XiuXian.Core.TextTable.Get("ui.mp", "法力") + " " + FmtPair(
                (long)Mathf.Round(manaBar.value), (long)Mathf.Round(manaBar.maxValue)));
        }

        public void UpdateCultivationBar()
        {
            if (cultivation == null || cultivationBar == null) return;
            long cur, need;
            cultivation.GetCultivationDisplay(out cur, out need);
            cultivationBar.maxValue = need;
            cultivationBar.value = cur > need ? need : cur;
            SetBarText(ref cultivationBarText, cultivationBar, XiuXian.Core.TextTable.Get("ui.culti", "修为") + " " + FmtPair(cur, need));
        }

        /// <summary>
        /// 进度数字格式化：超过 1 万写作 1.3万；万以下按原值显示（不补零）。
        /// 分子位数不足时以「透明 0」占位：宽度与真实数字完全一致但肉眼不可见，
        /// 因此条内文字总长度固定，数值增减不会让文字变长变短、左右抖动。
        /// </summary>
        internal static string FmtPair(long current, long max)
        {
            string m = FmtNum(max);
            string c = FmtNum(current);
            if (c.Length < m.Length)
                c = "<color=#00000000>" + new string('0', m.Length - c.Length) + "</color>" + c;
            return c + "/" + m;
        }

        static string FmtNum(long v)
        {
            if (v >= 100000000)
                return (v / 100000000f).ToString("F1", CultureInfo.InvariantCulture) + "亿";
            if (v >= 10000)
                return (v / 10000f).ToString("F1", CultureInfo.InvariantCulture) + "万";
            return v.ToString();
        }

        /// <summary>
        /// 在条内居中显示进度数字；首次调用时自动在该 Slider 下创建文本。
        /// </summary>
        private static void SetBarText(ref Text label, Slider bar, string content)
        {
            if (label == null)
            {
                var go = new GameObject("BarValueText", typeof(RectTransform));
                go.transform.SetParent(bar.transform, false);
                label = go.AddComponent<Text>();
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.fontSize = 13;
                label.fontStyle = FontStyle.Bold;
                label.color = Color.white;
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
                var shadow = go.AddComponent<Shadow>();
                shadow.effectColor = XiuXian.Core.UITheme.C("ui.c123");
                shadow.effectDistance = new Vector2(1f, -1f);
            }
            var rt = label.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            label.text = content;
        }

        public void UpdateHUD()
        {
            if (playerStats == null) return;
            var p = playerStats.profile;

            // 等级信息：凡人期不显示等级；炼气期起显示 境界名 X/9 总等级N
            if (levelText) levelText.text = "";
            if (realmText)
            {
                if (p.realm == CultivationRealm.Mortal)
                    realmText.text = XiuXian.Core.TextTable.Format("ui.realm_name", "境界 {0}", p.realm.GetName());
                else
                {
                    int totalLv = (int)p.realm * 9 + p.GetRealmLevel();
                    realmText.text = XiuXian.Core.TextTable.Format("ui.realm_lv", "境界 {0} {1}/9  等级{2}", p.realm.GetName(), p.GetRealmLevel(), totalLv);
                }
            }
            if (classNameText) classNameText.text = p.GetClassName();
            if (spiritStoneText) spiritStoneText.text = $"{p.spiritStones}";
            if (goldText) goldText.text = $"{p.gold}";
            if (shopPanel != null && shopPanel.activeSelf && currentShop != null && shopTitleText != null)
                shopTitleText.text = XiuXian.Core.TextTable.Format("ui.shop_title", "{0}  金币:{1}  灵石:{2}", currentShop.shopName, p.gold, p.spiritStones);

            // 黄条 = 当前境界内经验进度（满 9 级即可按 Tab 突破），条内显示数字
            if (expBar != null)
            {
                long needExp = p.GetRealmExpForBreakthrough();
                long shownExp = p.realmExp > needExp ? needExp : p.realmExp;
                expBar.maxValue = needExp;
                expBar.value = shownExp;
                SetBarText(ref expBarText, expBar, XiuXian.Core.TextTable.Get("ui.exp", "经验") + " " + FmtPair(shownExp, needExp));
            }

            UpdateHealthBar();
            UpdateManaBar();
            UpdateCultivationBar();
        }

        // ================== 技能栏冷却 ==================

        private void UpdateSkillCooldowns()
        {
            if (skillManager == null) return;
            for (int i = 0; i < skillCooldownOverlays.Length; i++)
            {
                float progress = skillManager.GetCooldownProgress(i);
                if (skillCooldownOverlays[i] != null)
                {
                    skillCooldownOverlays[i].fillAmount = progress;
                    skillCooldownOverlays[i].gameObject.SetActive(progress > 0);
                }

                var skill = (i < skillManager.equippedSkills.Length) ? skillManager.equippedSkills[i] : null;

                // 技能图标
                if (skillIcons != null && i < skillIcons.Length && skillIcons[i] != null)
                {
                    if (skill != null && skill.icon != null)
                    {
                        skillIcons[i].sprite = skill.icon;
                        skillIcons[i].enabled = true;
                        skillIcons[i].color = Color.white;
                    }
                    else if (skill != null && skill.icon == null)
                    {
                        // 有技能但没图标，显示默认灰色
                        skillIcons[i].enabled = false;
                    }
                    else
                    {
                        skillIcons[i].enabled = false;
                    }
                }

                // 技能名（槽位中央）：未装备显示空槽提示
                if (skillNameTexts != null && i < skillNameTexts.Length && skillNameTexts[i] != null)
                {
                    skillNameTexts[i].text = skill != null ? skill.skillName : "—";
                    skillNameTexts[i].color = skill != null ? Color.white : XiuXian.Core.UITheme.C("ui.c124");
                    skillNameTexts[i].fontSize = 10; // 强制小号，避免竖排
                    skillNameTexts[i].alignment = TextAnchor.LowerCenter;
                }

                // 耗蓝 / 冷却剩余（槽位下方小字）
                if (skillCostTexts != null && i < skillCostTexts.Length && skillCostTexts[i] != null)
                {
                    if (skill == null) skillCostTexts[i].text = "";
                    else if (progress > 0f)
                        skillCostTexts[i].text = Mathf.Ceil(skill.cooldown * progress).ToString("F0") + "s";
                    else
                        skillCostTexts[i].text = skill.manaCost.ToString("F0") + "蓝";
                }
            }
        }

        // ================== 修炼状态 ==================

        private void OnMeditationToggled(bool isMeditating)
        {
            if (meditationIndicator != null)
                meditationIndicator.SetActive(isMeditating);
        }

        // ================== 背包列表 ==================

        /// <summary>
        /// 给列表容器运行时补一套 ScrollRect + RectMask2D + 内层 Content。
        /// 搭建脚本生成的 InventoryContent/EquipmentContent 只有 VerticalLayoutGroup，
        /// 没有滚动与裁切，条目一多就直接画出面板外。这里包裹一次即可，无需重跑搭建。
        /// 返回真正承载条目的 Transform。
        /// </summary>
        private Transform EnsureScrollable(Transform host, string tag)
        {
            if (host == null) return null;

            var inner = host.Find(tag + "_ScrollContent");
            if (inner != null) return inner;

            // 布局组移到内层 Content，否则外层会把 Content 本身也参与排布
            var oldLayout = host.GetComponent<VerticalLayoutGroup>();
            if (oldLayout != null) Destroy(oldLayout);

            // 透明可点击图：让 ScrollRect 能收到滚轮与拖拽事件
            var img = host.GetComponent<Image>();
            if (img == null) img = host.gameObject.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("ui.c125");
            img.raycastTarget = true;

            if (host.GetComponent<RectMask2D>() == null) host.gameObject.AddComponent<RectMask2D>();

            var contentGO = new GameObject(tag + "_ScrollContent", typeof(RectTransform));
            contentGO.transform.SetParent(host, false);
            var crt = contentGO.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 0f);

            var vg = contentGO.AddComponent<VerticalLayoutGroup>();
            vg.spacing = 4f;
            vg.padding = new RectOffset(0, 0, 0, 0);
            vg.childAlignment = TextAnchor.UpperCenter;
            vg.childControlWidth = true;
            vg.childControlHeight = false;
            vg.childForceExpandWidth = true;
            vg.childForceExpandHeight = false;
            var fitter = contentGO.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = host.GetComponent<ScrollRect>();
            if (scroll == null) scroll = host.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            scroll.viewport = (RectTransform)host;
            scroll.content = crt;

            return contentGO.transform;
        }

        private Transform inventoryList;   // 实际承载背包条目的容器
        private Transform equipmentList;   // 实际承载装备条目的容器

        /// <summary>
        /// 重建背包条目：同名物品合并成行，每行最多显示 999，超出拆分为多行；
        /// 列表容器带滚动+裁切，条目不会画出面板外。
        /// </summary>
        public void RefreshInventoryUI()
        {
            if (inventory == null || inventoryContent == null) return;
            if (inventoryList == null) inventoryList = EnsureScrollable(inventoryContent, "Inventory");

            // 左下角固定货币栏，随时能看，缓存引用
            var canvas = GetComponentInParent<Canvas>() ?? FindObjectOfType<Canvas>();
            if (canvas != null)
            {
                if (_cachedGoldTxt == null)
                {
                    var currencyGo = new GameObject("AlwaysShowCurrency", typeof(RectTransform));
                    currencyGo.transform.SetParent(canvas.transform, false);
                    var currencyRt = (RectTransform)currencyGo.transform;
                    currencyRt.anchorMin = new Vector2(0, 0);
                    currencyRt.anchorMax = new Vector2(0, 0);
                    currencyRt.pivot = new Vector2(0, 0);
                    currencyRt.anchoredPosition = new Vector2(10f, 10f);
                    currencyRt.sizeDelta = new Vector2(220f, 55f);
                    var currencyBg = currencyGo.AddComponent<Image>();
                    currencyBg.color = XiuXian.Core.UITheme.C("ui.c126");
                    currencyGo.transform.SetAsLastSibling();
                    string[] names = { "金币", "灵石", "灵玉" };
                    for (int i = 0; i < 3; i++)
                    {
                        var rowGo = new GameObject($"{names[i]}Row", typeof(RectTransform));
                        rowGo.transform.SetParent(currencyGo.transform, false);
                        var rowRt = (RectTransform)rowGo.transform;
                        rowRt.anchorMin = new Vector2(0, 1);
                        rowRt.anchorMax = new Vector2(1, 1);
                        rowRt.pivot = new Vector2(0, 1);
                        rowRt.anchoredPosition = new Vector2(10f, -3f - i * 17f);
                        rowRt.sizeDelta = new Vector2(-20f, 17f);
                        var rowTxt = rowGo.AddComponent<Text>();
                        rowTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                        rowTxt.fontSize = 14;
                        rowTxt.alignment = TextAnchor.MiddleLeft;
                        rowTxt.color = Color.white;
                        rowTxt.text = $"{names[i]}：0";
                        if (i == 0) _cachedGoldTxt = rowTxt;
                        else if (i == 1) _cachedStoneTxt = rowTxt;
                        else _cachedJadeTxt = rowTxt;
                    }
                }
                // 用缓存引用更新
                if (playerStats != null && playerStats.profile != null)
                {
                    if (_cachedGoldTxt != null) _cachedGoldTxt.text = XiuXian.Core.TextTable.Format("ui.gold_label", "金币：{0}", playerStats.profile.gold);
                    if (_cachedStoneTxt != null) _cachedStoneTxt.text = XiuXian.Core.TextTable.Format("ui.stone_label", "灵石：{0}", playerStats.profile.spiritStones);
                    if (_cachedJadeTxt != null) _cachedJadeTxt.text = XiuXian.Core.TextTable.Format("ui.jade_label", "灵玉：{0}", playerStats.profile.jade);
                }
            }

            // 只在第一次打开的时候创建物品行，后面只更新数值，不销毁重建，解决卡顿
            bool needRebuild = (inventoryRows.Count == 0);

            // 按物品分组（保持首次出现顺序），再把每组的槽位数量打包成 ≤999 的行
            var order = new List<ItemData>();
            var byItem = new Dictionary<ItemData, List<int>>();
            var slots = inventory.inventory;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == null || slots[i].IsEmpty) continue;
                var it = slots[i].itemData;
                if (!byItem.TryGetValue(it, out var list)) { list = new List<int>(); byItem[it] = list; order.Add(it); }
                list.Add(i);
            }

            // 如果物品数量变了才重建，否则只更新
            int totalRows = 0;
            foreach (var it in order)
            {
                var idxs = byItem[it];
                int rowSum = 0;
                foreach (int idx in idxs)
                {
                    int rem = slots[idx].count;
                    while (rem > 0)
                    {
                        int take = Mathf.Min(rem, MaxRowStack - rowSum);
                        rowSum += take; rem -= take;
                        if (rowSum >= MaxRowStack)
                        {
                            totalRows++;
                            rowSum = 0;
                        }
                    }
                }
                if (rowSum > 0) totalRows++;
            }
            if (totalRows != inventoryRows.Count) needRebuild = true;

            if (needRebuild)
            {
                // 物品数量变了才全量重建
                for (int i = inventoryRows.Count - 1; i >= 0; i--)
                {
                    if (inventoryRows[i] != null) Destroy(inventoryRows[i]);
                }
                inventoryRows.Clear();

                foreach (var it in order)
                {
                    var idxs = byItem[it];
                    int rowSum = 0;
                    var rowSlots = new List<int>();
                    foreach (int idx in idxs)
                    {
                        int rem = slots[idx].count;
                        while (rem > 0)
                        {
                            int take = Mathf.Min(rem, MaxRowStack - rowSum);
                            rowSum += take; rem -= take;
                            if (!rowSlots.Contains(idx)) rowSlots.Add(idx);
                            if (rowSum >= MaxRowStack)
                            {
                                inventoryRows.Add(CreateInventoryRow(it, rowSum, new List<int>(rowSlots)));
                                rowSum = 0; rowSlots.Clear();
                            }
                        }
                    }
                    if (rowSum > 0) inventoryRows.Add(CreateInventoryRow(it, rowSum, new List<int>(rowSlots)));
                }

                if (inventoryRows.Count == 0)
                {
                    var empty = CreateLabel(inventoryList, "EmptyTip", "背包是空的", 20, Color.gray);
                    inventoryRows.Add(empty.gameObject);
                }
            }
        }

        const int MaxRowStack = 999; // 单行合并上限，超出自动另起一行

        private GameObject CreateInventoryRow(ItemData item, int shownCount, List<int> rowSlots)
        {
            var row = new GameObject("Item_" + item.itemName + "_" + shownCount, typeof(RectTransform));
            row.transform.SetParent(inventoryList, false);
            var rt = row.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, 42f);

            var bg = row.AddComponent<Image>();
            bool clickable = item.itemType == ItemType.Consumable || item.itemType == ItemType.Equipment
                || item.itemName == "灵石";   // 灵石物品可点击兑换成灵石货币
            bg.color = item.itemType == ItemType.Consumable
                ? XiuXian.Core.UITheme.C("ui.c127")
                : item.itemType == ItemType.Equipment
                    ? XiuXian.Core.UITheme.C("ui.c128")
                    : XiuXian.Core.UITheme.C("ui.c129");

            var label = CreateLabel(row.transform, "Name", $"{item.itemName}  x{shownCount}", 20, Color.white);
            var lrt = label.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(0.42f, 1f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.offsetMin = new Vector2(12f, 0f);
            lrt.offsetMax = new Vector2(0f, 0f);
            lrt.sizeDelta = Vector2.zero;

            var effect = CreateLabel(row.transform, "Effect", DescribeItem(item), 16, XiuXian.Core.UITheme.C("pal.text_sub"));
            var ert = effect.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(0.42f, 0f);
            ert.anchorMax = new Vector2(0.78f, 1f);
            ert.pivot = new Vector2(0.5f, 0.5f);
            ert.offsetMin = Vector2.zero;
            ert.offsetMax = Vector2.zero;
            ert.sizeDelta = Vector2.zero;
            effect.alignment = TextAnchor.MiddleCenter;

            // 使用/穿戴：整行主体区域点击触发（消耗该行的一个槽位）
            var mainGO = new GameObject("UseHit", typeof(RectTransform));
            mainGO.transform.SetParent(row.transform, false);
            var mrt = mainGO.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0f, 0f); mrt.anchorMax = new Vector2(0.78f, 1f);
            mrt.offsetMin = mrt.offsetMax = Vector2.zero;
            var mainImg = mainGO.AddComponent<Image>();
            mainImg.color = XiuXian.Core.UITheme.C("ui.c130"); // 透明但可接收点击
            var btn = mainGO.AddComponent<Button>();
            btn.targetGraphic = mainImg;
            btn.interactable = clickable;
            int captured = rowSlots.Count > 0 ? rowSlots[0] : -1;
            btn.onClick.AddListener(() =>
            {
                if (captured < 0) return;
                string msg;
                bool ok = inventory.UseItemAt(captured, out msg);
                if (!string.IsNullOrEmpty(msg)) ShowNotification(msg);
                if (ok) RefreshInventoryUI();
            });

            // 丢弃按钮：丢弃本行显示的数量（同名物品按件扣除）
            var dropGO = new GameObject("DropBtn", typeof(RectTransform));
            dropGO.transform.SetParent(row.transform, false);
            var drt = dropGO.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.78f, 0.15f);
            drt.anchorMax = new Vector2(0.98f, 0.85f);
            drt.offsetMin = drt.offsetMax = Vector2.zero;
            var dropImg = dropGO.AddComponent<Image>();
            dropImg.color = XiuXian.Core.UITheme.C("ui.c131");
            var dropBtn = dropGO.AddComponent<Button>();
            dropBtn.targetGraphic = dropImg;
            var dropLabel = CreateLabel(dropGO.transform, "DropText", "丢弃", 16, Color.white);
            var dlrt = dropLabel.GetComponent<RectTransform>();
            dlrt.anchorMin = Vector2.zero; dlrt.anchorMax = Vector2.one;
            dlrt.offsetMin = dlrt.offsetMax = Vector2.zero;
            dropLabel.alignment = TextAnchor.MiddleCenter;
            dropLabel.raycastTarget = false;
            var slotsCaptured = new List<int>(rowSlots);
            int countCaptured = shownCount;
            dropBtn.onClick.AddListener(() =>
            {
                // 逐槽位扣减，只丢本行显示的数量，不影响同名物品的其他行
                int remaining = countCaptured;
                for (int i = 0; i < slotsCaptured.Count && remaining > 0; i++)
                {
                    int idx = slotsCaptured[i];
                    if (idx < 0 || idx >= inventory.inventory.Count) continue;
                    var s = inventory.inventory[idx];
                    if (s == null || s.IsEmpty) continue;
                    int take = Mathf.Min(remaining, s.count);
                    if (inventory.RemoveItemAt(idx, take)) remaining -= take;
                }
                ShowNotification(XiuXian.Core.TextTable.Format("INV_DiscardCount", "丢弃了 {0} x{1}{2}", item.itemName, countCaptured - remaining, remaining > 0 ? "（部分背包变动）" : ""));
                RefreshInventoryUI();
            });

            return row;
        }

        private static string DescribeItem(ItemData item)
        {
            switch (item.itemType)
            {
                case ItemType.Consumable:
                    switch (item.consumableType)
                    {
                        case ConsumableType.HealthPotion: return "使用：回复 " + item.restoreAmount.ToString("F0");
                        case ConsumableType.ManaPotion: return "使用：回复法力 " + item.restoreAmount.ToString("F0");
                        case ConsumableType.CultivationPill: return "使用：修为 +" + item.cultivationExpGain;
                        case ConsumableType.BreakthroughPill: return "使用：突破率 +" + (item.breakthroughBonus * 100f).ToString("F0") + "%";
                        case ConsumableType.ExperiencePill: return "使用：经验 +" + item.cultivationExpGain;
                    }
                    return "点击使用";
                case ItemType.Equipment: return "点击穿戴";
                default: return item.itemName == "灵石" ? "点击兑换" : "暂不可用";
            }
        }

        private Text CreateLabel(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        // ================== 装备列表 ==================

        /// <summary>
        /// 重建装备条目：每个槽位一行，已穿戴的可点击卸下
        /// </summary>
        public void RefreshEquipmentUI()
        {
            if (inventory == null || equipmentContent == null) return;
            if (equipmentList == null) equipmentList = EnsureScrollable(equipmentContent, "Equipment");

            for (int i = equipmentRows.Count - 1; i >= 0; i--)
            {
                if (equipmentRows[i] != null) Destroy(equipmentRows[i]);
            }
            equipmentRows.Clear();

            foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
            {
                equipmentRows.Add(CreateEquipmentRow(slot));
            }
        }

        private GameObject CreateEquipmentRow(EquipmentSlot slot)
        {
            var row = new GameObject("Equip_" + slot, typeof(RectTransform));
            row.transform.SetParent(equipmentList != null ? equipmentList : equipmentContent, false);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 42f);

            var bg = row.AddComponent<Image>();
            EquipmentData equip = inventory.GetEquipped(slot);
            bg.color = equip != null ? XiuXian.Core.UITheme.C("ui.c132") : XiuXian.Core.UITheme.C("ui.c110");

            string left = equip != null ? $"{slot.GetName()}：{equip.equipmentName}" : $"{slot.GetName()}：（空）";
            var label = CreateLabel(row.transform, "Name", left, 20, equip != null ? Color.white : Color.gray);
            var lrt = label.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(0.55f, 1f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.offsetMin = new Vector2(12f, 0f);
            lrt.offsetMax = Vector2.zero;
            lrt.sizeDelta = Vector2.zero;

            string right = equip != null ? $"攻{equip.baseBonus.attack:F0} 防{equip.baseBonus.defense:F0} ｜点击卸下" : "在背包中点击装备穿戴";
            var info = CreateLabel(row.transform, "Info", right, 16, XiuXian.Core.UITheme.C("pal.text_sub"));
            var irt = info.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.55f, 0f);
            irt.anchorMax = new Vector2(1f, 1f);
            irt.pivot = new Vector2(1f, 0.5f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = new Vector2(-12f, 0f);
            irt.sizeDelta = Vector2.zero;
            info.alignment = TextAnchor.MiddleRight;

            if (equip != null)
            {
                var btn = row.AddComponent<Button>();
                btn.targetGraphic = bg;
                EquipmentSlot captured = slot;
                btn.onClick.AddListener(() =>
                {
                    var old = inventory.Unequip(captured);
                    if (old != null) ShowNotification(XiuXian.Core.TextTable.Format("INV_Unequip", "卸下了 {0}", old.equipmentName));
                    RefreshEquipmentUI();
                    RefreshInventoryUI();
                });
            }

            return row;
        }

        /// <summary>
        /// 是否有任一 UI 面板处于打开状态。
        /// 相机据此决定滚轮是缩放视角，还是交给面板 ScrollRect 上下滚动。
        /// </summary>
        public bool IsAnyPanelOpen()
        {
            return (inventoryPanel != null && inventoryPanel.activeSelf)
                || (InventoryPanel.Instance != null && InventoryPanel.Instance.IsOpen)
                || (cultivationPanel != null && cultivationPanel.activeSelf)
                || (equipmentPanel != null && equipmentPanel.activeSelf)
                || (skillPanel != null && skillPanel.activeSelf)
                || (shopPanel != null && shopPanel.activeSelf)
                || (Quest.QuestSystem.Instance != null && Quest.QuestSystem.Instance.IsPanelOpen)
                || (pausePanel != null && pausePanel.activeSelf)
                || (XiuXian.Pet.PetPanel.Instance != null && XiuXian.Pet.PetPanel.Instance.IsOpen)
                || (charPanel != null && charPanel.activeSelf);
        }

        // ================== 暂停菜单 / 角色属性面板（运行时生成） ==================

        private GameObject pausePanel;
        private GameObject charPanel;
        // 属性面板中需要每帧刷新的动态文本，按 key 索引
        private readonly Dictionary<string, Text> charFields = new Dictionary<string, Text>();

        /// <summary>游戏是否处于暂停（ESC 菜单打开）状态，玩家/怪物移动据此冻结。</summary>
        public bool IsPaused => pausePanel != null && pausePanel.activeSelf;

        private void HandleSystemPanels()
        {
            if (XiuXian.Core.KeyBindings.Down("LangToggle"))
            {
                XiuXian.Core.TextTable.SetLanguage(!XiuXian.Core.TextTable.IsEnglish);
                UpdateHUD();
                var meridian = FindObjectOfType<XiuXian.Cultivation.MeridianSystem>();
                if (meridian != null) meridian.RefreshLabels();
                if (InventoryPanel.Instance != null) InventoryPanel.Instance.RefreshLabels();
                if (XiuXian.Dungeon.DungeonSystem.Instance != null) XiuXian.Dungeon.DungeonSystem.Instance.RefreshLabels();
                // 左下角货币栏是缓存引用，这里直接补一次，避免切语言后还是中文
                if (_cachedGoldTxt != null && playerStats != null && playerStats.profile != null)
                    _cachedGoldTxt.text = XiuXian.Core.TextTable.Format("ui.gold_label", "金币：{0}", playerStats.profile.gold);
                if (_cachedStoneTxt != null && playerStats != null && playerStats.profile != null)
                    _cachedStoneTxt.text = XiuXian.Core.TextTable.Format("ui.stone_label", "灵石：{0}", playerStats.profile.spiritStones);
                if (_cachedJadeTxt != null && playerStats != null && playerStats.profile != null)
                    _cachedJadeTxt.text = XiuXian.Core.TextTable.Format("ui.jade_label", "灵玉：{0}", playerStats.profile.jade);
                ShowNotification(XiuXian.Core.TextTable.Get("ui.lang", "语言已切换"));
            }
            if (XiuXian.Core.KeyBindings.Down("Close"))
            {
                // 灵兽袋开着时，Esc 优先关灵兽袋，不弹暂停菜单
                if (XiuXian.Pet.PetPanel.Instance != null && XiuXian.Pet.PetPanel.Instance.IsOpen)
                    XiuXian.Pet.PetPanel.Instance.Close();
                else if (pausePanel != null && pausePanel.activeSelf) ClosePause();
                else OpenPause();
            }
            if (XiuXian.Core.KeyBindings.Down("PanelPause"))
            {
                bool willOpen = charPanel == null || !charPanel.activeSelf;
                if (charPanel == null) BuildCharPanel();
                charPanel.SetActive(willOpen);
                if (willOpen) RefreshCharPanel();
            }
            // 属性面板开着时实时刷新
            if (charPanel != null && charPanel.activeSelf) RefreshCharPanel();
        }

        private void OpenPause()
        {
            if (pausePanel == null) BuildPausePanel();
            pausePanel.SetActive(true);
            Time.timeScale = 0f;   // 全局冻结：移动、冷却、打坐、怪物全部暂停
        }

        private void ClosePause()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            Time.timeScale = 1f;
        }

        // 屏幕画布兜底：优先 ScreenSpaceOverlay，避免抓到血条/飘字的世界画布
        private Canvas FindScreenCanvas()
        {
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            return FindObjectOfType<Canvas>();
        }

        private Text SysText(Transform parent, string name, string content, int size, Color color, TextAnchor align)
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

        private Button SysButton(Transform parent, string name, string label, Vector2 anchor, Vector2 size, Vector2 pos, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("pal.btn_bg");
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            c.highlightedColor = XiuXian.Core.UITheme.C("ui.c121");
            c.pressedColor = XiuXian.Core.UITheme.C("pal.text_soft");
            b.colors = c;
            var t = SysText(go.transform, "Label", label, 18, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        private void BuildPausePanel()
        {
            var canvas = FindScreenCanvas();
            if (canvas == null) return;

            pausePanel = new GameObject("PausePanel", typeof(RectTransform));
            pausePanel.transform.SetParent(canvas.transform, false);
            var prt = pausePanel.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = prt.offsetMax = Vector2.zero;
            var dim = pausePanel.AddComponent<Image>();
            dim.color = XiuXian.Core.UITheme.C("ui.c024");   // 全屏压暗

            var box = new GameObject("Box", typeof(RectTransform));
            box.transform.SetParent(pausePanel.transform, false);
            var brt = box.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(420f, 450f);
            box.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c109");

            var title = SysText(box.transform, "Title", "修行暂歇", 28, XiuXian.Core.UITheme.C("pal.gold"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -62f); trt.offsetMax = Vector2.zero;

            SysButton(box.transform, "Resume", "继续游戏（ESC）",
                new Vector2(0.5f, 1f), new Vector2(300f, 46f), new Vector2(0f, -90f), () => ClosePause());
            SysButton(box.transform, "Save", "保存进度",
                new Vector2(0.5f, 1f), new Vector2(300f, 46f), new Vector2(0f, -146f), () =>
                {
                    Core.GameManager.Instance?.SaveGame();
                    ShowNotification(Core.GameManager.Instance != null
                ? XiuXian.Core.TextTable.Get("SAVE_Ok", "游戏已保存")
                : XiuXian.Core.TextTable.Get("SAVE_NotReady", "存档系统未就绪"));
                });
            SysButton(box.transform, "Load", "读取进度",
                new Vector2(0.5f, 1f), new Vector2(300f, 46f), new Vector2(0f, -202f), () =>
                {
                    if (Core.GameManager.Instance != null && Core.GameManager.Instance.LoadGame())
                    {
                        ShowNotification(XiuXian.Core.TextTable.Get("LOAD_Ok", "已读取存档"));
                        if (playerStats != null) BindPlayer(UnityEngine.GameObject.FindGameObjectWithTag("Player"));
                    }
                    else ShowNotification(XiuXian.Core.TextTable.Get("LOAD_None", "没有找到存档"));
                });
            SysButton(box.transform, "Settings", "设置（分辨率/音量）",
                new Vector2(0.5f, 1f), new Vector2(300f, 46f), new Vector2(0f, -258f), () => SettingsPanel.Show());
            SysButton(box.transform, "Quit", "退出游戏",
                new Vector2(0.5f, 1f), new Vector2(300f, 46f), new Vector2(0f, -314f), () =>
                {
                    Time.timeScale = 1f;   // 防止带 0 倍速退出
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });

            var tip = SysText(box.transform, "Tip", "按 P 查看角色详细属性", 14,
                XiuXian.Core.UITheme.C("ui.c039"), TextAnchor.MiddleCenter);
            var tiprt = tip.rectTransform;
            tiprt.anchorMin = new Vector2(0f, 0f); tiprt.anchorMax = new Vector2(1f, 0f);
            tiprt.pivot = new Vector2(0.5f, 0f);
            tiprt.offsetMin = new Vector2(0f, 12f); tiprt.offsetMax = new Vector2(0f, 36f);
        }

        // ---- 属性面板视觉常量（与商城鎏金风格一致） ----
        private static readonly Color CpGold = XiuXian.Core.UITheme.C("pal.gold");
        private static readonly Color CpDim = XiuXian.Core.UITheme.C("ui.c095");
        private static readonly Color CpBody = XiuXian.Core.UITheme.C("pal.text_main");
        private static readonly Color CpCardBg = XiuXian.Core.UITheme.C("ui.c085");
        private static readonly Color CpPlus = XiuXian.Core.UITheme.C("ui.c086");

        // 面板内坐标约定：left/top/right/bottom 均为相对「内层容器」的偏移，
        // 横向 left 正、right 负；纵向 top/bottom 都是负数（距顶边向下）。
        private void BuildCharPanel()
        {
            var canvas = FindScreenCanvas();
            if (canvas == null) return;

            charFields.Clear();

            charPanel = new GameObject("CharPanel", typeof(RectTransform));
            charPanel.transform.SetParent(canvas.transform, false);
            var prt = charPanel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(860f, 620f);
            // 金色边框：面板底色即边框色，内层深色向内缩 3px
            charPanel.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c087");

            var inner = new GameObject("Inner", typeof(RectTransform));
            inner.transform.SetParent(charPanel.transform, false);
            var irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(3f, 3f); irt.offsetMax = new Vector2(-3f, -3f);
            var innerImg = inner.AddComponent<Image>();
            innerImg.color = XiuXian.Core.UITheme.C("ui.c088");
            innerImg.raycastTarget = false;
            Transform root = inner.transform;

            // ---- 标题栏：装饰星 ─ 标题 ─ 装饰星 ─ 关闭按钮，四者互不重叠 ----
            var headerGO = CpRect(root, "Header", 8f, -8f, 838f, 54f);
            headerGO.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c089");

            var title = CpText(headerGO.transform, "Title", "角 色 属 性", 26, CpGold,
                TextAnchor.MiddleCenter, 240f, -12f, 320f, 30f);
            title.fontStyle = FontStyle.Bold;

            CpDeco(headerGO.transform, "DecoL", TextAnchor.MiddleLeft, 120f, -16f, 110f);
            CpDeco(headerGO.transform, "DecoR", TextAnchor.MiddleRight, 600f, -16f, 110f);

            var closeBtn = SysButton(headerGO.transform, "CharCloseButton", "关闭 (P)",
                new Vector2(1f, 1f), new Vector2(92f, 34f), new Vector2(-60f, -27f),
                () => { if (charPanel != null) charPanel.SetActive(false); });
            closeBtn.GetComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c090");

            // ---- 概览条 ----
            var overview = CpCard(root, "Overview", 16f, -72f, 822f, 88f);
            charFields["Name"] = CpText(overview.transform, "Name", "", 24, CpGold, TextAnchor.MiddleLeft,
                18f, -8f, 786f, 30f);
            charFields["Realm"] = CpText(overview.transform, "Realm", "", 16, CpBody, TextAnchor.MiddleLeft,
                18f, -40f, 500f, 22f);
            charFields["Power"] = CpText(overview.transform, "Power", "", 18, XiuXian.Core.UITheme.C("ui.c091"), TextAnchor.MiddleRight,
                520f, -36f, 286f, 28f);
            charFields["Currency"] = CpText(overview.transform, "Currency", "", 15, CpDim, TextAnchor.MiddleLeft,
                18f, -62f, 786f, 20f);

            // ---- 左列上：战斗属性（基础 / 加成 / 最终） ----
            var combat = CpCard(root, "Combat", 16f, -172f, 408f, 268f);
            CpSectionTitle(combat.transform, "◆ 战斗属性", XiuXian.Core.UITheme.C("pal.gold_light"));
            CpColumnHeaders(combat.transform);
            CpStatRow(combat.transform, "生命", "HP", XiuXian.Core.UITheme.C("ui.c092"), 0);
            CpStatRow(combat.transform, "法力", "MP", XiuXian.Core.UITheme.C("ui.c044"), 1);
            CpStatRow(combat.transform, "攻击", "ATK", CpBody, 2);
            CpStatRow(combat.transform, "防御", "DEF", CpBody, 3);
            CpStatRow(combat.transform, "身法", "SPD", CpBody, 4);
            CpStatRow(combat.transform, "暴击", "CRIT", CpBody, 5);
            CpStatRow(combat.transform, "暴伤", "CRITDMG", CpBody, 6);

            // ---- 左列下：临时增益 ----
            var buff = CpCard(root, "Buff", 16f, -452f, 408f, 88f);
            CpSectionTitle(buff.transform, "◆ 临时增益", XiuXian.Core.UITheme.C("ui.c093"));
            charFields["BuffLine"] = CpText(buff.transform, "BuffLine", "", 15, CpBody, TextAnchor.MiddleLeft,
                14f, -40f, 380f, 24f);
            charFields["BuffNote"] = CpText(buff.transform, "BuffNote", "", 13, CpDim, TextAnchor.MiddleLeft,
                14f, -64f, 380f, 20f);

            // ---- 右列上：修炼信息 ----
            var cult = CpCard(root, "Cultivation", 430f, -172f, 408f, 158f);
            CpSectionTitle(cult.transform, "◆ 修炼", XiuXian.Core.UITheme.C("ui.c094"));
            charFields["CultPoints"] = CpLine(cult.transform, "CultPoints", 0);
            charFields["CultTarget"] = CpLine(cult.transform, "CultTarget", 1);
            charFields["CultSpeed"] = CpLine(cult.transform, "CultSpeed", 2);
            charFields["BreakInfo"] = CpLine(cult.transform, "BreakInfo", 3);

            // ---- 右列下：已穿戴装备 ----
            var equip = CpCard(root, "Equip", 430f, -342f, 408f, 198f);
            CpSectionTitle(equip.transform, "◆ 已穿戴", XiuXian.Core.UITheme.C("ui.c026"));
            charFields["EquipList"] = CpText(equip.transform, "EquipList", "", 14, CpBody, TextAnchor.UpperLeft,
                14f, -42f, 380f, 144f);

            // ---- 底部提示 ----
            var tip = SysText(root, "Tip", "最终属性 = 基础 + 装备 + 增益 · 境界内经验驱动 1-9 级，升满 9 级可按 Tab 突破",
                13, CpDim, TextAnchor.MiddleCenter);
            var tiprt = tip.rectTransform;
            tiprt.anchorMin = new Vector2(0f, 0f); tiprt.anchorMax = new Vector2(1f, 0f);
            tiprt.pivot = new Vector2(0.5f, 0f);
            tiprt.offsetMin = new Vector2(0f, 8f); tiprt.offsetMax = new Vector2(0f, 28f);
        }

        /// <summary>
        /// 统一坐标约定：left 为距父容器左边的像素，top 为距父容器顶边向下的像素（负值），
        /// width/height 为尺寸。锚点与轴心固定在父容器左上角。
        /// </summary>
        private static GameObject CpRect(Transform parent, string name, float left, float top, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(left, top);
            rt.sizeDelta = new Vector2(width, height);
            return go;
        }

        private static GameObject CpCard(Transform parent, string name, float left, float top, float width, float height)
        {
            var go = CpRect(parent, name, left, top, width, height);
            go.AddComponent<Image>().color = CpCardBg;
            return go;
        }

        private Text CpText(Transform parent, string name, string content, int size, Color color,
            TextAnchor align, float left, float top, float width, float height)
        {
            var t = SysText(parent, name, content, size, color, align);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(left, top);
            rt.sizeDelta = new Vector2(width, height);
            return t;
        }

        private void CpDeco(Transform parent, string name, TextAnchor align, float left, float top, float width)
        {
            CpText(parent, name, "✦ ✦ ✦", 13, XiuXian.Core.UITheme.C("ui.c096"), align,
                left, top, width, 22f);
        }

        private void CpSectionTitle(Transform card, string text, Color color)
        {
            var t = CpText(card, "SectionTitle", text, 17, color, TextAnchor.MiddleLeft, 14f, -8f, 380f, 26f);
            t.fontStyle = FontStyle.Bold;
        }

        // 战斗属性卡的列边界（卡宽 408）
        private const float CpColNameL = 14f, CpColNameR = 150f;
        private const float CpColBaseR = 230f, CpColBonusR = 310f, CpColFinalR = 398f;

        private void CpColumnHeaders(Transform card)
        {
            CpText(card, "ColName", "属性", 13, CpDim, TextAnchor.MiddleLeft,
                CpColNameL, -42f, CpColNameR - CpColNameL, 20f);
            CpText(card, "ColBase", "基础", 13, CpDim, TextAnchor.MiddleRight,
                CpColNameR, -42f, CpColBaseR - CpColNameR, 20f);
            CpText(card, "ColBonus", "加成", 13, CpDim, TextAnchor.MiddleRight,
                CpColBaseR, -42f, CpColBonusR - CpColBaseR, 20f);
            CpText(card, "ColFinal", "最终", 13, CpDim, TextAnchor.MiddleRight,
                CpColBonusR, -42f, CpColFinalR - CpColBonusR, 20f);
        }

        /// <summary>一条三列属性行（基础 / 加成 / 最终），三列分别登记到刷新字典</summary>
        private void CpStatRow(Transform card, string label, string key, Color nameColor, int rowIndex)
        {
            float top = -66f - rowIndex * 27f;
            const float h = 24f;
            var nameT = CpText(card, key + "_Name", label, 15, nameColor, TextAnchor.MiddleLeft,
                CpColNameL, top, CpColNameR - CpColNameL, h);
            nameT.fontStyle = FontStyle.Bold;
            charFields[key + "_Base"] = CpText(card, key + "_Base", "", 15,
                XiuXian.Core.UITheme.C("ui.c107"), TextAnchor.MiddleRight,
                CpColNameR, top, CpColBaseR - CpColNameR, h);
            charFields[key + "_Bonus"] = CpText(card, key + "_Bonus", "", 14, CpPlus, TextAnchor.MiddleRight,
                CpColBaseR, top, CpColBonusR - CpColBaseR, h);
            charFields[key + "_Final"] = CpText(card, key + "_Final", "", 15, CpGold, TextAnchor.MiddleRight,
                CpColBonusR, top, CpColFinalR - CpColBonusR, h);
        }

        private Text CpLine(Transform card, string key, int rowIndex)
        {
            return CpText(card, key, "", 15, CpBody, TextAnchor.MiddleLeft,
                14f, -40f - rowIndex * 26f, 374f, 24f);
        }

        private void RefreshCharPanel()
        {
            if (charFields.Count == 0 || playerStats == null || playerStats.profile == null) return;
            var p = playerStats.profile;
            var eb = playerStats.equipmentBonus;
            var bb = playerStats.buffBonus;

            int totalLv = (int)p.realm * 9 + p.GetRealmLevel();
            SetCp("Name", $"{p.characterName}　<color=#C9CDD6>{p.GetClassName()}</color>　<color=#FFDF9A>等级{totalLv}</color>");
            SetCp("Realm", $"境界：{p.GetRealmName()}　　境界内经验：{FmtPair(p.realmExp, p.GetRealmExpForBreakthrough())}");
            // 战斗力 = 生命*0.1 + 攻击*1 + 防御*0.5 + 身法*0.5 + 暴击*10 + 暴伤*5
            float power = playerStats.FinalMaxHealth * 0.1f + playerStats.FinalAttack * 1f
                + playerStats.FinalDefense * 0.5f + playerStats.FinalSpeed * 0.5f
                + playerStats.FinalCritRate * 100f * 10f + playerStats.FinalCritDamage * 5f;
            SetCp("Power", $"⚔ 战力 {power:F0}");
            SetCp("Currency", $"灵石 {p.spiritStones}　·　金币 {p.gold}");

            // 战斗属性三列：基础 / 装备+增益 / 最终（生命法力最终列显示 当前/上限）
            SetStat("HP", p.maxHealth, eb.maxHealth + bb.maxHealth, playerStats.FinalMaxHealth,
                null, null, $"{p.currentHealth:F0} / {playerStats.FinalMaxHealth:F0}");
            SetStat("MP", p.maxMana, eb.maxMana + bb.maxMana, playerStats.FinalMaxMana,
                null, null, $"{p.currentMana:F0} / {playerStats.FinalMaxMana:F0}");
            SetStat("ATK", p.attack, eb.attack + bb.attack, playerStats.FinalAttack);
            SetStat("DEF", p.defense, eb.defense + bb.defense, playerStats.FinalDefense);
            SetStat("SPD", p.speed, eb.speed + bb.speed, playerStats.FinalSpeed);
            // 暴击/暴伤保留小数，避免 5% 被取整成 5 后看不出差异
            float critBonus = (eb.critRate + bb.critRate) * 100f;
            SetStat("CRIT", p.critRate * 100f, critBonus, playerStats.FinalCritRate * 100f,
                $"{p.critRate * 100f:F1}%",
                critBonus > 0.001f ? $"+{critBonus:F1}%" : "—",
                $"{playerStats.FinalCritRate * 100f:F1}%");
            SetStat("CRITDMG", p.critDamage, eb.critDamage + bb.critDamage, playerStats.FinalCritDamage,
                $"×{p.critDamage:F2}", null, $"×{playerStats.FinalCritDamage:F2}");

            // 修炼信息
            long ccur, cneed;
            if (cultivation != null) cultivation.GetCultivationDisplay(out ccur, out cneed);
            else { ccur = p.cultivationPoints; cneed = 1; }
            SetCp("CultPoints", $"当前修为：<color=#FFDF9A>{ccur}</color>");
            SetCp("CultTarget", $"下一目标：<color=#C9CDD6>{FmtPair(ccur, cneed)}</color>");
            var root = XiuXian.Core.RootTable.Get(p.rootId);
            float rootMul = root != null ? root.cultSpeed : 1f;
            string rootTxt = root != null
                ? $"　<color=#{UnityEngine.ColorUtility.ToHtmlStringRGB(root.color)}>灵根：{root.name}</color>"
                : "";
            SetCp("CultSpeed", $"修炼速度：×{p.cultivationSpeed * rootMul:F2}{rootTxt}{(cultivation != null && cultivation.isMeditating ? "　<color=#8CFF99>打坐中</color>" : "")}");

            if (cultivation != null)
            {
                var next = cultivation.GetNextRealmData();
                if (next == null)
                    SetCp("BreakInfo", "<color=#FFDF9A>已至仙人之境，无可突破</color>");
                else
                {
                    float chance = Mathf.Clamp01(next.baseBreakthroughChance + p.breakthroughChance);
                    bool expReady = p.realmExp >= p.GetRealmExpForBreakthrough();
                    SetCp("BreakInfo",
                        $"突破 {next.realmName}：成功率 <color=#FFDF9A>{chance * 100f:F0}%</color>" +
                        (next.requiresTribulation ? "　<color=#FF8A66>需渡劫</color>" : "") +
                        (expReady ? "　<color=#8CFF99>可突破(Tab)</color>" : "　<color=#8A8F98>经验未满</color>"));
                }
            }
            else SetCp("BreakInfo", "");

            // 临时增益（丹药等提供的 buffBonus）
            SetCp("BuffLine", DescribeBuff(bb));
            SetCp("BuffNote", HasAnyBuff(bb)
                ? "增益为临时效果，突破或结算后可能清零"
                : "当前没有生效的临时增益");

            // 装备一览（含空槽）
            if (inventory != null)
            {
                var sb = new System.Text.StringBuilder();
                foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
                {
                    var eq = inventory.GetEquipped(slot);
                    if (eq != null)
                    {
                        var rc = eq.GetRarityColor();
                        sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(rc)}>{slot.GetName()}：{eq.equipmentName}</color>");
                        sb.Append($"　<color=#8A8F98>攻+{eq.baseBonus.attack:F0} 防+{eq.baseBonus.defense:F0}</color>");
                    }
                    else sb.Append($"<color=#5A5F68>{slot.GetName()}：—</color>");
                    sb.AppendLine();
                }
                SetCp("EquipList", sb.ToString().TrimEnd());
            }
        }

        private void SetCp(string key, string richText)
        {
            Text t;
            if (charFields.TryGetValue(key, out t) && t != null) t.text = richText;
        }

        /// <summary>临时增益是否存在任何一项非零加成</summary>
        private static bool HasAnyBuff(AttributeBonus b)
        {
            return Mathf.Abs(b.maxHealth) > 0.001f || Mathf.Abs(b.maxMana) > 0.001f
                || Mathf.Abs(b.attack) > 0.001f || Mathf.Abs(b.defense) > 0.001f
                || Mathf.Abs(b.speed) > 0.001f || Mathf.Abs(b.critRate) > 0.0001f
                || Mathf.Abs(b.critDamage) > 0.001f || Mathf.Abs(b.cultivationSpeed) > 0.001f;
        }

        /// <summary>把临时增益拼成一行可读文本，仅列出非零项</summary>
        private static string DescribeBuff(AttributeBonus b)
        {
            var parts = new List<string>();
            if (Mathf.Abs(b.maxHealth) > 0.001f) parts.Add($"生命 +{b.maxHealth:F0}");
            if (Mathf.Abs(b.maxMana) > 0.001f) parts.Add($"法力 +{b.maxMana:F0}");
            if (Mathf.Abs(b.attack) > 0.001f) parts.Add($"攻击 +{b.attack:F0}");
            if (Mathf.Abs(b.defense) > 0.001f) parts.Add($"防御 +{b.defense:F0}");
            if (Mathf.Abs(b.speed) > 0.001f) parts.Add($"身法 +{b.speed:F1}");
            if (Mathf.Abs(b.critRate) > 0.0001f) parts.Add($"暴击 +{b.critRate * 100f:F1}%");
            if (Mathf.Abs(b.critDamage) > 0.001f) parts.Add($"暴伤 +{b.critDamage:F2}");
            if (Mathf.Abs(b.cultivationSpeed) > 0.001f) parts.Add($"修炼 ×{b.cultivationSpeed:F2}");
            if (parts.Count == 0) return "<color=#8A8F98>无</color>";
            return "<color=#8CE6F0>" + string.Join("　·　", parts.ToArray()) + "</color>";
        }

        /// <summary>三列数值行：缺省按整数显示，可用 baseText/bonusText/finalText 覆盖为自定义文本</summary>
        private void SetStat(string key, float baseVal, float bonusVal, float finalVal,
            string baseText = null, string bonusText = null, string finalText = null)
        {
            Text bt, nt, ft;
            if (!charFields.TryGetValue(key + "_Base", out bt)) return;
            charFields.TryGetValue(key + "_Bonus", out nt);
            charFields.TryGetValue(key + "_Final", out ft);
            if (bt != null) bt.text = baseText ?? baseVal.ToString("F0");
            if (nt != null) nt.text = bonusText ?? (bonusVal > 0.001f ? "+" + bonusVal.ToString("F0") : "—");
            if (ft != null) ft.text = finalText ?? finalVal.ToString("F0");
        }

        // ================== 通知 ==================

        public void ShowNotification(string message)
        {
            if (notificationText == null) { Debug.Log("[提示] " + message); return; }
            Debug.Log("[提示] " + message);
            notificationText.text = message;
            notificationText.gameObject.SetActive(true);
            notificationTimer = notificationDuration;
        }

        private void UpdateNotification()
        {
            if (notificationTimer > 0)
            {
                notificationTimer -= Time.deltaTime;
                if (notificationTimer <= 0 && notificationText != null)
                {
                    notificationText.gameObject.SetActive(false);
                }
            }
        }
    }
}
