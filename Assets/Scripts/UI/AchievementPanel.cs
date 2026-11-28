using System.Text;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.UI
{
    /// <summary>
    /// 成就 + 图鉴面板：按 N 开关，两个页签切换。数据全来自 CSV（成就表/图鉴表）。
    /// </summary>
    public class AchievementPanel : MonoBehaviour
    {
        static AchievementPanel inst;
        public static AchievementPanel Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("AchievementPanel");
                    inst = go.AddComponent<AchievementPanel>();
                }
                return inst;
            }
        }

        GameObject panel;
        Text titleText;
        Text bodyText;
        Text tabAchText;
        Text tabCodexText;
        bool visible;
        int tab;   // 0=成就 1=图鉴
        float refreshTimer;

        void Awake()
        {
            if (inst != null && inst != this) { Destroy(gameObject); return; }
            inst = this;
            Build();
            panel.SetActive(false);
        }

        void Update()
        {
            if (XiuXian.Core.KeyBindings.Down("PanelAchieve")) Toggle();
            if (!visible) return;

            refreshTimer += Time.deltaTime;
            if (refreshTimer >= 0.25f)
            {
                refreshTimer = 0f;
                Refresh();
            }
        }

        public void Toggle()
        {
            visible = !visible;
            if (panel != null) panel.SetActive(visible);
            if (visible) Refresh();
        }

        void Build()
        {
            var canvas = FindScreenCanvas();
            if (canvas == null) return;

            panel = new GameObject("AchievementPanelUI", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(760f, 540f);
            rt.anchoredPosition = Vector2.zero;
            panel.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c200");

            titleText = MakeText(panel.transform, "Title", "修 行 录", 28, XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -56f); trt.offsetMax = Vector2.zero;

            // 页签按钮
            MakeTab("成就", new Vector2(-90f, -90f), 0);
            MakeTab("图鉴", new Vector2(90f, -90f), 1);

            bodyText = MakeText(panel.transform, "Body", "", 16, XiuXian.Core.UITheme.C("ui.c050"), TextAnchor.UpperLeft);
            var brt = bodyText.rectTransform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(24f, 52f); brt.offsetMax = new Vector2(-24f, -120f);
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;

            var tip = MakeText(panel.transform, "Tip", "N 关闭", 14, XiuXian.Core.UITheme.C("ui.c051"), TextAnchor.MiddleRight);
            var crt = tip.rectTransform;
            crt.anchorMin = new Vector2(0f, 0f); crt.anchorMax = new Vector2(1f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.offsetMin = new Vector2(10f, 10f); crt.offsetMax = new Vector2(-20f, 34f);
        }

        void MakeTab(string label, Vector2 pos, int index)
        {
            var go = new GameObject("Tab_" + label, typeof(RectTransform));
            go.transform.SetParent(panel.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(150f, 38f);
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("pal.btn_bg");
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                tab = index;
                Refresh();
            });

            var t = MakeText(go.transform, "Label", label, 20, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            if (index == 0) tabAchText = t; else tabCodexText = t;
        }

        void Refresh()
        {
            var sys = AchievementSystem.Instance;
            if (sys == null || bodyText == null) return;

            // 页签高亮
            if (tabAchText != null) tabAchText.color = tab == 0 ? XiuXian.Core.UITheme.C("pal.gold_soft") : XiuXian.Core.UITheme.C("pal.text_lav");
            if (tabCodexText != null) tabCodexText.color = tab == 1 ? XiuXian.Core.UITheme.C("pal.gold_soft") : XiuXian.Core.UITheme.C("pal.text_lav");

            var sb = new StringBuilder();

            if (tab == 0)
            {
                titleText.text = $"成 就   {sys.UnlockedCount}/{CodexTable.AllAchievements.Count}";
                sb.AppendLine("<color=#9FB6D8>已完成成就自动发放灵石与修为奖励，做的越多赚的越多。</color>");
                sb.AppendLine();

                foreach (var r in CodexTable.AllAchievements)
                {
                    bool done = sys.IsUnlocked(r.id);
                    long cur = sys.ProgressOf(r);
                    string mark = done ? "<color=#6EE87A>✔</color>" : "<color=#7C879B>□</color>";
                    string nameTxt = done ? $"<color=#FFD98A>{r.name}</color>" : $"<color=#E4E9F5>{r.name}</color>";
                    sb.AppendLine($"{mark} {nameTxt}   {Mathf.Min(cur, r.targetValue)}/{r.targetValue}   " +
                                  $"<color=#9FB6D8>+{r.rewardStones}灵石 +{r.rewardCultivation}修为</color>");
                    sb.AppendLine($"     <color=#7C879B>{r.desc}</color>");
                }
            }
            else
            {
                int total = CodexTable.AllCodex.Count;
                titleText.text = $"图 鉴   {sys.DiscoveredCount}/{total}";
                sb.AppendLine($"<color=#9FB6D8>击败怪物 / 获得物品会自动点亮，未点亮的只显示问号。集齐某类/区域给永久属性加成（见下方）。</color>");
                sb.AppendLine();

                for (int i = 0; i < CodexTable.AllCodex.Count; i++)
                {
                    var row = CodexTable.AllCodex[i];
                    bool got = sys.IsDiscovered(row.id);
                    if (got)
                    {
                        string extra = row.category == "怪物"
                            ? $"Lv{row.level}  {row.element}  HP{Mathf.RoundToInt(row.hp)}  攻{Mathf.RoundToInt(row.atk)}  防{Mathf.RoundToInt(row.def)}"
                            : row.desc;
                        sb.AppendLine($"<color=#7CE0FF>[{row.id}]</color> <color=#FFE7A8>{row.name}</color>  <color=#9FB6D8>{extra}</color>");
                        if (row.category == "怪物")
                            sb.AppendLine($"     <color=#7C879B>{row.desc}</color>");
                    }
                    else
                    {
                        sb.AppendLine($"<color=#5E6678>[{row.id}] ？？？</color>  <color=#5E6678>{row.hint}</color>");
                    }
                }

                // ---- 集齐加成区 ----
                var totalBonus = sys.CurrentCodexBonus();
                sb.AppendLine();
                sb.AppendLine("<color=#9FB6D8>────── 集齐加成（永久生效）──────</color>");
                sb.AppendLine($"<color=#FFE7A8>当前合计：攻击+{Mathf.RoundToInt(totalBonus.attack)}  防御+{Mathf.RoundToInt(totalBonus.defense)}  " +
                              $"生命+{Mathf.RoundToInt(totalBonus.maxHealth)}  暴击+{totalBonus.critRate * 100f:F1}%</color>");

                foreach (var b in CodexTable.AllBonuses)
                {
                    int got, need;
                    sys.BonusProgress(b, out got, out need);
                    int req = b.needCount > 0 ? b.needCount : need;
                    bool active = need > 0 && got >= Mathf.Min(req, need);

                    string mark = active ? "<color=#6EE87A>✔</color>" : "<color=#7C879B>□</color>";
                    string nameTxt = active ? $"<color=#FFD98A>{b.name}</color>" : $"<color=#E4E9F5>{b.name}</color>";
                    sb.AppendLine($"{mark} {nameTxt}  <color=#9FB6D8>{Mathf.Min(got, req)}/{req}</color>" +
                                  $"  <color=#7C879B>攻+{Mathf.RoundToInt(b.bonus.attack)} 防+{Mathf.RoundToInt(b.bonus.defense)} " +
                                  $"血+{Mathf.RoundToInt(b.bonus.maxHealth)} 暴击+{b.bonus.critRate * 100f:F0}%</color>");
                }
            }

            bodyText.text = sb.ToString();
        }

        static Canvas FindScreenCanvas()
        {
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            return FindObjectOfType<Canvas>();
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
    }
}
