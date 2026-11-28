using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;

namespace XiuXian.Cultivation
{
    /// <summary>
    /// 经脉 / 穴位系统：按 经脉表_Meridian.csv 的「前置链 + 境界门槛 + 修为/灵石消耗」逐个打通，
    /// 打通后把属性加成写进 CharacterStats.meridianBonus。按键 I 打开面板。
    /// </summary>
    public class MeridianSystem : MonoBehaviour
    {
        static readonly string[] RealmNames = { "凡人", "炼气", "筑基", "结丹", "元婴", "化神", "炼虚", "合体", "大乘", "渡劫", "仙人" };

        [System.NonSerialized] public List<string> unlocked = new List<string>();

        CharacterStats stats;
        GameObject panel;
        Transform rowRoot;
        Text titleText, hintText;
        Font uiFont;

        static readonly Color PanelBg = XiuXian.Core.UITheme.C("ui.c217");
        static readonly Color RowBg = XiuXian.Core.UITheme.C("ui.c206");
        static readonly Color RowBgDone = XiuXian.Core.UITheme.C("ui.c193");
        static readonly Color Gold = XiuXian.Core.UITheme.C("pal.gold_light");
        static readonly Color TextMain = XiuXian.Core.UITheme.C("pal.text_bright");
        static readonly Color COk = XiuXian.Core.UITheme.C("ui.c184");
        static readonly Color CFail = XiuXian.Core.UITheme.C("ui.c185");

        void Awake()
        {
            stats = GetComponent<CharacterStats>();
        }

        void Start()
        {
            ApplyBonus();
            BuildUI();
            if (panel != null) panel.SetActive(false);
        }

        void Update()
        {
            if (XiuXian.Core.KeyBindings.Down("PanelMeridian")) Toggle();
        }

        static string RealmName(int i)
        {
            if (i >= 0 && i < RealmNames.Length) return RealmNames[i];
            return "境界" + i;
        }

        // ================= 数据 =================

        public bool IsOpen(string id) => unlocked.Contains(id);

        public int Count => unlocked.Count;

        /// <summary>返回 null 表示可以打通，否则返回不能打通的原因（给面板和 GM 用）。</summary>
        public string CheckOpen(string id)
        {
            var row = XiuXian.Core.MeridianTable.Get(id);
            if (row == null) return "穴位表里没有这个穴位";
            if (IsOpen(id)) return "已经打通";
            var p = stats != null ? stats.profile : null;
            if (p == null) return "没有角色档案";

            if (!string.IsNullOrEmpty(row.prev) && !IsOpen(row.prev))
            {
                var prev = XiuXian.Core.MeridianTable.Get(row.prev);
                return XiuXian.Core.TextTable.Format("ui.err_prev", "需先打通前置穴位「{0}」", prev != null ? prev.name : row.prev);
            }
            if ((int)p.realm < row.realm)
                return XiuXian.Core.TextTable.Format("ui.err_realm", "境界不足，需要 {0}（当前 {1}）", RealmName(row.realm), p.GetRealmName());
            if (p.cultivationPoints < row.expCost)
                return XiuXian.Core.TextTable.Format("ui.err_exp", "修为不足：需要 {0}，当前 {1}", row.expCost, p.cultivationPoints);
            if (p.spiritStones < row.stoneCost)
                return XiuXian.Core.TextTable.Format("ui.err_stone", "灵石不足：需要 {0}，当前 {1}", row.stoneCost, p.spiritStones);
            return null;
        }

        public bool TryOpen(string id, out string msg)
        {
            string block = CheckOpen(id);
            if (block != null) { msg = block; return false; }

            var row = XiuXian.Core.MeridianTable.Get(id);
            var p = stats.profile;
            p.cultivationPoints -= row.expCost;
            p.spiritStones -= row.stoneCost;
            unlocked.Add(id);
            ApplyBonus();

            msg = XiuXian.Core.TextTable.Format("ui.gate_opened", "打通「{0}」：{1}（消耗修为 {2} / 灵石 {3}）",
                row.name, XiuXian.Core.MeridianTable.StatText(row), row.expCost, row.stoneCost);
            Debug.Log("[经脉] " + msg);
            if (Application.isPlaying)
                XiuXian.UI.UIManager.Instance?.ShowNotification(msg);
            return true;
        }

        /// <summary>GM 测试：一次点亮全部穴位（不检查条件、不扣资源）。</summary>
        public void UnlockAllForTest()
        {
            unlocked.Clear();
            foreach (var r in XiuXian.Core.MeridianTable.All) unlocked.Add(r.id);
            ApplyBonus();
            Debug.Log($"[经脉] 测试模式：已点亮全部 {unlocked.Count} 个穴位");
        }

        /// <summary>把结节加成汇总进 CharacterStats.meridianBonus。</summary>
        public void ApplyBonus()
        {
            var b = XiuXian.Data.AttributeBonus.Zero;
            foreach (var id in unlocked)
            {
                var r = XiuXian.Core.MeridianTable.Get(id);
                if (r == null) continue;
                b = b + XiuXian.Core.MeridianTable.ToBonus(r);
            }
            if (stats != null)
            {
                stats.meridianBonus = b;
                stats.OnStatsChanged?.Invoke();
            }
            RefreshRows();
        }

        public string[] GetSaveIds() => unlocked.ToArray();

        public void SetFromSave(string[] ids)
        {
            unlocked.Clear();
            if (ids != null)
            {
                foreach (var id in ids)
                    if (!string.IsNullOrEmpty(id) && XiuXian.Core.MeridianTable.Get(id) != null)
                        unlocked.Add(id);
            }
            ApplyBonus();
        }

        // ================= 面板 =================

        /// <summary>外部（例如切语言）调用：面板开着就按当前语言重刷一遍文字。</summary>
        public void RefreshLabels()
        {
            if (panel != null && panel.activeSelf) RefreshRows();
        }

        void Toggle()
        {
            if (panel == null) return;
            bool show = !panel.activeSelf;
            panel.SetActive(show);
            if (show) RefreshRows();
        }

        void BuildUI()
        {
            var canvas = FindObjectOfType<Canvas>();
            if (canvas == null) return;      // 没有主 Canvas（例如编辑器校验阶段）就不建面板
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            panel = new GameObject("MeridianPanel", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(820f, 620f);
            panel.AddComponent<Image>().color = PanelBg;

            titleText = MakeText(panel.transform, "Title", XiuXian.Core.TextTable.Get("ui.meridian", "经脉 · 穴位"), 24, Gold);
            var trt = titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -12f);
            trt.sizeDelta = new Vector2(-40f, 34f);

            hintText = MakeText(panel.transform, "Hint", XiuXian.Core.TextTable.Format("ui.close_hint", "按 {0} 关闭", XiuXian.Core.KeyBindings.Label("PanelMeridian", "I")), 14, XiuXian.Core.UITheme.C("ui.c186"));
            var hrt = hintText.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -46f);
            hrt.sizeDelta = new Vector2(-40f, 22f);

            var root = new GameObject("Rows", typeof(RectTransform));
            root.transform.SetParent(panel.transform, false);
            rowRoot = root.transform;
            var rrt = (RectTransform)rowRoot;
            rrt.anchorMin = new Vector2(0f, 0f); rrt.anchorMax = new Vector2(1f, 1f);
            rrt.offsetMin = new Vector2(16f, 16f); rrt.offsetMax = new Vector2(-16f, -80f);

            RefreshRows();
        }

        void RefreshRows()
        {
            if (rowRoot == null || titleText == null) return;
            for (int i = rowRoot.childCount - 1; i >= 0; i--)
                Destroy(rowRoot.GetChild(i).gameObject);

            var list = XiuXian.Core.MeridianTable.All;
            titleText.text = XiuXian.Core.TextTable.Format("ui.gate_title", "经脉 · 穴位    已通 {0}/{1}", unlocked.Count, list.Count);
            if (hintText != null && stats != null && stats.profile != null)
                hintText.text = $"{XiuXian.Core.TextTable.Get("ui.culti", "修为")} {stats.profile.cultivationPoints}　{XiuXian.Core.TextTable.Get("ui.stone", "灵石")} {stats.profile.spiritStones}　" +
                    XiuXian.Core.TextTable.Format("ui.close_hint", "按 {0} 关闭", XiuXian.Core.KeyBindings.Label("PanelMeridian", "I"));

            float y = 0f;
            foreach (var row in list)
            {
                var go = new GameObject("Row_" + row.id, typeof(RectTransform));
                go.transform.SetParent(rowRoot, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, y);
                rt.sizeDelta = new Vector2(0f, 40f);

                bool done = IsOpen(row.id);
                go.AddComponent<Image>().color = done ? RowBgDone : RowBg;

                string head = $"{row.name}　<color=#8CE6F0>{row.meridian}</color>";
                if (!string.IsNullOrEmpty(row.prev) && !done)
                {
                    var pv = XiuXian.Core.MeridianTable.Get(row.prev);
                    head += "　<color=#8892a0>" + XiuXian.Core.TextTable.Format("ui.gate_prev", "前置：{0}", pv != null ? pv.name : row.prev) + "</color>";
                }
                var t1 = MakeText(go.transform, "Name", head, 15, TextMain);
                t1.supportRichText = true;
                t1.alignment = TextAnchor.MiddleLeft;
                var t1r = t1.rectTransform;
                t1r.anchorMin = new Vector2(0f, 0f); t1r.anchorMax = new Vector2(0.42f, 1f);
                t1r.offsetMin = new Vector2(14f, 0f); t1r.offsetMax = new Vector2(0f, 0f);

                var t2 = MakeText(go.transform, "Stat", XiuXian.Core.MeridianTable.StatText(row), 15, COk);
                var t2r = t2.rectTransform;
                t2r.anchorMin = new Vector2(0.42f, 0f); t2r.anchorMax = new Vector2(0.62f, 1f);
                t2r.offsetMin = t2r.offsetMax = new Vector2(0f, 0f);

                var t3 = MakeText(go.transform, "Cost", XiuXian.Core.TextTable.Format("ui.gate_cost", "修为{0} / 灵石{1}", row.expCost, row.stoneCost), 13,
                    XiuXian.Core.UITheme.C("ui.c187"));
                t3.alignment = TextAnchor.MiddleRight;
                var t3r = t3.rectTransform;
                t3r.anchorMin = new Vector2(0.62f, 0f); t3r.anchorMax = new Vector2(0.83f, 1f);
                t3r.offsetMin = t3r.offsetMax = new Vector2(0f, 0f);

                string block = done ? null : CheckOpen(row.id);
                bool canDo = !done && block == null;
                string label = done ? XiuXian.Core.TextTable.Get("ui.passed", "已通")
                             : (block == null ? XiuXian.Core.TextTable.Get("ui.gate_open", "打通")
                                              : XiuXian.Core.TextTable.Get("ui.gate_locked", "未满足"));

                var btnGo = new GameObject("Btn", typeof(RectTransform));
                btnGo.transform.SetParent(go.transform, false);
                var brt = (RectTransform)btnGo.transform;
                brt.anchorMin = new Vector2(0.85f, 0.5f); brt.anchorMax = new Vector2(0.99f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.offsetMin = new Vector2(0f, -15f); brt.offsetMax = new Vector2(0f, 15f);
                var bimg = btnGo.AddComponent<Image>();
                bimg.color = done ? XiuXian.Core.UITheme.C("ui.c188")
                          : canDo ? XiuXian.Core.UITheme.C("pal.panel_teal")
                                  : XiuXian.Core.UITheme.C("ui.c189");
                var btn = btnGo.AddComponent<Button>();
                btn.targetGraphic = bimg;
                btn.interactable = canDo;
                string id = row.id;
                btn.onClick.AddListener(() =>
                {
                    string msg;
                    if (TryOpen(id, out msg))
                        RefreshRows();
                    else
                        XiuXian.UI.UIManager.Instance?.ShowNotification(msg);
                });
                var bt = MakeText(btnGo.transform, "L", label, 13, canDo ? COk : CFail);
                bt.rectTransform.anchorMin = Vector2.zero;
                bt.rectTransform.anchorMax = Vector2.one;
                bt.rectTransform.offsetMin = bt.rectTransform.offsetMax = Vector2.zero;

                y -= 44f;
            }
        }

        Text MakeText(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }
    }
}
