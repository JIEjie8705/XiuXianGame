using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using XiuXian.Character;
using XiuXian.Inventory;
using XiuXian.Data;
using XiuXian.Core;

namespace XiuXian.UI
{
    /// <summary>
    /// 玩家背包面板 —— 按 B 开关。
    /// 网格布局：每行5个小格子，点一下使用/穿戴。
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        public static InventoryPanel Instance { get; private set; }
        /// <summary>新 B 键背包是否打开（供相机/输入层判断是否让位滚轮）。</summary>
        public bool IsOpen => panel != null && panel.activeSelf;

        GameObject panel;
        Transform gridParent;
        Font uiFont;
        readonly List<GameObject> cells = new List<GameObject>();
    string lastSig = "";    // 背包内容指纹：物品名 + 数量，变了才重建格子（堆叠品数量增加也会刷新）
        bool built;

        static readonly Color PanelBg = XiuXian.Core.UITheme.C("pal.bag_panel_bg");
        static readonly Color CellBg = XiuXian.Core.UITheme.C("ui.c202");
        static readonly Color CellBgHover = XiuXian.Core.UITheme.C("pal.cell_hover");
        static readonly Color Gold = XiuXian.Core.UITheme.C("pal.gold");
        static readonly Color TextMain = XiuXian.Core.UITheme.C("pal.text_main");

        void Awake()
        {
            // 场景里可能残留旧实例：不再让新实例自毁（那样谁都不处理 B 键），
            // 而是让旧实例停用、由新实例（GameManager 上那个）唯一接管输入。
            if (Instance != null && Instance != this)
            {
                Debug.Log("[输入诊断] 发现重复 InventoryPanel，旧实例已停用，由新实例接管 B 键");
                Instance.enabled = false;
            }
            Instance = this;
        }

        void Start()
        {
            // 删掉 ProjectBuilder 在场景里建的旧背包面板，避免两个叠在一起
            foreach (var go in FindObjectsOfType<GameObject>())
            {
                if (go.name == "InventoryPanel" && go != this.gameObject)
                {
                    Destroy(go);
                }
            }
            BuildUI();
        }

        void Update()
        {
            if (Instance != this) return;   // 只由当前接管实例处理按键，避免重复实例双触发
            TickHoverTip();
            // 详情弹窗：Esc 关闭；点空白（遮罩）也关闭，避开关闭按钮太小不好点
            if (popup != null && popup.activeSelf && Input.GetKeyDown(KeyCode.Escape)) ClosePopup();
            if (XiuXian.Core.KeyBindings.Down("PanelBag"))
            {
                Debug.Log($"[输入诊断] B 到达 InventoryPanel，built={built} panel={(panel == null ? "null" : panel.name)} enabled={enabled}");
                Toggle();
            }
        }

        void Toggle()
        {
            EnsureBuilt();
            if (panel == null) return;
            bool show = !panel.activeSelf;
            panel.SetActive(show);
            if (show)
            {
                Refresh();
                var sr = panel.GetComponentInChildren<ScrollRect>();
                if (sr != null) sr.verticalNormalizedPosition = 1f;
            }
            else if (popup != null && popup.activeSelf) ClosePopup();   // 关背包时连带收起详情弹窗
        }

        void EnsureBuilt() { if (!built) BuildUI(); }

        void BuildUI()
        {
            built = true;
            Canvas canvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) { canvas = c; break; }
            if (canvas == null) canvas = FindObjectOfType<Canvas>();
            if (canvas == null) return;
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 小面板：5列格子，每格 90x60，面板约 480x360
            panel = new GameObject("InventoryPanel", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)panel.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -20f);
            rt.sizeDelta = new Vector2(500f, 380f);
            panel.AddComponent<Image>().color = PanelBg;
            // 抬到顶层 Canvas 并放大（980×620），格数不变但一屏能看全
            XiuXian.Core.PanelLayer.Apply(panel, new Vector2(980f, 620f));
            panel.SetActive(false);

            // 标题
            var title = MakeText(panel.transform, "Title",
                TextTable.Format("ui.inv_title", "背包（{0} 关闭）", KeyBindings.Label("PanelBag", "B")), 18, Gold);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -32f);
            trt.offsetMax = new Vector2(0f, -6f);

            // 滚动宿主：标题下方到货币栏上方，超出一屏的格子可上下滑动 + 裁切
            var scrollGo = new GameObject("GridScroll", typeof(RectTransform));
            scrollGo.transform.SetParent(panel.transform, false);
            var srt = (RectTransform)scrollGo.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(10f, 40f); // 底部留40像素给货币栏
            srt.offsetMax = new Vector2(-10f, -40f);
            var hostImg = scrollGo.AddComponent<Image>();
            hostImg.color = XiuXian.Core.UITheme.C("ui.c125");
            hostImg.raycastTarget = true;

            var viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(scrollGo.transform, false);
            var vrt = (RectTransform)viewport.transform;
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(4f, 4f);
            vrt.offsetMax = new Vector2(-4f, -4f);
            var vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.02f);
            var mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            // 网格容器（Content）：高度随行数自适应，垂直方向滚动
            var gridGO = new GameObject("Grid", typeof(RectTransform));
            gridGO.transform.SetParent(viewport.transform, false);
            var grt = (RectTransform)gridGO.transform;
            grt.anchorMin = new Vector2(0f, 1f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.offsetMin = grt.offsetMax = Vector2.zero;
            var grid = gridGO.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(92f, 84f);
            grid.spacing = new Vector2(4f, 4f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 10;
            grid.childAlignment = TextAnchor.UpperCenter;
            var fitter = gridGO.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            gridParent = gridGO.transform;

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            scroll.viewport = vrt;
            scroll.content = grt;

            BuildHoverTip();

            // 底部货币栏，三行白色字
            var currencyGo = new GameObject("CurrencyBar", typeof(RectTransform));
            currencyGo.transform.SetParent(panel.transform, false);
            var curRt = (RectTransform)currencyGo.transform;
            curRt.anchorMin = new Vector2(0f, 0f);
            curRt.anchorMax = new Vector2(1f, 0f);
            curRt.pivot = new Vector2(0f, 0f);
            curRt.anchoredPosition = new Vector2(0f, 0f);
            curRt.sizeDelta = new Vector2(0f, 35f);
            var curBg = currencyGo.AddComponent<Image>();
            curBg.color = XiuXian.Core.UITheme.C("ui.c136");
            string[] names = { "金币", "灵石", "灵玉" };
            string[] labelIds = { "ui.inv_gold", "ui.inv_stone", "ui.inv_jade" };
            string[] labelCn = { "金币：{0}", "灵石：{0}", "灵玉：{0}" };
            for (int i = 0; i < 3; i++)
            {
                var row = MakeText(currencyGo.transform, names[i],
                    TextTable.Format(labelIds[i], labelCn[i], 0), 14, Color.white);
                var rowRt = row.rectTransform;
                rowRt.anchorMin = new Vector2(0f, 0f);
                rowRt.anchorMax = new Vector2(0f, 0f);
                rowRt.pivot = new Vector2(0f, 0f);
                rowRt.anchoredPosition = new Vector2(10f + i * 160f, 8f);
                rowRt.sizeDelta = new Vector2(150f, 20f);
                row.alignment = TextAnchor.MiddleLeft;
            }
        }

        public void Refresh()
        {
            EnsureBuilt();

            var inv = FindPlayerInventory();
            if (inv == null) return;

            // 更新底部货币数值，和左下角UIManager用同一个数据源，保证一致
            var uiMgr = UIManager.Instance;
            if (uiMgr != null && uiMgr.playerStats != null && uiMgr.playerStats.profile != null)
            {
                var profile = uiMgr.playerStats.profile;
                var curBar = panel.transform.Find("CurrencyBar");
                if (curBar != null)
                {
                    var goldTxt = curBar.Find("金币")?.GetComponent<Text>();
                    var stoneTxt = curBar.Find("灵石")?.GetComponent<Text>();
                    var jadeTxt = curBar.Find("灵玉")?.GetComponent<Text>();
                    if (goldTxt != null) goldTxt.text = TextTable.Format("ui.inv_gold", "金币：{0}", profile.gold);
                    if (stoneTxt != null) stoneTxt.text = TextTable.Format("ui.inv_stone", "灵石：{0}", profile.spiritStones);
                    if (jadeTxt != null) jadeTxt.text = TextTable.Format("ui.inv_jade", "灵玉：{0}", profile.jade);
                }
            }

            // 只在背包内容（物品或数量）变了的时候才重建格子，平时打开只显示，不销毁重建
            var sig = new System.Text.StringBuilder();
            int realCount = 0;
            foreach (var slot in inv.inventory)
            {
                if (slot.IsEmpty || slot.itemData == null) continue;
                realCount++;
                sig.Append(slot.itemData.GetInstanceID()).Append('*').Append(slot.count).Append('|');
            }
            if (realCount == 0) sig.Append("empty");
            bool needRebuild = (cells.Count != Mathf.Max(realCount, 1)) || lastSig != sig.ToString();

            if (needRebuild)
            {
                foreach (var c in cells) if (c != null) Destroy(c);
                cells.Clear();

                for (int i = 0; i < inv.inventory.Count; i++)
                {
                    var slot = inv.inventory[i];
                    if (slot.IsEmpty || slot.itemData == null) continue;
                    var it = slot.itemData;
                    int captured = i;

                    var cell = MakeCell(gridParent, $"Cell_{i}",
                        it.itemName,
                        slot.count > 1 ? "×" + slot.count : "",
                        it.itemType == ItemType.Equipment
                            ? TextTable.Get("ui.inv_wear", "穿")
                            : TextTable.Get("ui.inv_use", "用"),
                        () => OnClickItem(captured));
                    cells.Add(cell);
                    AddItemIcon(cell.transform, it); // 加回物品图标
                }

                if (cells.Count == 0)
                {
                    var empty = MakeText(gridParent, "Empty", TextTable.Get("ui.inv_empty", "（空空如也）"), 14, TextMain);
                    cells.Add(empty.gameObject);
                }

                lastSig = sig.ToString();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)gridParent);
            }
        }

        GameObject MakeCell(Transform parent, string name, string itemName, string countText, string action, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = CellBg;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = CellBgHover;
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick());

            // 图标主视图：格子只放图，名字/操作放在悬停提示和详情弹窗里
            var hover = go.AddComponent<CellHover>();
            hover.tip = itemName + (string.IsNullOrEmpty(countText) ? "" : "  " + countText) + "　左键[" + action + "]";

            // 数量（右下角，堆叠时才显示）
            if (!string.IsNullOrEmpty(countText))
            {
                var qty = MakeText(go.transform, "Qty", countText, 15, Gold);
                qty.alignment = TextAnchor.MiddleRight;
                qty.fontStyle = FontStyle.Bold;
                var qrt = (RectTransform)qty.rectTransform;
                qrt.anchorMin = new Vector2(0.4f, 0f);
                qrt.anchorMax = new Vector2(1f, 0.32f);
                qrt.offsetMin = new Vector2(0f, 1f);
                qrt.offsetMax = new Vector2(-5f, 0f);
                var shadow = qty.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
                shadow.effectDistance = new Vector2(1f, -1f);
            }

            return go;
        }

        // ================= 悬停提示 =================

        Text hoverTip;
        RectTransform hoverTipRt;

        void BuildHoverTip()
        {
            var go = new GameObject("HoverTip", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel.transform, false);
            var bgImg = go.GetComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.75f);
            bgImg.raycastTarget = false;
            hoverTipRt = (RectTransform)go.transform;
            hoverTipRt.anchorMin = hoverTipRt.anchorMax = new Vector2(0.5f, 0.5f);
            hoverTipRt.pivot = new Vector2(0.5f, 0.5f);
            hoverTipRt.sizeDelta = new Vector2(360f, 26f);

            var tip = MakeText(go.transform, "Text", "", 14, Gold);
            tip.alignment = TextAnchor.MiddleCenter;
            tip.fontStyle = FontStyle.Bold;
            var sh = tip.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.95f);
            sh.effectDistance = new Vector2(1f, -1f);
            tip.rectTransform.anchorMin = Vector2.zero;
            tip.rectTransform.anchorMax = Vector2.one;
            tip.rectTransform.offsetMin = tip.rectTransform.offsetMax = Vector2.zero;

            go.transform.SetAsLastSibling();
            hoverTip = tip;
            go.SetActive(false);
        }

        void TickHoverTip()
        {
            if (hoverTipRt == null || !hoverTipRt.gameObject.activeSelf) return;
            if (panel == null) return;
            Canvas cv = panel.GetComponentInParent<Canvas>();
            var cam = (cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay) ? cv.worldCamera : null;
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)panel.transform, Input.mousePosition, cam, out local);
            local.x = Mathf.Clamp(local.x, -400f, 400f);
            local.y = Mathf.Clamp(local.y, -270f, 250f);
            hoverTipRt.anchoredPosition = local + new Vector2(0f, 42f);
        }

        public void ShowHoverTip(string text)
        {
            if (hoverTip == null) return;
            hoverTip.text = text;
            hoverTip.transform.parent.gameObject.SetActive(true);
        }

        public void HideHoverTip()
        {
            if (hoverTip != null) hoverTip.transform.parent.gameObject.SetActive(false);
        }

        InventorySystem FindPlayerInventory()
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            return go != null ? go.GetComponent<InventorySystem>() : null;
        }

        void OnClickItem(int index)
        {
            var inv = FindPlayerInventory();
            if (inv == null) return;
            if (index < 0 || index >= inv.inventory.Count) return;
            var slot = inv.inventory[index];
            if (slot.IsEmpty || slot.itemData == null) return;
            ShowItemPopup(index, slot.itemData, slot.count);
        }

        // ================= 物品详情弹窗 =================

        void AddItemIcon(Transform parent, ItemData item)
        {
            var sprite = ResolveItemIcon(item);
            if (sprite == null) return;

            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(parent, false);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = sprite;
            iconImg.preserveAspect = true;   // 不再把细长剑/项链拉成方块
            iconImg.raycastTarget = false;
            iconImg.color = new Color(1f, 1f, 1f, 0.98f);
            var rt = (RectTransform)iconGo.transform;
            rt.SetAsFirstSibling();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(72, 72);
            rt.anchoredPosition = new Vector2(0f, 2f);
        }

        static Color RarityTint(EquipmentRarity r)
        {
            switch (r)
            {
                case EquipmentRarity.Uncommon: return new Color(0.82f, 1f, 0.88f, 0.94f);
                case EquipmentRarity.Rare: return new Color(0.82f, 0.91f, 1f, 0.94f);
                case EquipmentRarity.Epic: return new Color(0.92f, 0.84f, 1f, 0.94f);
                case EquipmentRarity.Legendary: return new Color(1f, 0.94f, 0.78f, 0.95f);
                case EquipmentRarity.Mythic: return new Color(1f, 0.84f, 0.82f, 0.95f);
                default: return new Color(1f, 1f, 1f, 0.92f);
            }
        }

        // 资产名 → 图标表里的物品ID：CSV:IT001 → IT001（没有前缀的资产名原样用）
        static string ItemIconId(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return "";
            return assetName.StartsWith("CSV:") ? assetName.Substring(4) : assetName;
        }

        // 图标解析：资产ID → 物品名回查ID → 装备按部位兜底（兼容不带 CSV: 前缀的老资产）
        static Sprite ResolveItemIcon(ItemData item)
        {
            if (item == null) return null;
            var s = ItemIcons.Get(ItemIconId(item.name));
            if (s != null) return s;

            string byName = ItemIcons.FindIdByName(item.itemName);
            if (!string.IsNullOrEmpty(byName))
            {
                s = ItemIcons.Get(byName);
                if (s != null) return s;
            }

            if (item.linkedEquipment != null)
                return ItemIcons.BySlot(item.linkedEquipment.slot);
            return null;
        }

        GameObject popup;
        GameObject popupCanvas;
        GameObject popupBlocker;   // 弹窗背后的遮罩：点击面板外任意处即关闭详情
        Image popupIcon;
        int popupIndex = -1;

        void ShowItemPopup(int index, ItemData item, int count)
        {
            EnsurePopup();
            popupIndex = index;
            popup.transform.SetAsLastSibling(); // 置顶，不被背包面板遮挡

            // 填充内容
            var title = popup.transform.Find("TitleText")?.GetComponent<Text>();
            if (title) title.text = item.itemName + (count > 1 ? "  x" + count : "");

            var desc = popup.transform.Find("DescText")?.GetComponent<Text>();
            string descText = string.IsNullOrEmpty(item.description) ? "" : item.description;
            if (item.itemType == ItemType.Equipment && item.linkedEquipment != null)
            {
                var e = item.linkedEquipment;
                descText = TextTable.Format("ui.inv_grade", "品级：{0}", GradeCN(e.rarity))
                    + "\n" + TextTable.Format("ui.inv_stats", "攻击：+{0}　防御：+{1}　生命：+{2}",
                        e.baseBonus.attack.ToString("F0"), e.baseBonus.defense.ToString("F0"), e.baseBonus.maxHealth.ToString("F0"))
                    + "\n" + descText;

                // 穿戴条件：详情面板直接显示需求等级/境界，并对照当前境界标注是否满足
                var stats = UIManager.Instance != null ? UIManager.Instance.playerStats : null;
                var profile = stats != null ? stats.profile : null;
                bool canEquip = profile != null && e.CanEquip(profile);
                string state = canEquip ? "（已满足）"
                    : profile == null ? "（未满足）"
                    : "（当前 Lv" + profile.level + " " + profile.realm.GetName() + "，未满足）";
                descText += "\n穿戴需求：等级≥" + e.requiredLevel + "　境界≥"
                    + e.requiredRealm.GetName() + state;
            }
            else if (string.IsNullOrEmpty(descText))
            {
                // 消耗品/材料等没有description时给个默认说明
                switch (item.itemType)
                {
                    case ItemType.Consumable:
                        descText = TextTable.Get("ui.inv_desc_consumable", "消耗品：点击使用按钮服用");
                        break;
                    case ItemType.Material:
                        descText = TextTable.Get("ui.inv_desc_material", "材料：可用于炼器炼丹");
                        break;
                    case ItemType.QuestItem:
                        descText = TextTable.Get("ui.inv_desc_quest", "任务物品：不可丢弃");
                        break;
                    case ItemType.CultivationItem:
                        descText = TextTable.Get("ui.inv_desc_cult", "修炼用品：用于提升修为");
                        break;
                    default:
                        descText = TextTable.Format("ui.inv_desc_other", "{0}类物品", item.itemType);
                        break;
                }
            }
            if (desc) desc.text = descText;

            if (popupIcon != null)
            {
                var sp = ResolveItemIcon(item);
                popupIcon.sprite = sp;
                popupIcon.enabled = sp != null;
            }

            if (popupBlocker != null) popupBlocker.SetActive(true);
            popup.SetActive(true);
        }

        /// <summary>收起详情弹窗（连同背后遮罩）。</summary>
        void ClosePopup()
        {
            if (popup != null) popup.SetActive(false);
            if (popupBlocker != null) popupBlocker.SetActive(false);
        }

        void EnsurePopup()
        {
            if (popup != null) return;

            // 弹窗独立顶层 Canvas（sortingOrder 260，高于背包所在 PanelTopCanvas 250），
            // 自带 GraphicRaycaster；否则点击会被下面的背包格子拦截，按钮点不动。
            var cgo = new GameObject("ItemPopupCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            popupCanvas = cgo;
            var cv = cgo.GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 260;
            var sc = cgo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1280f, 720f);
            sc.matchWidthOrHeight = 0.5f;

            // 全屏遮罩（在弹窗之前创建，故绘制在弹窗之下）：点空白处关闭详情
            popupBlocker = new GameObject("PopupBlocker", typeof(RectTransform));
            popupBlocker.transform.SetParent(cgo.transform, false);
            var brt = (RectTransform)popupBlocker.transform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            var bimg = popupBlocker.AddComponent<Image>();
            bimg.color = new Color(0f, 0f, 0f, 0.25f);
            bimg.raycastTarget = true;
            var bbtn = popupBlocker.AddComponent<Button>();
            bbtn.targetGraphic = bimg;
            bbtn.transition = Selectable.Transition.None;
            bbtn.onClick.AddListener(ClosePopup);

            popup = new GameObject("ItemPopup", typeof(RectTransform));
            popup.transform.SetParent(cgo.transform, false);
            var rt = (RectTransform)popup.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(420f, 300f);
            var popupBg = popup.AddComponent<Image>();
            popupBg.color = XiuXian.Core.UITheme.C("ui.c033");
            popupBg.raycastTarget = true;

            // 标题
            var title = MakeText(popup.transform, "TitleText", "", 20, Gold);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -36f);
            trt.offsetMax = new Vector2(0f, -8f);

            // 图标（左上角，弹窗里给足尺寸）
            var iconGo = new GameObject("PopupIcon", typeof(RectTransform));
            iconGo.transform.SetParent(popup.transform, false);
            popupIcon = iconGo.AddComponent<Image>();
            popupIcon.preserveAspect = true;
            popupIcon.raycastTarget = false;
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0f, 1f);
            irt.anchoredPosition = new Vector2(16f, -48f);
            irt.sizeDelta = new Vector2(96f, 96f);

            // 描述（大区域，标题下方到底部按钮上方）
            var desc = MakeText(popup.transform, "DescText", "", 14, TextMain);
            var drt = (RectTransform)desc.rectTransform;
            drt.anchorMin = new Vector2(0f, 0f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.offsetMin = new Vector2(126f, 60f);
            drt.offsetMax = new Vector2(-16f, -44f);
            desc.alignment = TextAnchor.UpperLeft;
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            desc.verticalOverflow = VerticalWrapMode.Truncate;

            // 四个按钮：使用/穿戴、分解、丢弃、关闭
            MakePopupBtn(popup.transform, "UseBtn", TextTable.Get("ui.inv_popup_use", "使用/穿戴"), new Vector2(95f, 34f), new Vector2(-165f, -110f), OnUseClicked);
            MakePopupBtn(popup.transform, "DecomposeBtn", TextTable.Get("ui.inv_popup_decomp", "分解"), new Vector2(95f, 34f), new Vector2(-55f, -110f), OnDecomposeClicked);
            MakePopupBtn(popup.transform, "DropBtn", TextTable.Get("ui.inv_popup_drop", "丢弃"), new Vector2(95f, 34f), new Vector2(55f, -110f), OnDropClicked);
            MakePopupBtn(popup.transform, "CloseBtn", TextTable.Get("ui.inv_popup_close", "关闭"), new Vector2(95f, 34f), new Vector2(165f, -110f), ClosePopup);

            ClosePopup();
        }

        void MakePopupBtn(Transform parent, string name, string label, Vector2 size, Vector2 pos, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("ui.c205");
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = XiuXian.Core.UITheme.C("ui.c134");
            b.colors = colors;
            var t = MakeText(go.transform, "Label", label, 15, TextMain);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            b.onClick.AddListener(() => onClick());
        }

        void OnUseClicked()
        {
            var inv = FindPlayerInventory();
            if (inv == null || popupIndex < 0) return;
            if (inv.UseItemAt(popupIndex, out string msg))
                ShowNotification(msg);
            else if (!string.IsNullOrEmpty(msg))
                ShowNotification(msg);
            ClosePopup();
            Refresh();
        }

        void OnDropClicked()
        {
            var inv = FindPlayerInventory();
            if (inv == null || popupIndex < 0) return;
            // 移除一个
            var slot = inv.inventory[popupIndex];
            if (slot.IsEmpty) return;
            string name = slot.itemData.itemName;
            inv.RemoveItemAt(popupIndex, 1);
            ShowNotification(XiuXian.Core.TextTable.Format("INV_Discard", "丢弃了 {0}", name));
            ClosePopup();
            Refresh();
        }

        void OnDecomposeClicked()
        {
            var inv = FindPlayerInventory();
            if (inv == null || popupIndex < 0) return;
            var slot = inv.inventory[popupIndex];
            if (slot.IsEmpty || slot.itemData == null) return;
            if (slot.itemData.itemType != ItemType.Equipment || slot.itemData.linkedEquipment == null)
            {
                ShowNotification(XiuXian.Core.TextTable.Get("INV_OnlyEquip", "只有装备才能分解"));
                return;
            }

            // 分解返还按品级查表：收益在 分解返还_Dismantle.csv
            var eq = slot.itemData.linkedEquipment;
            var y = XiuXian.Core.DismantleTable.Get(eq.rarity.ToString(), 1, 0, 0);
            int stone = y.stone, iron = y.iron, copper = y.copper;

            // 移除装备
            inv.RemoveItemAt(popupIndex, 1);

            // 给材料
            GiveItem(inv, "灵石", stone);
            GiveItem(inv, "铁矿", iron);
            GiveItem(inv, "铜矿", copper);

            ShowNotification(XiuXian.Core.TextTable.Format("INV_Dismantle", "分解完成：灵石x{0}{1}{2}", stone,
                iron > 0 ? $" 铁矿x{iron}" : "", copper > 0 ? $" 铜矿x{copper}" : ""));
            ClosePopup();
            Refresh();
        }

        void GiveItem(InventorySystem inv, string name, int count)
        {
            if (count <= 0) return;
            ItemData item = null;
            foreach (var dbItem in GameManager.Instance.itemDatabase)
            {
                if (dbItem.itemName == name) { item = dbItem; break; }
            }
            if (item != null) inv.AddItem(item, count);
        }

        void ShowNotification(string msg) => UIManager.Instance?.ShowNotification(msg);

        Text MakeText(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static string GradeCN(EquipmentRarity r)
        {
            switch (r)
            {
                case EquipmentRarity.Common: return TextTable.Get("ui.grade_common", "凡品·白");
                case EquipmentRarity.Uncommon: return TextTable.Get("ui.grade_uncommon", "良品·绿");
                case EquipmentRarity.Rare: return TextTable.Get("ui.grade_rare", "精品·蓝");
                case EquipmentRarity.Epic: return TextTable.Get("ui.grade_epic", "珍品·紫");
                case EquipmentRarity.Legendary: return TextTable.Get("ui.grade_legendary", "极品·橙");
                case EquipmentRarity.Mythic: return TextTable.Get("ui.grade_mythic", "仙器·金");
                default: return r.ToString();
            }
        }

        /// <summary>切语言时重建面板（标题/货币/按钮标签都是建面板时读表，重建最省事）。</summary>
        public void RefreshLabels()
        {
            if (!built) return;
            bool wasOpen = panel != null && panel.activeSelf;
            if (panel != null) Destroy(panel);
            if (popup != null) Destroy(popup);
            if (popupCanvas != null) Destroy(popupCanvas);
            panel = null;
            popup = null;
            popupCanvas = null;
            popupBlocker = null;
            cells.Clear();
            built = false;
            BuildUI();
            if (wasOpen && panel != null)
            {
                panel.SetActive(true);
                Refresh();
            }
        }
    }

    /// <summary>格子悬停：把物品名/数量/操作显示到跟随鼠标的提示条上（图标主视图用）。</summary>
    public class CellHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string tip;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (InventoryPanel.Instance != null) InventoryPanel.Instance.ShowHoverTip(tip);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (InventoryPanel.Instance != null) InventoryPanel.Instance.HideHoverTip();
        }
    }
}
