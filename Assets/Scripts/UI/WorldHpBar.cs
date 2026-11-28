using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.UI
{
    /// <summary>
    /// 跟随单位的血条（怪物头顶 / Boss），满血自动隐藏，受击后短暂显示
    /// 用法：WorldHpBar.Attach(单位根节点, 血量颜色)
    /// </summary>
    public class WorldHpBar : MonoBehaviour
    {
        [Header("跟随目标")]
        public Transform targetUnit;

        [Header("显示设置")]
        public float offsetY = 2.5f;      // 血条在目标头顶的高度
        public float hideAfterFull = 1.2f; // 满血后延迟隐藏秒数（避免刚挂上就消失闪烁）
        public float barWidth = 2.0f;      // 世界空间宽度（米）

        private Image fill;
        private Text hpText;
        private Character.CharacterStats stats;
        private CanvasGroup group;
        private float fullSince;

        /// <summary>
        /// 头顶血条总开关。当前设计是「怪物头顶血条一律隐藏，只留屏幕上方目标血条」，
        /// 那每只怪再挂一块 WorldSpace Canvas 就是纯浪费（一次 3 个 Image + 1 个 Text 的 UI 重建）。
        /// 默认 false 直接不创建；将来想恢复头顶血条把它改成 true 即可。
        /// </summary>
        public static bool HeadBarsEnabled = false;

        public static WorldHpBar Attach(Transform unit, Color fillColor)
        {
            if (!Application.isPlaying || !HeadBarsEnabled) return null;

            var go = new GameObject("HpBar");
            var bar = go.AddComponent<WorldHpBar>();
            bar.targetUnit = unit;
            bar.BuildVisual(fillColor);
            return bar;
        }

        private void BuildVisual(Color fillColor)
        {
            var canvasGO = new GameObject("Canvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var crt = canvasGO.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(barWidth, 0.16f);
            canvasGO.transform.localScale = Vector3.one;

            group = canvasGO.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            var bgGO = new GameObject("Bg", typeof(RectTransform));
            bgGO.transform.SetParent(canvasGO.transform, false);
            var bgrt = bgGO.GetComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero; bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = bgrt.offsetMax = Vector2.zero;
            var bg = bgGO.AddComponent<Image>();
            bg.color = XiuXian.Core.UITheme.C("ui.c097");

            var fillAreaGO = new GameObject("Fill", typeof(RectTransform));
            fillAreaGO.transform.SetParent(canvasGO.transform, false);
            var fart = fillAreaGO.GetComponent<RectTransform>();
            fart.anchorMin = Vector2.zero; fart.anchorMax = Vector2.one;
            fart.offsetMin = new Vector2(1f, 1f); fart.offsetMax = new Vector2(-1f, -1f);
            fill = fillAreaGO.AddComponent<Image>();
            fill.color = fillColor;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;

            // 血条上的数值文字
            var textGO = new GameObject("Text", typeof(RectTransform));
            textGO.transform.SetParent(canvasGO.transform, false);
            var trt = textGO.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            hpText = textGO.AddComponent<Text>();
            hpText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hpText.fontSize = 14;
            hpText.alignment = TextAnchor.MiddleCenter;
            hpText.color = Color.white;
            hpText.fontStyle = FontStyle.Bold;
            hpText.raycastTarget = false;
            hpText.text = "";

            if (targetUnit != null) transform.position = targetUnit.position + Vector3.up * offsetY;
        }

        private void Awake()
        {
            if (targetUnit != null) stats = targetUnit.GetComponent<Character.CharacterStats>();
        }

        private void LateUpdate()
        {
            if (targetUnit == null) { Destroy(gameObject); return; }

            transform.position = targetUnit.position + Vector3.up * offsetY;
            if (UnityEngine.Camera.main != null)
                transform.rotation = UnityEngine.Camera.main.transform.rotation;

            float ratio = 1f;
            float currentHp = 0f;
            float maxHp = 1f;
            if (stats != null && stats.profile != null)
            {
                maxHp = stats.FinalMaxHealth;
                currentHp = stats.profile.currentHealth;
                ratio = maxHp > 0f ? Mathf.Clamp01(currentHp / maxHp) : 0f;
            }
            if (fill != null) fill.fillAmount = ratio;
            if (hpText != null) hpText.text = $"{currentHp:F0}/{maxHp:F0}";

            // 全部隐藏怪物头顶血条，只保留屏幕上方目标血条
            group.alpha = 0f;
        }
    }
}
