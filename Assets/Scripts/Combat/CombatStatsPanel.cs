using System.Text;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;

namespace XiuXian.Combat
{
    /// <summary>
    /// 战斗统计面板：按 V 开关，显示本场伤害/DPS/暴击/连击/承伤/治疗/击杀与技能伤害排行。
    /// 面板全部运行时生成，不依赖场景预制体。
    /// </summary>
    public class CombatStatsPanel : MonoBehaviour
    {
        static CombatStatsPanel inst;
        public static CombatStatsPanel Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("CombatStatsPanel");
                    inst = go.AddComponent<CombatStatsPanel>();
                }
                return inst;
            }
        }

        GameObject panel;
        Text bodyText;
        Text titleText;
        float refreshTimer;
        bool visible;

        void Awake()
        {
            if (inst != null && inst != this) { Destroy(gameObject); return; }
            inst = this;
            Build();
            panel.SetActive(false);
        }

        void Update()
        {
            if (XiuXian.Core.KeyBindings.Down("PanelStat")) Toggle();

            if (!visible) return;
            refreshTimer += Time.deltaTime;
            if (refreshTimer >= 0.2f)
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

            panel = new GameObject("CombatStatsPanelUI", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(360f, 470f);
            rt.anchoredPosition = new Vector2(-16f, -96f);

            var bg = panel.AddComponent<Image>();
            bg.color = XiuXian.Core.UITheme.C("ui.c156");

            titleText = MakeText(panel.transform, "Title", "战 斗 统 计", 22, XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(12f, -42f); trt.offsetMax = new Vector2(-12f, -6f);

            bodyText = MakeText(panel.transform, "Body", "", 17, XiuXian.Core.UITheme.C("ui.c050"), TextAnchor.UpperLeft);
            var brt = bodyText.rectTransform;
            brt.anchorMin = new Vector2(0f, 0f); brt.anchorMax = new Vector2(1f, 1f);
            brt.offsetMin = new Vector2(16f, 52f); brt.offsetMax = new Vector2(-12f, -46f);
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;

            var tip = MakeText(panel.transform, "Tip", "V 关闭", 14, XiuXian.Core.UITheme.C("ui.c051"), TextAnchor.MiddleRight);
            var crt = tip.rectTransform;
            crt.anchorMin = new Vector2(0f, 0f); crt.anchorMax = new Vector2(1f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.offsetMin = new Vector2(10f, 8f); crt.offsetMax = new Vector2(-14f, 30f);

            // 清零按钮
            var btnGO = new GameObject("ResetBtn", typeof(RectTransform));
            btnGO.transform.SetParent(panel.transform, false);
            var brt2 = btnGO.GetComponent<RectTransform>();
            brt2.anchorMin = brt2.anchorMax = new Vector2(0f, 0f);
            brt2.pivot = new Vector2(0f, 0f);
            brt2.sizeDelta = new Vector2(80f, 26f);
            brt2.anchoredPosition = new Vector2(14f, 8f);
            var btnImg = btnGO.AddComponent<Image>();
            btnImg.color = XiuXian.Core.UITheme.C("ui.c137");
            var btn = btnGO.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            btn.onClick.AddListener(() =>
            {
                CombatStats.Instance.Reset();
                Refresh();
            });
            var btnText = MakeText(btnGO.transform, "Label", "清零", 14, Color.white, TextAnchor.MiddleCenter);
            btnText.rectTransform.anchorMin = Vector2.zero;
            btnText.rectTransform.anchorMax = Vector2.one;
            btnText.rectTransform.offsetMin = btnText.rectTransform.offsetMax = Vector2.zero;
        }

        void Refresh()
        {
            var s = CombatStats.Instance;
            if (s == null || bodyText == null) return;

            var sb = new StringBuilder();
            sb.AppendLine($"交战时长   {s.combatTime:F1} 秒");
            sb.AppendLine($"总伤害     {Mathf.RoundToInt(s.totalDamage)}");
            sb.AppendLine($"DPS        {Mathf.RoundToInt(s.Dps)}");
            sb.AppendLine($"最大单次   {Mathf.RoundToInt(s.maxHit)}");
            sb.AppendLine($"命中/暴击  {s.hits} / {s.crits}  ({s.CritRate * 100f:F0}%)");
            sb.AppendLine($"最高连击   {s.bestCombo} 连");
            sb.AppendLine($"击杀       {s.kills}");
            sb.AppendLine($"承受伤害   {Mathf.RoundToInt(s.damageTaken)}");
            sb.AppendLine($"治疗量     {Mathf.RoundToInt(s.healing)}");
            sb.AppendLine();

            sb.AppendLine("技能伤害排行");
            var rank = s.SkillRank;
            int n = 0;
            foreach (var kv in rank)
            {
                if (n++ >= 5) break;
                float pct = s.totalDamage > 0f ? kv.Value / s.totalDamage * 100f : 0f;
                sb.AppendLine($"  {kv.Key}   {Mathf.RoundToInt(kv.Value)}  ({pct:F0}%)");
            }
            if (rank.Count == 0) sb.AppendLine("  —— 还没有造成伤害 ——");
            sb.AppendLine();

            sb.AppendLine("最近击杀");
            if (s.KillLog.Count == 0) sb.AppendLine("  —— 暂无 ——");
            for (int i = 0; i < s.KillLog.Count && i < 4; i++)
                sb.AppendLine("  " + s.KillLog[i]);

            bodyText.text = sb.ToString();

            // 显示当前玩家血量概览，方便对着数字看续航
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                var st = player.GetComponent<CharacterStats>();
                if (st != null && st.profile != null)
                    titleText.text = $"战 斗 统 计   HP {Mathf.RoundToInt(st.profile.currentHealth)}/{Mathf.RoundToInt(st.FinalMaxHealth)}";
            }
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
            t.supportRichText = false;
            return t;
        }
    }
}
