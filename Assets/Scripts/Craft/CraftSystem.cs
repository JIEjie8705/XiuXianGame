using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Craft
{
    /// <summary>
    /// 炼丹 / 炼器系统 —— 挂在场景独立 GameObject 上。
    /// 运行时在主世界生成「丹炉」「器台」两座工作台；走近按 T 打开对应炼制面板。
    /// 配方代码内置，材料/产物均引用现有物品资产；含成功率与品质浮动（小概率额外 +1）。
    /// UI 用纯色+文字动态生成，与任务/副本面板同风格。快捷键 T。
    /// </summary>
    public class CraftSystem : MonoBehaviour
    {
        public static CraftSystem Instance { get; private set; }

        // ---------- 内置配方表 ----------
        static readonly CraftRecipe[] Recipes =
        {
            // 丹炉
            new CraftRecipe { recipeId = "c_pill_juling", title = "凝聚聚灵丹", station = CraftStation.Furnace,
                materials = new[] { new CraftMaterial("回血丹", 2), new CraftMaterial("灵石", 3) },
                resultItemName = "聚灵丹", resultCount = 1, successChance = 0.85f,
                description = "以回血丹为药引，聚灵石灵气炼成，服用 +800 修为。" },
            new CraftRecipe { recipeId = "c_pill_wudao", title = "参悟悟道丹", station = CraftStation.Furnace,
                materials = new[] { new CraftMaterial("聚灵丹", 2), new CraftMaterial("灵石", 5) },
                resultItemName = "悟道丹", resultCount = 1, successChance = 0.70f,
                description = "聚灵丹再精炼，药力磅礴，服用 +5000 修为。" },
            new CraftRecipe { recipeId = "c_pill_pojing", title = "淬炼破境丹", station = CraftStation.Furnace,
                materials = new[] { new CraftMaterial("回血丹", 1), new CraftMaterial("回灵丹", 1), new CraftMaterial("灵石", 6) },
                resultItemName = "破境丹", resultCount = 1, successChance = 0.60f,
                description = "气血灵双补为基，佐以灵石，可助突破 +30% 成功率。" },
            new CraftRecipe { recipeId = "c_pill_shengxian", title = "九转升仙丹", station = CraftStation.Furnace,
                materials = new[] { new CraftMaterial("破境丹", 2), new CraftMaterial("悟道丹", 1) },
                resultItemName = "升仙丹", resultCount = 1, successChance = 0.40f,
                description = "破境、悟道合炼的至宝，突破成功率 +60%。" },
            // 器台
            new CraftRecipe { recipeId = "c_equip_qingfeng", title = "锻打青锋剑", station = CraftStation.Forge,
                materials = new[] { new CraftMaterial("铁剑", 1), new CraftMaterial("灵石", 5) },
                resultItemName = "青锋剑", resultCount = 1, successChance = 0.75f,
                description = "以铁剑为坯，灌入灵石精铁，锻成良品灵器。" },
            new CraftRecipe { recipeId = "c_equip_daoopao", title = "织造道袍", station = CraftStation.Forge,
                materials = new[] { new CraftMaterial("布衣", 1), new CraftMaterial("灵石", 5) },
                resultItemName = "道袍", resultCount = 1, successChance = 0.75f,
                description = "布衣参入灵线，织成防御兼修行的道袍。" },
            new CraftRecipe { recipeId = "c_equip_kui", title = "铸就青铜盔", station = CraftStation.Forge,
                materials = new[] { new CraftMaterial("布衣", 1), new CraftMaterial("灵石", 4) },
                resultItemName = "青铜盔", resultCount = 1, successChance = 0.60f,
                description = "熔灵石刻纹为盔，护头固本。" },
            new CraftRecipe { recipeId = "c_equip_yuzhui", title = "琢磨灵玉坠", station = CraftStation.Forge,
                materials = new[] { new CraftMaterial("灵石", 10) },
                resultItemName = "灵玉坠", resultCount = 1, successChance = 0.50f,
                description = "聚十枚灵石精华，琢磨成攻防兼备的灵玉坠。" },
        };

        // ---------- 工作台布局 ----------
        static readonly Vector3 FurnacePos = new Vector3(-4f, 1f, -8f);
        static readonly Vector3 ForgePos = new Vector3(4f, 1f, -8f);
        const float StationRange = 6f;

        GameObject furnaceGO;
        GameObject forgeGO;
        CraftStation? nearestStation;   // 当前可交互工作台，null=不在任一工作台前

        GameObject playerGO;
        InventorySystem inventory;
        CharacterStats stats;

        // ---------- UI ----------
        Font uiFont;
        GameObject panel;
        Transform panelRowParent;
        Text panelTitle;
        readonly List<GameObject> panelRows = new List<GameObject>();
        float pollTimer;

        static readonly Color PanelBg = XiuXian.Core.UITheme.C("pal.panel_bg");
        static readonly Color RowBg = XiuXian.Core.UITheme.C("pal.row_bg");
        static readonly Color Gold = XiuXian.Core.UITheme.C("pal.gold");
        static readonly Color TextMain = XiuXian.Core.UITheme.C("pal.text_main");
        static readonly Color COk = XiuXian.Core.UITheme.C("ui.c213");
        static readonly Color CFail = XiuXian.Core.UITheme.C("ui.c214");

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Start()
        {
            BuildStations();
            BuildUI();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            pollTimer += Time.deltaTime;
            if (pollTimer >= 0.2f) { pollTimer = 0f; EnsurePlayer(); UpdateNearest(); }

            if (XiuXian.Core.KeyBindings.Down("PanelCraft"))
            {
                if (panel != null && panel.activeSelf) ClosePanel();
                else if (nearestStation.HasValue) OpenStation(nearestStation.Value);
                else XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CRAFT_NeedStation", "走近「丹炉」或「器台」后按 {0} 炼制", XiuXian.Core.KeyBindings.Label("PanelCraft", "T")));
            }
        }

        void EnsurePlayer()
        {
            if (playerGO != null && inventory != null) return;
            var po = GameObject.FindGameObjectWithTag("Player");
            if (po == null) return;
            playerGO = po;
            inventory = po.GetComponent<InventorySystem>();
            stats = po.GetComponent<CharacterStats>();
        }

        // ================= 工作台 =================
        void BuildStations()
        {
            furnaceGO = MakeStation("Furnace_丹炉", FurnacePos, XiuXian.Core.UITheme.C("ui.c215"), "丹炉\n[T] 炼丹");
            forgeGO = MakeStation("Forge_器台", ForgePos, XiuXian.Core.UITheme.C("ui.c216"), "器台\n[T] 炼器");
        }

        GameObject MakeStation(string name, Vector3 pos, Color col, string prompt)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1.4f, 1.4f, 1.4f);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = col;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 0.4f);
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var p = new GameObject("Prompt");
            p.transform.SetParent(go.transform, false);
            p.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            p.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            var tm = p.AddComponent<TextMesh>();
            tm.text = prompt;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.fontSize = 48;
            tm.characterSize = 0.08f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = XiuXian.Core.UITheme.C("pal.text_title");
            return go;
        }

        void UpdateNearest()
        {
            if (playerGO == null) { nearestStation = null; return; }
            Vector3 pp = playerGO.transform.position;
            nearestStation = null;
            if (furnaceGO != null && Vector3.Distance(pp, furnaceGO.transform.position) <= StationRange)
                nearestStation = CraftStation.Furnace;
            else if (forgeGO != null && Vector3.Distance(pp, forgeGO.transform.position) <= StationRange)
                nearestStation = CraftStation.Forge;

            // 面板开着时若离开工作台则自动关闭
            if (panel != null && panel.activeSelf && !nearestStation.HasValue) ClosePanel();
        }

        // ================= 炼制逻辑 =================
        /// <summary>背包是否备齐某配方材料。</summary>
        bool CanAfford(CraftRecipe r)
        {
            if (inventory == null || r.materials == null) return false;
            foreach (var m in r.materials)
            {
                if (m == null) continue;
                var it = FindItem(m.itemName);
                if (it == null) return false;
                if (inventory.CountItem(it) < Mathf.Max(1, m.count)) return false;
            }
            return true;
        }

        // ================= 灵石强化（器台专属） =================
        // 全部数值走 经济表_Economy.csv：上限、花费曲线、成功率曲线、掉级门槛
        static int MaxEnhance { get { return XiuXian.Core.EconomyTable.Int("enhance_max_level", 10); } }

        /// <summary>下一级强化所需灵石。</summary>
        public static int EnhanceCost(int currentLevel)
        {
            float b = XiuXian.Core.EconomyTable.Value("enhance_cost_base", 20f);
            float p = XiuXian.Core.EconomyTable.Value("enhance_cost_pow", 1.5f);
            return Mathf.RoundToInt(b * Mathf.Pow(currentLevel + 1, p));
        }

        /// <summary>下一级强化成功率（0~1）。</summary>
        public static float EnhanceChance(int currentLevel)
        {
            float b = XiuXian.Core.EconomyTable.Value("enhance_chance_base", 0.95f);
            float per = XiuXian.Core.EconomyTable.Value("enhance_chance_per_level", 0.08f);
            float min = XiuXian.Core.EconomyTable.Value("enhance_chance_min", 0.20f);
            float max = XiuXian.Core.EconomyTable.Value("enhance_chance_max", 0.95f);
            return Mathf.Clamp(b - currentLevel * per, min, max);
        }

        /// <summary>强化当前穿戴的武器。</summary>
        public void EnhanceWeapon()
        {
            if (inventory == null || stats == null) return;
            var weapon = inventory.GetEquipped(EquipmentSlot.Weapon);
            if (weapon == null) { Notify("请先装备一把武器再来强化"); return; }

            int lv = inventory.GetEnhanceLevel(EquipmentSlot.Weapon);
            if (lv >= MaxEnhance) { Notify("武器已强化至 +" + MaxEnhance + "，圆满"); return; }

            int cost = EnhanceCost(lv);
            if (stats.profile.spiritStones < cost)
            {
                Notify("灵石不足：强化至 +" + (lv + 1) + " 需要 " + cost + " 灵石（当前 " + stats.profile.spiritStones + "）");
                return;
            }

            stats.profile.spiritStones -= cost;
            float chance = EnhanceChance(lv);
            bool success = Random.value < chance;

            if (success)
            {
                int nl = lv + 1;
                inventory.SetEnhanceLevel(EquipmentSlot.Weapon, nl);
                Notify($"强化成功！{weapon.equipmentName} 升至 +{nl}", true);
                stats.OnStatsChanged?.Invoke();
                XiuXian.Core.AudioSystem.Play("enhance");
                if (Application.isPlaying) XiuXian.Core.AchievementSystem.Instance.OnEnhance(nl);
            }
            else
            {
                // 失败掉级门槛来自 经济表_Economy.csv（默认 +8 及以上失败掉 1 级）
                if (lv >= XiuXian.Core.EconomyTable.Int("enhance_downgrade_from_level", 8) && lv > 0)
                {
                    int nl = lv - 1;
                    inventory.SetEnhanceLevel(EquipmentSlot.Weapon, nl);
                    Notify($"强化失败，{weapon.equipmentName} 掉回 +{nl}");
                }
                else
                {
                    Notify($"强化失败，灵石碎裂（费用 {cost}）");
                }
                stats.OnStatsChanged?.Invoke();
            }

            RefreshPanel();
        }

        // ================= 词条洗练（器台专属） =================
        /// <summary>重掷当前武器的洗练词条（条数与消耗走 洗练配置_PolishConfig.csv）。</summary>
        public void PolishWeapon()
        {
            if (inventory == null) return;
            string msg;
            if (!inventory.PolishEquip(EquipmentSlot.Weapon, out msg))
            {
                Notify(msg);
                return;
            }
            stats?.OnStatsChanged?.Invoke();
            XiuXian.Core.AudioSystem.Play("enhance");
            RefreshPanel();
        }

        static string RarityName(EquipmentRarity r)
        {
            switch (r)
            {
                case EquipmentRarity.Common: return "凡品";
                case EquipmentRarity.Uncommon: return "良品";
                case EquipmentRarity.Rare: return "精品";
                case EquipmentRarity.Epic: return "极品";
                case EquipmentRarity.Legendary: return "仙品";
                case EquipmentRarity.Mythic: return "神品";
                default: return "未知";
            }
        }

        /// <summary>器台面板的洗练行：显示武器词条、洗练费用与按钮。</summary>
        void DrawPolishRow(ref float y)
        {
            var weapon = inventory != null ? inventory.GetEquipped(EquipmentSlot.Weapon) : null;
            int rarity = weapon != null ? (int)weapon.rarity : 0;
            int count = XiuXian.Core.PolishConfigTable.Count(rarity);
            int cost = XiuXian.Core.PolishConfigTable.Cost(rarity);

            var row = new GameObject("Row_Polish", typeof(RectTransform));
            row.transform.SetParent(panelRowParent, false);
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, 104f);
            row.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c218");

            string info;
            bool canDo;
            string btnLabel;
            if (weapon == null)
            {
                info = "<color=#FFDF9A>词条洗练 · 武器</color>\n<color=#FF9A9A>未装备武器，请先在背包穿戴一把武器。</color>";
                canDo = false; btnLabel = "无武器";
            }
            else if (count <= 0)
            {
                info = $"<color=#FFDF9A>词条洗练 · 武器</color>\n<color=#8CE6F0>{weapon.equipmentName}</color>（{RarityName(weapon.rarity)}）没有可洗练词条";
                canDo = false; btnLabel = "无词条";
            }
            else
            {
                long stone = stats != null ? stats.profile.spiritStones : 0;
                canDo = stone >= cost;
                string cur = weapon.GetPolishText();
                info = "<color=#FFDF9A>词条洗练 · 武器</color>\n"
                     + $"<color=#8CE6F0>{weapon.equipmentName}</color>（{RarityName(weapon.rarity)}，{count} 条词条）\n"
                     + (string.IsNullOrEmpty(cur)
                        ? "<color=#B9C0CC>当前无词条</color>"
                        : $"当前 <color=#9CE6FF>{cur}</color>")
                     + $"　费用 <color=#FFB86A>灵石 x{cost}</color>（持有 {stone}）";
                btnLabel = canDo ? "洗练" : "灵石不足";
            }

            var infoText = MakeText(row.transform, "Info", info, 14, TextMain);
            infoText.alignment = TextAnchor.MiddleLeft;
            var irt = infoText.rectTransform;
            irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(0.72f, 1f);
            irt.offsetMin = new Vector2(16f, 6f); irt.offsetMax = new Vector2(0f, -6f);

            var btnGO = new GameObject("PolishBtn", typeof(RectTransform));
            btnGO.transform.SetParent(row.transform, false);
            var brt = (RectTransform)btnGO.transform;
            brt.anchorMin = new Vector2(0.74f, 0.5f); brt.anchorMax = new Vector2(0.98f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.offsetMin = new Vector2(0f, -26f); brt.offsetMax = new Vector2(0f, 26f);
            var bimg = btnGO.AddComponent<Image>();
            bimg.color = canDo ? XiuXian.Core.UITheme.C("pal.panel_teal") : XiuXian.Core.UITheme.C("pal.panel_warm");
            var btn = btnGO.AddComponent<Button>();
            btn.targetGraphic = bimg;
            btn.interactable = canDo;
            btn.onClick.AddListener(() => PolishWeapon());
            var bt = MakeText(btnGO.transform, "L", btnLabel, 16, canDo ? COk : CFail);
            bt.rectTransform.anchorMin = Vector2.zero; bt.rectTransform.anchorMax = Vector2.one;
            bt.rectTransform.offsetMin = bt.rectTransform.offsetMax = Vector2.zero;

            panelRows.Add(row);
            y -= 112f;
        }

        public void Craft(string recipeId)
        {            CraftRecipe r = Find(recipeId);            if (r == null) return;
            if (!nearestStation.HasValue || nearestStation.Value != r.station) { Notify("请走到对应工作台"); return; }
            if (!CanAfford(r)) { Notify("材料不足：" + r.MaterialsText()); return; }

            // 扣材料
            foreach (var m in r.materials)
            {
                if (m == null) continue;
                var it = FindItem(m.itemName);
                if (it != null) inventory.RemoveItem(it, Mathf.Max(1, m.count));
            }

            bool success = Random.value < r.successChance;
            if (success)
            {
                var result = FindItem(r.resultItemName);
                int amount = r.resultCount;
                bool quality = Random.value < 0.2f;   // 品质浮动：20% 额外 +1
                if (quality) amount += 1;
                if (result != null)
                {
                    int leftover = inventory.AddItem(result, amount);
                    int real = amount - leftover;
                    if (real > 0)
                        Notify("炼制成功！获得 " + result.itemName + " x" + real + (quality ? "（品质上乘 +1）" : ""), true);
                    else Notify("炼制成功，但背包已满，产物掉落在地……", true);
                }
                else Notify("产物配置异常：" + r.resultItemName);
            }
            else
            {
                // 失败返还一半灵石（仅当材料含灵石）
                int refund = r.SpiritStoneCost() / 2;
                var stone = FindItem("灵石");
                if (refund > 0 && stone != null) inventory.AddItem(stone, refund);
                Notify("炼制失败，药材损毁" + (refund > 0 ? "，返还灵石 x" + refund : ""));
            }

            stats?.OnStatsChanged?.Invoke();
            RefreshPanel();
        }

        CraftRecipe Find(string id)
        {
            foreach (var r in Recipes) if (r.recipeId == id) return r;
            return null;
        }

        ItemData FindItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return null;
            var gm = XiuXian.Core.GameManager.Instance;
            if (gm != null && gm.itemDatabase != null)
                foreach (var it in gm.itemDatabase)
                    if (it != null && it.itemName == itemName) return it;
            return null;
        }

        void Notify(string msg, bool good = false)
        {
            XiuXian.UI.UIManager.Instance?.ShowNotification(msg);
            Debug.Log((good ? "[炼制] " : "[炼制·失败] ") + msg);
        }

        // ================= UI（纯色 + 文字）=================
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
            return t;
        }

        void BuildUI()
        {
            var canvas = FindObjectOfType<Canvas>();
            if (canvas == null) return;
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            panel = new GameObject("CraftPanel", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(720f, 540f);
            panel.AddComponent<Image>().color = PanelBg;

            panelTitle = MakeText(panel.transform, "Title", "炼制", 22, Gold);
            var trt = panelTitle.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -44f); trt.offsetMax = Vector2.zero;

            var rows = new GameObject("Rows", typeof(RectTransform));
            rows.transform.SetParent(panel.transform, false);
            var rr = (RectTransform)rows.transform;
            rr.anchorMin = new Vector2(0f, 0f); rr.anchorMax = new Vector2(1f, 1f);
            rr.offsetMin = new Vector2(20f, 16f); rr.offsetMax = new Vector2(-20f, -52f);
            panelRowParent = rows.transform;

            var close = MakeText(panel.transform, "Close", "关闭 (T)", 15, TextMain);
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => ClosePanel());
            close.alignment = TextAnchor.MiddleRight;
            var crt = close.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-14f, -12f);
            crt.sizeDelta = new Vector2(120f, 30f);

            panel.SetActive(false);
        }

        void OpenStation(CraftStation s)
        {
            EnsurePlayer();
            if (panel == null) return;
            panel.SetActive(true);
            panelTitle.text = (s == CraftStation.Furnace ? "丹炉 · 炼丹" : "器台 · 炼器") + "（T 关闭）";
            RefreshPanel();
        }

        void ClosePanel()
        {
            if (panel != null) panel.SetActive(false);
        }

        void RefreshPanel()
        {
            if (panel == null || !nearestStation.HasValue) return;
            for (int i = panelRows.Count - 1; i >= 0; i--)
                if (panelRows[i] != null) Destroy(panelRows[i]);
            panelRows.Clear();

            float y = -8f;

            // 器台顶部：灵石强化当前武器 / 词条洗练
            if (nearestStation.Value == CraftStation.Forge)
            {
                DrawEnhanceRow(ref y);
                DrawPolishRow(ref y);
            }

            foreach (var r in Recipes)
            {
                if (r.station != nearestStation.Value) continue;

                var row = new GameObject("Row_" + r.recipeId, typeof(RectTransform));
                row.transform.SetParent(panelRowParent, false);
                var rt = (RectTransform)row.transform;
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, y);
                rt.sizeDelta = new Vector2(0f, 92f);
                row.AddComponent<Image>().color = RowBg;

                var info = MakeText(row.transform, "Info", BuildRowText(r), 14, TextMain);
                info.alignment = TextAnchor.MiddleLeft;
                var irt = info.rectTransform;
                irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(0.72f, 1f);
                irt.offsetMin = new Vector2(16f, 6f); irt.offsetMax = new Vector2(0f, -6f);

                bool afford = CanAfford(r);
                var btnGO = new GameObject("CraftBtn", typeof(RectTransform));
                btnGO.transform.SetParent(row.transform, false);
                var brt = (RectTransform)btnGO.transform;
                brt.anchorMin = new Vector2(0.74f, 0.5f); brt.anchorMax = new Vector2(0.98f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.offsetMin = new Vector2(0f, -22f); brt.offsetMax = new Vector2(0f, 22f);
                var bimg = btnGO.AddComponent<Image>();
                bimg.color = afford ? XiuXian.Core.UITheme.C("ui.c228") : XiuXian.Core.UITheme.C("pal.panel_warm");
                var btn = btnGO.AddComponent<Button>();
                btn.targetGraphic = bimg;
                btn.interactable = afford;
                var bt = MakeText(btnGO.transform, "L", afford ? "炼制" : "材料不足", 15, afford ? COk : CFail);
                bt.rectTransform.anchorMin = Vector2.zero; bt.rectTransform.anchorMax = Vector2.one;
                bt.rectTransform.offsetMin = bt.rectTransform.offsetMax = Vector2.zero;
                string id = r.recipeId;
                btn.onClick.AddListener(() => Craft(id));

                panelRows.Add(row);
                y -= 100f;
            }
        }

        string BuildRowText(CraftRecipe r)
        {
            var result = FindItem(r.resultItemName);
            string resName = result != null ? result.itemName : r.resultItemName;
            return "<color=#FFDF9A>" + r.title + "</color>\n"
                 + "材料 " + r.MaterialsText() + "\n"
                 + "产物 <color=#8CE6F0>" + resName + " x" + r.resultCount + "</color>　成功率 "
                 + (r.successChance * 100f).ToString("F0") + "%";
        }

        /// <summary>器台面板顶部的强化行：显示当前武器、下一级费用/成功率，强化按钮。</summary>
        void DrawEnhanceRow(ref float y)
        {
            var weapon = inventory != null ? inventory.GetEquipped(EquipmentSlot.Weapon) : null;
            int lv = weapon != null ? inventory.GetEnhanceLevel(EquipmentSlot.Weapon) : 0;

            var row = new GameObject("Row_Enhance", typeof(RectTransform));
            row.transform.SetParent(panelRowParent, false);
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, 104f);
            row.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c219");

            string info;
            bool canDo;
            string btnLabel;
            if (weapon == null)
            {
                info = "<color=#FFDF9A>灵石强化 · 武器</color>\n<color=#FF9A9A>未装备武器，请先在背包穿戴一把武器。</color>";
                canDo = false; btnLabel = "无武器";
            }
            else if (lv >= MaxEnhance)
            {
                info = $"<color=#FFDF9A>灵石强化 · 武器</color>\n<color=#FFD24A>{weapon.equipmentName} +{lv}</color>　<color=#7FE57F>已至圆满 +{MaxEnhance}</color>";
                canDo = false; btnLabel = "已圆满";
            }
            else
            {
                int cost = EnhanceCost(lv);
                float chance = EnhanceChance(lv);
                long stone = stats != null ? stats.profile.spiritStones : 0;
                canDo = stone >= cost;
                info = $"<color=#FFDF9A>灵石强化 · 武器</color>\n"
                     + $"当前 <color=#8CE6F0>{weapon.equipmentName} +{lv}</color>　下一级 +{lv + 1}\n"
                     + $"费用 <color=#FFB86A>灵石 x{cost}</color>（持有 {stone}）　成功率 {(chance * 100f):F0}%"
                     + (lv >= 7 ? "　<color=#FF8A8A>高等级失败会掉级</color>" : "");
                btnLabel = canDo ? $"强化 +{lv + 1}" : "灵石不足";
            }

            var infoText = MakeText(row.transform, "Info", info, 14, TextMain);
            infoText.alignment = TextAnchor.MiddleLeft;
            var irt = infoText.rectTransform;
            irt.anchorMin = new Vector2(0f, 0f); irt.anchorMax = new Vector2(0.72f, 1f);
            irt.offsetMin = new Vector2(16f, 6f); irt.offsetMax = new Vector2(0f, -6f);

            var btnGO = new GameObject("EnhanceBtn", typeof(RectTransform));
            btnGO.transform.SetParent(row.transform, false);
            var brt = (RectTransform)btnGO.transform;
            brt.anchorMin = new Vector2(0.74f, 0.5f); brt.anchorMax = new Vector2(0.98f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.offsetMin = new Vector2(0f, -26f); brt.offsetMax = new Vector2(0f, 26f);
            var bimg = btnGO.AddComponent<Image>();
            bimg.color = canDo ? XiuXian.Core.UITheme.C("ui.c220") : XiuXian.Core.UITheme.C("pal.panel_warm");
            var btn = btnGO.AddComponent<Button>();
            btn.targetGraphic = bimg;
            btn.interactable = canDo;
            var bt = MakeText(btnGO.transform, "L", btnLabel, 15, canDo ? XiuXian.Core.UITheme.C("ui.c031") : CFail);
            bt.rectTransform.anchorMin = Vector2.zero; bt.rectTransform.anchorMax = Vector2.one;
            bt.rectTransform.offsetMin = bt.rectTransform.offsetMax = Vector2.zero;
            btn.onClick.AddListener(() => EnhanceWeapon());

            panelRows.Add(row);
            y -= 112f;
        }
    }
}
