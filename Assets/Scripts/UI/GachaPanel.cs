using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;
using XiuXian.Data;

namespace XiuXian.UI
{
    /// <summary>
    /// 仙缘阁抽奖面板：单抽 / 十连 / 保底进度 / 奖池概率 / 结果列表。
    /// 价格与保底全部读 抽奖配置_GachaConfig.csv，概率由 抽奖池_GachaPool.csv 现场汇总。
    /// </summary>
    public class GachaPanel : MonoBehaviour
    {
        static GachaPanel inst;
        public static GachaPanel Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("GachaPanel");
                    inst = go.AddComponent<GachaPanel>();
                }
                return inst;
            }
        }

        GameObject panel;
        Text statsText;
        Text pityText;
        Text oddsHeader;
        Text[] oddsCells = new Text[6];
        Text resultText;
        Text singleLabel;
        Text tenLabel;
        Text poolLabel;
        string poolId = XiuXian.Gacha.GachaSystem.DefaultPool;
        bool visible;
        float timer;

        List<XiuXian.Gacha.GachaSystem.Result> last = new List<XiuXian.Gacha.GachaSystem.Result>();

        // ---- 抽卡演出 ----
        GameObject cardGroup;
        Image cardBg, cardFrame, cardGlow, cardIcon;
        Text cardName, cardRarity, cardTag, cardHint;
        int shownCount;
        bool revealing, revealFast;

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

        /// <summary>切换奖池（常驻 wanbao / 限定 xianqi），供外部与 GM 调用。</summary>
        public void SetPool(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (id == poolId) return;
            poolId = id;
            last.Clear();
            if (visible) Refresh();
        }

        Canvas ownCanvas;

        Canvas FindScreenCanvas()
        {
            if (ownCanvas != null) return ownCanvas;
            var cgo = new GameObject("GachaCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            ownCanvas = cgo.GetComponent<Canvas>();
            ownCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ownCanvas.sortingOrder = 200;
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

            var t = MakeText(go.transform, "Label", label, 19, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return t;
        }

        void Build()
        {
            var canvas = FindScreenCanvas();
            if (canvas == null) { Debug.LogWarning("[仙缘阁] 找不到 Canvas"); return; }

            panel = new GameObject("GachaPanelUI", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(900f, 620f);
            rt.anchoredPosition = Vector2.zero;
            var canvasRect = canvas.GetComponent<RectTransform>().rect;
            float fit = Mathf.Min(1f, canvasRect.width * 0.94f / 900f, canvasRect.height * 0.94f / 620f);
            panel.transform.localScale = new Vector3(fit, fit, 1f);
            var bg = panel.AddComponent<Image>();
            var bgc = UITheme.C("ui.c200");
            bgc.a = 1f;
            bg.color = bgc;

            var title = MakeText(panel.transform, "Title", "仙 缘 阁", 30, UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -52f); trt.offsetMax = Vector2.zero;

            var sub = MakeText(panel.transform, "Sub", "一签结一缘 · 万宝归缘人", 15, UITheme.C("ui.c051"), TextAnchor.MiddleCenter);
            var srt = sub.rectTransform;
            srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(1f, 1f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.offsetMin = new Vector2(0f, -84f); srt.offsetMax = new Vector2(0f, -54f);

            statsText = MakeText(panel.transform, "Stats", "", 17, UITheme.C("ui.c050"), TextAnchor.UpperLeft);
            var s = statsText.rectTransform;
            s.anchorMin = new Vector2(0f, 0f); s.anchorMax = new Vector2(1f, 1f);
            s.offsetMin = new Vector2(28f, 336f); s.offsetMax = new Vector2(-536f, -96f);
            statsText.lineSpacing = 1.1f;

            pityText = MakeText(panel.transform, "Pity", "", 16, UITheme.C("ui.c051"), TextAnchor.UpperLeft);
            var p = pityText.rectTransform;
            p.anchorMin = new Vector2(0f, 0f); p.anchorMax = new Vector2(1f, 1f);
            p.offsetMin = new Vector2(28f, 248f); p.offsetMax = new Vector2(-536f, -286f);
            pityText.lineSpacing = 1.2f;

            BuildOddsBox(panel.transform);

            resultText = MakeText(panel.transform, "Result", "尚缘未开。\n按下方「单抽」或「十连」开始。", 16, UITheme.C("ui.c050"), TextAnchor.UpperLeft);            var r = resultText.rectTransform;
            r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(1f, 1f);
            r.offsetMin = new Vector2(392f, 100f); r.offsetMax = new Vector2(-24f, -100f);
            resultText.horizontalOverflow = HorizontalWrapMode.Wrap;
            resultText.verticalOverflow = VerticalWrapMode.Overflow;
            resultText.lineSpacing = 1.25f;

            singleLabel = MakeButton(panel.transform, "单抽", new Vector2(26f, -474f), new Vector2(160f, 50f), () => DoPull(1));
            singleLabel.fontSize = 16;
            tenLabel = MakeButton(panel.transform, "十连", new Vector2(198f, -474f), new Vector2(160f, 50f), () => DoPull(10));
            tenLabel.fontSize = 16;
            MakeButton(panel.transform, "碎片兑换 ▸", new Vector2(370f, -474f), new Vector2(160f, 50f), OpenExchange);
            MakeButton(panel.transform, "充值档位 ▸", new Vector2(542f, -474f), new Vector2(160f, 50f), OpenCharge);
            MakeButton(panel.transform, "关闭 Esc", new Vector2(714f, -474f), new Vector2(160f, 50f), Hide);

            poolLabel = MakeButton(panel.transform, "奖池：常驻", new Vector2(26f, -532f), new Vector2(230f, 44f), TogglePool);
            MakeButton(panel.transform, "仙缘等级 ▸", new Vector2(270f, -532f), new Vector2(230f, 44f), OpenVip);

            BuildCard(panel.transform);
        }

        /// <summary>演出用的单张「翻牌」：品级底色 + 背后光柱 + 点一下立即展开。</summary>
        void BuildCard(Transform parent)
        {
            cardGroup = new GameObject("CardGroup", typeof(RectTransform));
            cardGroup.transform.SetParent(parent, false);
            var rt = cardGroup.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(634f, -150f);
            rt.sizeDelta = new Vector2(300f, 190f);

            // 光柱在卡面之后：抽出瞬间闪一下、放大淡出
            var glowGo = new GameObject("Glow", typeof(RectTransform));
            glowGo.transform.SetParent(cardGroup.transform, false);
            cardGlow = glowGo.AddComponent<Image>();
            cardGlow.raycastTarget = false;
            var grt = cardGlow.rectTransform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.pivot = new Vector2(0.5f, 0.5f);
            grt.anchoredPosition = new Vector2(0f, 0f);
            grt.sizeDelta = new Vector2(316f, 206f);
            cardGlow.color = new Color(1f, 1f, 1f, 0f);

            // 品级描边 + 卡面
            var frameGo = new GameObject("Frame", typeof(RectTransform));
            frameGo.transform.SetParent(cardGroup.transform, false);
            cardFrame = frameGo.AddComponent<Image>();
            cardFrame.raycastTarget = false;
            var frt = cardFrame.rectTransform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(-3f, -3f); frt.offsetMax = new Vector2(3f, 3f);
            cardFrame.color = UITheme.C("pal.gold_soft");

            var bgGo = new GameObject("Face", typeof(RectTransform));
            bgGo.transform.SetParent(cardGroup.transform, false);
            cardBg = bgGo.AddComponent<Image>();
            var brt = cardBg.rectTransform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            cardBg.color = UITheme.C("ui.c200");

            var btn = cardGroup.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = cardBg;
            btn.onClick.AddListener(() => { if (revealing) revealFast = true; });

            // 物品配图：有图才显示，没图自动让位（布局按 78 见方）
            var iconGo = new GameObject("ItemIcon", typeof(RectTransform));
            iconGo.transform.SetParent(cardGroup.transform, false);
            cardIcon = iconGo.AddComponent<Image>();
            cardIcon.raycastTarget = false;
            cardIcon.preserveAspect = true;
            var irt = cardIcon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = new Vector2(0f, 26f);
            irt.sizeDelta = new Vector2(78f, 78f);
            cardIcon.enabled = false;

            cardTag = MakeText(cardGroup.transform, "Tag", "", 13, new Color(1f, 1f, 1f, 0.62f), TextAnchor.UpperCenter);
            var trt2 = cardTag.rectTransform;
            trt2.anchorMin = new Vector2(0f, 1f); trt2.anchorMax = new Vector2(1f, 1f);
            trt2.pivot = new Vector2(0.5f, 1f);
            trt2.offsetMin = new Vector2(0f, -26f); trt2.offsetMax = Vector2.zero;

            cardName = MakeText(cardGroup.transform, "Name", "", 22, Color.white, TextAnchor.MiddleCenter);
            var nrt = cardName.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f);
            nrt.pivot = new Vector2(0.5f, 0.5f);
            nrt.anchoredPosition = new Vector2(0f, -40f);
            nrt.sizeDelta = new Vector2(280f, 32f);

            cardRarity = MakeText(cardGroup.transform, "Rarity", "", 12, Color.white, TextAnchor.MiddleCenter);
            var rrt = cardRarity.rectTransform;
            rrt.anchorMin = new Vector2(0f, 0f); rrt.anchorMax = new Vector2(1f, 0f);
            rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.offsetMin = new Vector2(2f, 18f); rrt.offsetMax = new Vector2(-2f, 42f);

            cardHint = MakeText(cardGroup.transform, "Hint", "点卡面立即展开", 10, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerCenter);
            var hrt = cardHint.rectTransform;
            hrt.anchorMin = new Vector2(0f, 0f); hrt.anchorMax = new Vector2(1f, 0f);
            hrt.pivot = new Vector2(0.5f, 0f);
            hrt.offsetMin = new Vector2(0f, 2f); hrt.offsetMax = new Vector2(0f, 16f);

            cardGroup.SetActive(false);
        }

        static Color RarityColor(string rarity)
        {
            Color c;
            ColorUtility.TryParseHtmlString(RarityHex(rarity), out c);
            return c;
        }

        static int RarityRank(string rarity)
        {
            switch (rarity)
            {
                case "Mythic": return 6;
                case "Legendary": return 5;
                case "Epic": return 4;
                case "Rare": return 3;
                case "Uncommon": return 2;
                default: return 1;
            }
        }

        void PlayGachaSound(string rarity)
        {
            int rank = RarityRank(rarity);
            XiuXian.Core.AudioSystem.Play(rank >= 6 ? "gacha_mythic" : rank >= 5 ? "gacha_legend" : rank >= 3 ? "gacha_rare" : "gacha_card");
        }

        void ApplyCard(XiuXian.Gacha.GachaSystem.Result it, int index)
        {
            var c = RarityColor(it.rarity);
            cardFrame.color = c;
            cardBg.color = new Color(c.r * 0.28f, c.g * 0.28f, c.b * 0.28f, 0.98f);
            cardName.color = c;
            cardTag.text = $"第 {index + 1} 张";
            cardName.text = it.name;

            var icon = ItemIcons.Get(it.itemId);
            if (cardIcon != null)
            {
                cardIcon.sprite = icon;
                cardIcon.enabled = icon != null;
            }
            if (cardName != null)
                cardName.rectTransform.anchoredPosition = new Vector2(0f, icon != null ? -40f : 12f);

            string tail = it.toBag
                ? (it.isNew ? "新获得 → 已入背包" : "重复 → 已入背包 +1")
                : $"背包已满 → 器魂 +{it.fragments}";
            string pity = it.pityHardHit ? "　【硬保底】" : it.pitySoftHit ? "　【软保底】" : "";
            cardRarity.text = $"{RarityLabel(it.rarity)}　{tail}{pity}";
            cardRarity.color = new Color(1f, 1f, 1f, 0.86f);
            PlayGachaSound(it.rarity);
        }

        System.Collections.IEnumerator RevealAll()
        {
            revealing = true;
            revealFast = false;
            shownCount = 0;
            if (resultText != null) resultText.enabled = false;
            if (cardGroup != null) cardGroup.SetActive(true);

            float interval = Mathf.Max(0.02f, GachaConfig.Value("reveal_interval", 0.26f));
            float bigInterval = Mathf.Max(interval, GachaConfig.Value("reveal_interval_big", 0.62f));
            float mythicInterval = Mathf.Max(bigInterval, GachaConfig.Value("reveal_interval_mythic", 0.95f));

            for (int i = 0; i < last.Count; i++)
            {
                var it = last[i];
                shownCount = i + 1;
                ApplyCard(it, i);
                cardGroup.transform.localScale = new Vector3(0.82f, 0.82f, 1f);

                float t = 0f;
                while (t < 0.12f && !revealFast)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.SmoothStep(0.82f, 1f, t / 0.12f);
                    cardGroup.transform.localScale = new Vector3(k, k, 1f);
                    yield return null;
                }
                cardGroup.transform.localScale = Vector3.one;

                int rank = RarityRank(it.rarity);
                float glowDur = rank >= 6 ? 0.55f : rank >= 5 ? 0.4f : 0.22f;
                t = 0f;
                while (t < glowDur && !revealFast)
                {
                    t += Time.unscaledDeltaTime;
                    float k = 1f - Mathf.Clamp01(t / glowDur);
                    var gc = RarityColor(it.rarity);
                    gc.a = 0.42f * k;
                    cardGlow.color = gc;
                    cardGlow.rectTransform.sizeDelta = new Vector2(316f + (1f - k) * 60f, 206f + (1f - k) * 46f);
                    yield return null;
                }
                cardGlow.color = new Color(1f, 1f, 1f, 0f);

                float wait = rank >= 6 ? mythicInterval : rank >= 4 ? bigInterval : interval;
                t = 0f;
                while (t < wait && !revealFast)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (revealFast) { shownCount = last.Count; break; }
            }

            if (cardGroup != null) cardGroup.SetActive(false);
            if (resultText != null) resultText.enabled = true;
            revealing = false;
            revealFast = false;
            Refresh();
        }

        void TogglePool()
        {
            if (poolId == XiuXian.Gacha.GachaSystem.DefaultPool)
            {
                var open = ActivityTable.OpenFor("xianqi");
                if (open == null)
                {
                    var next = ActivityTable.NextFor("xianqi");
                    string msg = next != null
                        ? $"限定池未开启：下一期「{next.name}」{next.start} 开放"
                        : "限定池当前没有排期，请检查 抽奖活动_Activity.csv";
                    if (UIManager.Instance != null) UIManager.Instance.ShowNotification(msg);
                    return;
                }
                poolId = "xianqi";
            }
            else poolId = XiuXian.Gacha.GachaSystem.DefaultPool;
            last.Clear();
            Refresh();
        }

        void OpenExchange()
        {
            Hide();
            ExchangePanel.Instance.Show();
        }

        void OpenCharge()
        {
            Hide();
            ShopTierPanel.Instance.Show();
        }

        void OpenVip()
        {
            Hide();
            VipPanel.Instance.Show();
        }

        public void DoPull(int count)
        {
            if (revealing) return;
            var results = XiuXian.Gacha.GachaSystem.Pull(count, poolId);
            if (results == null)
            {
                if (UIManager.Instance != null)
                {
                    if (!string.IsNullOrEmpty(XiuXian.Gacha.GachaSystem.LastError))
                    {
                        UIManager.Instance.ShowNotification(XiuXian.Gacha.GachaSystem.LastError);
                        return;
                    }
                    int cost = count == 1 ? XiuXian.Gacha.GachaSystem.SingleCostFor(poolId) : XiuXian.Gacha.GachaSystem.TenCostFor(poolId);
                    UIManager.Instance.ShowNotification(count == 1
                        ? $"缘签与灵玉都不够：单抽需 {cost} 灵玉或 1 缘签"
                        : $"灵玉不足：十连需 {cost} 灵玉");
                }
                return;
            }

            last = results;
            XiuXian.Core.AudioSystem.Play("gacha_open");
            StopAllCoroutines();
            StartCoroutine(RevealAll());
        }

        static string RarityLabel(string rarity)
        {
            switch (rarity)
            {
                case "Mythic": return "仙器·金";
                case "Legendary": return "极品·橙";
                case "Epic": return "珍品·紫";
                case "Rare": return "精品·蓝";
                case "Uncommon": return "良品·绿";
                default: return "凡品·白";
            }
        }

        static string RarityHex(string rarity)
        {
            switch (rarity)
            {
                case "Mythic": return "#FFE066";
                case "Legendary": return "#FF9A3C";
                case "Epic": return "#C08CFF";
                case "Rare": return "#5AA8FF";
                case "Uncommon": return "#6EE87A";
                default: return "#C8CFDA";
            }
        }

        int CollectedCount()
        {
            var gm = GameManager.Instance;
            return gm != null && gm.gacha != null ? gm.gacha.collection.Count : 0;
        }

        /// <summary>概率小卡：2 行 × 3 列固定格子，避免长文本自动换行把字挤在一起。</summary>
        void BuildOddsBox(Transform parent)
        {
            var box = new GameObject("OddsBox", typeof(RectTransform));
            box.transform.SetParent(parent, false);
            var rt = box.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(26f, -376f);
            rt.sizeDelta = new Vector2(336f, 92f);

            var bg = box.AddComponent<Image>();
            var bgc = UITheme.C("ui.c200");
            bgc.a = 0.55f;
            bg.color = bgc;

            oddsHeader = MakeText(box.transform, "Head", "奖池概率", 12, UITheme.C("ui.c051"), TextAnchor.MiddleLeft);
            var h = oddsHeader.rectTransform;
            h.anchorMin = new Vector2(0f, 1f); h.anchorMax = new Vector2(1f, 1f);
            h.pivot = new Vector2(0.5f, 1f);
            h.offsetMin = new Vector2(10f, -22f); h.offsetMax = new Vector2(-8f, -2f);

            string[] order = { "Mythic", "Legendary", "Epic", "Rare", "Uncommon", "Common" };
            for (int i = 0; i < 6; i++)
            {
                var cell = MakeText(box.transform, "Cell" + i, "", 13, UITheme.C("ui.c050"), TextAnchor.MiddleLeft);
                var crt = cell.rectTransform;
                crt.anchorMin = crt.anchorMax = new Vector2(0f, 1f);
                crt.pivot = new Vector2(0f, 1f);
                crt.anchoredPosition = new Vector2(12f + (i % 3) * 108f, -24f - (i / 3) * 28f);
                crt.sizeDelta = new Vector2(104f, 24f);
                cell.text = "";
                oddsCells[i] = cell;
            }
        }

        static string RarityShort(string rarity)
        {
            switch (rarity)
            {
                case "Mythic": return "仙器";
                case "Legendary": return "极品";
                case "Epic": return "珍品";
                case "Rare": return "精品";
                case "Uncommon": return "良品";
                default: return "凡品";
            }
        }

        static string IncomeSourceLines()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<color=#9FB6D8>──── 缘签·灵玉产出 ────</color>");
            foreach (var row in GachaIncomeTable.All)
            {
                string unit = row.currency == "TICKET" ? "缘签" : row.currency == "JADE" ? "灵玉" : row.currency;
                string cyc = row.cycle == "day" ? "每日" : row.cycle == "week" ? "每周" : row.cycle == "month" ? "每月" : "一次性";
                string cap = row.cap > 0 ? $"　{cyc}上限 {row.cap} 次" : $"　{cyc}";
                sb.AppendLine($"· {row.desc}  <color=#7CE0FF>+{row.amount}{unit}</color>{cap}");
            }
            return sb.ToString();
        }

        void Refresh()
        {            if (statsText == null) return;

            var gm = GameManager.Instance;
            var player = gm != null ? gm.GetPlayer() : null;
            var stats = player != null ? player.GetComponent<XiuXian.Character.CharacterStats>() : null;
            long jade = stats != null ? stats.profile.jade : 0;
            int tickets = gm != null && gm.gacha != null ? gm.gacha.tickets : 0;
            int frags = gm != null && gm.gacha != null ? gm.gacha.fragments : 0;
            long total = gm != null && gm.gacha != null ? gm.gacha.totalPulls : 0;

            var sb = new StringBuilder();
            sb.AppendLine($"<color=#FFE066>灵玉</color>   {jade}");
            sb.AppendLine($"<color=#7CE0FF>缘签</color>   {tickets}");
            sb.AppendLine($"<color=#C08CFF>器魂</color>   {frags}");
            sb.AppendLine($"<color=#9FB6D8>累计抽数</color>   {total} 抽");
            sb.AppendLine($"<color=#9FB6D8>已收集</color>   {CollectedCount()} / {XiuXian.Core.GachaPoolTable.Count} 件");
            sb.AppendLine($"<color=#9FB6D8>仙缘等级</color>   {XiuXian.Vip.VipSystem.Level} 级 · {XiuXian.Vip.VipSystem.Row?.title}");
            if (poolId == XiuXian.Gacha.GachaSystem.DefaultPool)
                sb.AppendLine("<color=#9FB6D8>当前奖池</color>   <color=#C8CFDA>常驻·万宝</color>");
            else
            {
                var act = ActivityTable.OpenFor(poolId);
                sb.AppendLine(act != null
                    ? $"<color=#FF9A3C>当前奖池</color>   限定·请神（剩 {ActivityTable.DaysLeft(act)} 天）"
                    : "<color=#8A93A6>当前奖池</color>   限定（已关闭）");

                // 限定池收集进度：这批限定件已得几件、还能出几件
                var lp = GachaPoolTable.Pool(poolId);
                int have = 0;
                foreach (var row in lp)
                    if (gm != null && gm.gacha != null && gm.gacha.collection.Contains(row.itemId)) have++;
                sb.AppendLine($"<color=#9FB6D8>限定收集</color>   {have}/{lp.Count} · 可出 <color=#FFE066>{XiuXian.Gacha.GachaSystem.AvailableCount(poolId)}</color> 件");
            }
            statsText.text = sb.ToString();

            var pb = new StringBuilder();
            pb.AppendLine($"<color=#9FB6D8>精品保底</color> {XiuXian.Gacha.GachaSystem.PitySoftLeftFor(poolId)}/{XiuXian.Gacha.GachaSystem.SoftPity}（满 {XiuXian.Gacha.GachaSystem.SoftPity} 必出精品+）");
            pb.AppendLine($"<color=#FF9A3C>极品保底</color> {XiuXian.Gacha.GachaSystem.PityHardLeftFor(poolId)}/{XiuXian.Gacha.GachaSystem.HardPity}（满 {XiuXian.Gacha.GachaSystem.HardPity} 必出极品+）");
            if (poolId != XiuXian.Gacha.GachaSystem.DefaultPool)
            {
                var pp = XiuXian.Gacha.GachaSystem.Pity(poolId);
                pb.AppendLine($"<color=#9FB6D8>保底规则</color>   {(XiuXian.Gacha.GachaSystem.PityCarry(poolId) ? "跨期继承" : "换期清零")}（本期 {pp.activityId}）");
            }
            pityText.text = pb.ToString();

            // 概率一览：按品级汇总权重
            var pool = XiuXian.Core.GachaPoolTable.Pool(poolId);
            var byRarity = new Dictionary<string, float>();
            float all = 0f;
            foreach (var row in pool)
            {
                if (row.weight <= 0f) continue;
                float cur;
                byRarity.TryGetValue(row.rarity, out cur);
                byRarity[row.rarity] = cur + row.weight;
                all += row.weight;
            }
            string[] order = { "Mythic", "Legendary", "Epic", "Rare", "Uncommon", "Common" };
            for (int i = 0; i < 6; i++)
            {
                if (oddsCells[i] == null) continue;
                string rar = order[i];
                float pct = all > 0f && byRarity.ContainsKey(rar) ? byRarity[rar] / all * 100f : -1f;
                if (pct < 0f) { oddsCells[i].text = ""; continue; }
                oddsCells[i].text = $"<color={RarityHex(rar)}>{RarityShort(rar)}</color>  {pct:F2}%";
            }

            // 按钮文案
            int singleCost = XiuXian.Gacha.GachaSystem.SingleCostFor(poolId);
            int freeLeft = XiuXian.Vip.VipSystem.FreeDrawLeft;
            if (singleLabel != null)
                singleLabel.text = freeLeft > 0 ? $"单抽 免费(剩 {freeLeft})" : $"单抽 {singleCost} 灵玉";
            if (tenLabel != null)
            {
                bool limited = poolId != XiuXian.Gacha.GachaSystem.DefaultPool;
                tenLabel.text = limited
                    ? $"十连 {XiuXian.Gacha.GachaSystem.TenCostFor(poolId)} 灵玉"
                    : $"十连 {XiuXian.Gacha.GachaSystem.TenCost} 灵玉";
            }
            if (poolLabel != null)
            {
                bool limited = poolId != XiuXian.Gacha.GachaSystem.DefaultPool;
                poolLabel.text = limited ? "奖池：限定·请神 ▸" : "奖池：常驻·万宝 ▸";
                poolLabel.color = limited ? UITheme.C("pal.gold_light") : Color.white;
            }

            // 结果区（演出进行中不覆盖卡面）
            if (revealing) return;
            if (last == null || last.Count == 0)
            {
                string head = poolId == XiuXian.Gacha.GachaSystem.DefaultPool
                    ? "尚缘未开。\n按下方「单抽」或「十连」开始。"
                    : "限定池只出极品与仙器，每件限得一次。\n重复自动转器魂，可去「碎片兑换」换回。";
                resultText.text = head + "\n\n" + IncomeSourceLines();
                return;
            }
            var rb = new StringBuilder();
            string poolName = poolId == XiuXian.Gacha.GachaSystem.DefaultPool ? "常驻·万宝" : "限定·请神";
            rb.AppendLine($"<color=#9FB6D8>──── {poolName} 本次 {last.Count} 抽 ────</color>");
            for (int i = 0; i < last.Count; i++)
            {
                var it = last[i];
                string hex = RarityHex(it.rarity);
                string tail = it.toBag
                    ? (it.isNew ? "<color=#6EE87A>新获得 → 已入背包</color>" : "<color=#9FB6D8>重复 → 已入背包 +1</color>")
                    : $"<color=#8A93A6>背包已满 → 器魂+{it.fragments}</color>";
                string pity = it.pityHardHit ? " <color=#FF9A3C>【硬保底】</color>" : it.pitySoftHit ? " <color=#5AA8FF>【软保底】</color>" : "";
                rb.AppendLine($"{i + 1}. <color={hex}>{it.name}</color>  <color={hex}>{RarityLabel(it.rarity)}</color>  {tail}{pity}");
            }
            resultText.text = rb.ToString();
        }
    }
}
