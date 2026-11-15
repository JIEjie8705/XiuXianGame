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
        public float offsetY = 1.5f;      // 血条在目标头顶的高度
        public float hideAfterFull = 1.2f; // 满血后延迟隐藏秒数（避免刚挂上就消失闪烁）
        public float barWidth = 1.2f;      // 世界空间宽度（米）

        private Image fill;
        private Character.CharacterStats stats;
        private CanvasGroup group;
        private float fullSince;

        public static WorldHpBar Attach(Transform unit, Color fillColor)
        {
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
            bg.color = new Color(0.08f, 0.08f, 0.08f, 0.85f);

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
            if (stats != null && stats.profile != null)
            {
                float max = stats.FinalMaxHealth;
                ratio = max > 0f ? Mathf.Clamp01(stats.profile.currentHealth / max) : 0f;
            }
            if (fill != null) fill.fillAmount = ratio;

            // 满血隐藏，受击显示
            bool full = ratio >= 0.999f;
            if (full)
            {
                if (fullSince <= 0f) fullSince = Time.time;
                group.alpha = Time.time - fullSince > hideAfterFull ? 0f : 1f;
            }
            else
            {
                fullSince = 0f;
                group.alpha = 1f;
            }
        }
    }
}
