using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 角色属性面板校验：真实构建面板，检查刷新字段是否齐全、各区块是否越界或重叠。
// 菜单：XiuXian → 校验角色属性面板
namespace XiuXianSetup
{
    public static class CharPanelValidator
    {
        private static int failCount;

        [MenuItem("XiuXian/校验角色属性面板")]
        public static void Validate()
        {
            failCount = 0;

            // 临时画布 + UIManager（非运行模式下 AddComponent 不触发 Awake，无副作用）
            var canvasGO = new GameObject("CharPanelValidationCanvas");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var ui = canvasGO.AddComponent<XiuXian.UI.UIManager>();

            GameObject panel = null;
            try
            {
                InvokePrivate(ui, "BuildCharPanel");
                panel = GetFieldValue(ui, "charPanel") as GameObject;

                Check(panel != null, "面板已成功构建");
                if (panel == null) return;

                ValidateFields(ui);
                ValidateGeometry(panel);
            }
            finally
            {
                if (panel != null) Object.DestroyImmediate(panel);
                Object.DestroyImmediate(canvasGO);
            }

            Debug.Log(failCount == 0
                ? "[CHARPANEL VALIDATE] PASS 角色属性面板全部校验通过"
                : $"[CHARPANEL VALIDATE] FAIL 未通过项 {failCount}");
        }

        // ============ 1. 刷新字段齐全性 ============
        // RefreshCharPanel 用 SetCp/SetStat 按键写值；键不存在会静默空白，故逐一核对。
        private static void ValidateFields(XiuXian.UI.UIManager ui)
        {
            var dict = GetFieldValue(ui, "charFields") as IDictionary<string, Text>;
            Check(dict != null, "字段字典已初始化");
            if (dict == null) return;

            string[] expected =
            {
                "Name", "Realm", "Currency",
                "HP_Base", "HP_Bonus", "HP_Final",
                "MP_Base", "MP_Bonus", "MP_Final",
                "ATK_Base", "ATK_Bonus", "ATK_Final",
                "DEF_Base", "DEF_Bonus", "DEF_Final",
                "SPD_Base", "SPD_Bonus", "SPD_Final",
                "CRIT_Base", "CRIT_Bonus", "CRIT_Final",
                "CRITDMG_Base", "CRITDMG_Bonus", "CRITDMG_Final",
                "CultPoints", "CultTarget", "CultSpeed", "BreakInfo",
                "BuffLine", "BuffNote", "EquipList"
            };

            var missing = new List<string>();
            foreach (var key in expected)
            {
                Text t;
                if (!dict.TryGetValue(key, out t) || t == null) missing.Add(key);
            }
            Check(missing.Count == 0,
                missing.Count == 0
                    ? $"刷新字段齐全（{expected.Length} 项）"
                    : "缺失刷新字段：" + string.Join(", ", missing.ToArray()));
        }

        // ============ 2. 几何：越界与重叠 ============
        private static void ValidateGeometry(GameObject panel)
        {
            var panelRt = panel.GetComponent<RectTransform>();
            // Inner 为面板内缩 3px 的内层，所有卡片都挂在它下面
            var inner = panelRt.Find("Inner") as RectTransform;
            Check(inner != null, "内层容器存在");
            if (inner == null) return;

            float innerW = inner.rect.width;
            float innerH = inner.rect.height;
            Check(innerW > 100f && innerH > 100f, $"内层容器尺寸有效（{innerW:F0}x{innerH:F0}）");

            string[] cards = { "Overview", "Combat", "Buff", "Cultivation", "Equip" };
            var rects = new Dictionary<string, Rect>();
            foreach (var name in cards)
            {
                var t = inner.Find(name) as RectTransform;
                Check(t != null, $"卡片存在：{name}");
                if (t == null) continue;

                Rect r;
                Check(TryLocalRect(t, out r), $"卡片 {name} 使用统一左上锚点约定");
                if (!TryLocalRect(t, out r)) continue;
                rects[name] = r;

                Check(r.x >= 0 && r.y >= 0 && r.xMax <= innerW && r.yMax <= innerH,
                    $"卡片 {name} 未越界（x {r.x:F0}~{r.xMax:F0} / 宽 {innerW:F0}，y {r.y:F0}~{r.yMax:F0} / 高 {innerH:F0}）");
            }

            // 卡片两两不重叠
            for (int i = 0; i < cards.Length; i++)
            {
                for (int j = i + 1; j < cards.Length; j++)
                {
                    Rect a, b;
                    if (!rects.TryGetValue(cards[i], out a) || !rects.TryGetValue(cards[j], out b)) continue;
                    bool overlap = a.xMin < b.xMax && b.xMin < a.xMax && a.yMin < b.yMax && b.yMin < a.yMax;
                    Check(!overlap, $"卡片不重叠：{cards[i]} vs {cards[j]}");
                }
            }

            // 战斗属性 7 行必须都落在 Combat 卡内且互不重叠
            ValidateStatRows(inner, rects, "Combat");
            // 装备一览文本必须落在 Equip 卡内
            ValidateChildInside(inner, rects, "Equip", "EquipList");
            ValidateChildInside(inner, rects, "Cultivation", "BreakInfo");
            ValidateChildInside(inner, rects, "Buff", "BuffNote");
        }

        private static void ValidateStatRows(RectTransform inner, Dictionary<string, Rect> rects, string cardName)
        {
            Rect card;
            if (!rects.TryGetValue(cardName, out card)) return;
            var cardTf = inner.Find(cardName);
            if (cardTf == null) return;

            string[] keys = { "HP", "MP", "ATK", "DEF", "SPD", "CRIT", "CRITDMG" };
            var rowRects = new List<Rect>();
            foreach (var key in keys)
            {
                foreach (var suffix in new[] { "_Name", "_Base", "_Bonus", "_Final" })
                {
                    var t = cardTf.Find(key + suffix) as RectTransform;
                    Check(t != null, $"属性行控件存在：{key}{suffix}");
                    if (t == null) continue;

                    Rect r;
                    if (!TryLocalRect(t, out r)) continue;
                    Check(r.x >= 0 && r.y >= 0 && r.xMax <= card.width && r.yMax <= card.height,
                        $"{key}{suffix} 落在 {cardName} 卡内（y {r.y:F0}~{r.yMax:F0} / 卡高 {card.height:F0}）");
                    if (suffix == "_Name") rowRects.Add(r);
                }
            }

            for (int i = 0; i < rowRects.Count; i++)
            {
                for (int j = i + 1; j < rowRects.Count; j++)
                {
                    var a = rowRects[i]; var b = rowRects[j];
                    bool overlap = a.yMin < b.yMax && b.yMin < a.yMax;
                    Check(!overlap, $"属性行不重叠：第 {i + 1} 行 vs 第 {j + 1} 行");
                }
            }
        }

        private static void ValidateChildInside(RectTransform inner, Dictionary<string, Rect> rects,
            string cardName, string childName)
        {
            Rect card;
            if (!rects.TryGetValue(cardName, out card)) return;
            var t = inner.Find(cardName + "/" + childName) as RectTransform;
            Check(t != null, $"{cardName}/{childName} 存在");
            if (t == null) return;
            Rect r;
            if (!TryLocalRect(t, out r)) return;
            Check(r.x >= 0 && r.y >= 0 && r.xMax <= card.width && r.yMax <= card.height,
                $"{childName} 落在 {cardName} 卡内（y {r.y:F0}~{r.yMax:F0} / 卡高 {card.height:F0}）");
        }

        /// <summary>
        /// 取相对父容器左上角的矩形（y 向下为正）。
        /// 仅接受统一的左上锚点约定，混合锚点返回 false 以暴露约定破坏。
        /// </summary>
        private static bool TryLocalRect(RectTransform rt, out Rect rect)
        {
            rect = new Rect();
            var topLeft = new Vector2(0f, 1f);
            if (rt.anchorMin != topLeft || rt.anchorMax != topLeft || rt.pivot != topLeft) return false;
            rect = new Rect(rt.anchoredPosition.x, -rt.anchoredPosition.y, rt.sizeDelta.x, rt.sizeDelta.y);
            return true;
        }

        // ============ 反射工具 ============
        private static void InvokePrivate(object target, string methodName)
        {
            var mi = target.GetType().GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Check(mi != null, $"可定位方法 {methodName}");
            if (mi != null) mi.Invoke(target, null);
        }

        private static object GetFieldValue(object target, string fieldName)
        {
            var fi = target.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return fi != null ? fi.GetValue(target) : null;
        }

        private static void Check(bool ok, string label)
        {
            if (!ok) failCount++;
            Debug.Log("[CHARPANEL VALIDATE] " + (ok ? "  [OK]   " : "  [FAIL] ") + label);
        }
    }
}
