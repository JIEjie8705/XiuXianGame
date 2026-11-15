using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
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

        GameObject panel;
        Transform gridParent;
        Font uiFont;
        readonly List<GameObject> cells = new List<GameObject>();
        bool built;

        static readonly Color PanelBg = new Color(0.05f, 0.06f, 0.09f, 0.95f);
        static readonly Color CellBg = new Color(0.14f, 0.16f, 0.20f, 1f);
        static readonly Color CellBgHover = new Color(0.22f, 0.25f, 0.32f, 1f);
        static readonly Color Gold = new Color(1f, 0.87f, 0.5f);
        static readonly Color TextMain = new Color(0.93f, 0.91f, 0.83f);

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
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
            if (Input.GetKeyDown(KeyCode.B)) Toggle();
        }

        void Toggle()
        {
            EnsureBuilt();
            if (panel == null) return;
            bool show = !panel.activeSelf;
            panel.SetActive(show);
            if (show) Refresh();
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
            panel.SetActive(false);

            // 标题
            var title = MakeText(panel.transform, "Title", "背包（B 关闭）", 18, Gold);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -32f);
            trt.offsetMax = new Vector2(0f, -6f);

            // 网格容器
            var gridGO = new GameObject("Grid", typeof(RectTransform));
            gridGO.transform.SetParent(panel.transform, false);
            var grt = (RectTransform)gridGO.transform;
            grt.anchorMin = new Vector2(0f, 0f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.offsetMin = new Vector2(10f, 10f);
            grt.offsetMax = new Vector2(-10f, -40f);
            var grid = gridGO.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(92f, 64f);
            grid.spacing = new Vector2(6f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.UpperCenter;
            gridParent = gridGO.transform;
        }

        public void Refresh()
        {
            EnsureBuilt();
            foreach (var c in cells) if (c != null) Destroy(c);
            cells.Clear();

            var inv = FindPlayerInventory();
            if (inv == null) return;

            for (int i = 0; i < inv.inventory.Count; i++)
            {
                var slot = inv.inventory[i];
                if (slot.IsEmpty || slot.itemData == null) continue;
                var it = slot.itemData;
                int captured = i;

                var cell = MakeCell(gridParent, $"Cell_{i}",
                    it.itemName,
                    slot.count > 1 ? "x" + slot.count : "",
                    it.itemType == ItemType.Equipment ? "穿" : "用",
                    () => OnClickItem(captured));
                cells.Add(cell);
                // 加图标
                AddItemIcon(cell.transform, it);
            }

            if (cells.Count == 0)
            {
                var empty = MakeText(gridParent, "Empty", "（空空如也）", 14, TextMain);
                cells.Add(empty.gameObject);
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

            // 物品名（上半）
            var nameText = MakeText(go.transform, "Name", itemName, 12, TextMain);
            var nrt = (RectTransform)nameText.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.45f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.offsetMin = new Vector2(2f, 0f);
            nrt.offsetMax = new Vector2(-2f, -2f);

            // 数量+操作（下半）
            var sub = MakeText(go.transform, "Sub", $"{countText} [{action}]", 11, Gold);
            var srt = (RectTransform)sub.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.45f);
            srt.offsetMin = new Vector2(2f, 2f);
            srt.offsetMax = new Vector2(-2f, 0f);

            return go;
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
            string iconPath = "Art/Icons/";
            // 根据装备类型选图标
            if (item.itemType == ItemType.Equipment && item.linkedEquipment != null)
            {
                var e = item.linkedEquipment;
                switch (e.slot)
                {
                    case EquipmentSlot.Weapon: iconPath += "weapon"; break;
                    case EquipmentSlot.Helmet: iconPath += "helmet"; break;
                    case EquipmentSlot.Armor: iconPath += "armor"; break;
                    case EquipmentSlot.Boots: iconPath += "boots"; break;
                    case EquipmentSlot.Necklace: iconPath += "necklace"; break;
                    case EquipmentSlot.Ring: iconPath += "ring"; break;
                    default: iconPath = ""; break;
                }
            }
            else
            {
                // 消耗品/材料用默认图标
                iconPath = "";
            }

            if (string.IsNullOrEmpty(iconPath)) return;

            var tex = Resources.Load<Texture2D>(iconPath);
            if (tex == null) return;

            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(parent, false);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * 0.5f);
            iconImg.raycastTarget = false;
            var rt = (RectTransform)iconGo.transform;
            rt.anchorMin = new Vector2(0.5f, 0.75f);
            rt.anchorMax = new Vector2(0.5f, 0.75f);
            rt.sizeDelta = new Vector2(32, 32);
            rt.anchoredPosition = Vector2.zero;
        }

        GameObject popup;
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
                descText = $"品级：{GradeCN(e.rarity)}\n攻击：+{e.baseBonus.attack:F0}　防御：+{e.baseBonus.defense:F0}　生命：+{e.baseBonus.maxHealth:F0}\n{descText}";
            }
            else if (string.IsNullOrEmpty(descText))
            {
                // 消耗品/材料等没有description时给个默认说明
                switch (item.itemType)
                {
                    case ItemType.Consumable:
                        descText = "消耗品：点击使用按钮服用";
                        break;
                    case ItemType.Material:
                        descText = "材料：可用于炼器炼丹";
                        break;
                    case ItemType.QuestItem:
                        descText = "任务物品：不可丢弃";
                        break;
                    case ItemType.CultivationItem:
                        descText = "修炼用品：用于提升修为";
                        break;
                    default:
                        descText = $"{item.itemType}类物品";
                        break;
                }
            }
            if (desc) desc.text = descText;

            popup.SetActive(true);
        }

        void EnsurePopup()
        {
            if (popup != null) return;
            Canvas canvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) { canvas = c; break; }
            if (canvas == null) return;

            popup = new GameObject("ItemPopup", typeof(RectTransform));
            popup.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)popup.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(420f, 300f);
            popup.AddComponent<Image>().color = new Color(0.08f, 0.09f, 0.12f, 0.98f);

            // 标题
            var title = MakeText(popup.transform, "TitleText", "", 20, Gold);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -36f);
            trt.offsetMax = new Vector2(0f, -8f);

            // 描述（大区域，标题下方到底部按钮上方）
            var desc = MakeText(popup.transform, "DescText", "", 14, TextMain);
            var drt = (RectTransform)desc.rectTransform;
            drt.anchorMin = new Vector2(0f, 0f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.offsetMin = new Vector2(16f, 60f);
            drt.offsetMax = new Vector2(-16f, -44f);
            desc.alignment = TextAnchor.UpperLeft;

            // 四个按钮：使用/穿戴、分解、丢弃、关闭
            MakePopupBtn(popup.transform, "UseBtn", "使用/穿戴", new Vector2(95f, 34f), new Vector2(-165f, -110f), OnUseClicked);
            MakePopupBtn(popup.transform, "DecomposeBtn", "分解", new Vector2(95f, 34f), new Vector2(-55f, -110f), OnDecomposeClicked);
            MakePopupBtn(popup.transform, "DropBtn", "丢弃", new Vector2(95f, 34f), new Vector2(55f, -110f), OnDropClicked);
            MakePopupBtn(popup.transform, "CloseBtn", "关闭", new Vector2(95f, 34f), new Vector2(165f, -110f), () => popup.SetActive(false));

            popup.SetActive(false);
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
            img.color = new Color(0.18f, 0.22f, 0.30f, 1f);
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(0.3f, 0.4f, 0.55f, 1f);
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
            popup.SetActive(false);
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
            ShowNotification($"丢弃了 {name}");
            popup.SetActive(false);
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
                ShowNotification("只有装备才能分解");
                return;
            }

            // 按品级给材料
            var eq = slot.itemData.linkedEquipment;
            int stone = 0, iron = 0, copper = 0;
            switch (eq.rarity)
            {
                case EquipmentRarity.Common: stone = 1; iron = 1; break;
                case EquipmentRarity.Uncommon: stone = 2; copper = 1; break;
                case EquipmentRarity.Rare: stone = 3; iron = 1; copper = 1; break;
                case EquipmentRarity.Epic: stone = 5; iron = 2; copper = 2; break;
                default: stone = 10; iron = 3; copper = 3; break;
            }

            // 移除装备
            inv.RemoveItemAt(popupIndex, 1);

            // 给材料
            GiveItem(inv, "灵石", stone);
            GiveItem(inv, "铁矿", iron);
            GiveItem(inv, "铜矿", copper);

            ShowNotification($"分解完成：灵石x{stone}" + (iron > 0 ? $" 铁矿x{iron}" : "") + (copper > 0 ? $" 铜矿x{copper}" : ""));
            popup.SetActive(false);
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
                case EquipmentRarity.Common: return "凡品·白";
                case EquipmentRarity.Uncommon: return "良品·绿";
                case EquipmentRarity.Rare: return "精品·蓝";
                case EquipmentRarity.Epic: return "珍品·紫";
                case EquipmentRarity.Legendary: return "极品·橙";
                case EquipmentRarity.Mythic: return "仙器·金";
                default: return r.ToString();
            }
        }
    }
}
