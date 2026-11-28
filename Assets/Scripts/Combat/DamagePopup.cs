using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Combat
{
    /// <summary>
    /// 伤害飘字：在目标头顶生成数字，向上飘然后淡出。
    /// </summary>
    public class DamagePopup : MonoBehaviour
    {
        static Canvas worldCanvas;
        Text text;
        RectTransform rt;
        float lifetime;
        Vector3 velocity;

        public static void Spawn(Vector3 worldPos, float damage, bool isCrit = false)
        {
            EnsureCanvas();
            if (worldCanvas == null) return;
            var go = new GameObject("DamagePopup", typeof(RectTransform));
            go.transform.SetParent(worldCanvas.transform, false);
            var p = go.AddComponent<RectTransform>();
            p.sizeDelta = new Vector2(100f, 30f);
            p.position = worldPos + Vector3.up * 1.5f;

            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = Mathf.RoundToInt(damage).ToString();
            t.fontSize = isCrit ? 28 : 20;
            t.color = isCrit ? XiuXian.Core.UITheme.C("ui.c138") : Color.white;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = isCrit ? FontStyle.Bold : FontStyle.Normal;

            var popup = go.AddComponent<DamagePopup>();
            popup.rt = p;
            popup.text = t;
            popup.lifetime = 0.8f;
            popup.velocity = new Vector3(Random.Range(-0.3f, 0.3f), 1.5f, 0);
        }

        static void EnsureCanvas()
        {
            if (worldCanvas != null) return;
            var go = new GameObject("DamageWorldCanvas");
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.sortingOrder = 999;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(100f, 30f);
            worldCanvas = c;
        }

        void Update()
        {
            lifetime -= Time.deltaTime;
            if (lifetime <= 0f) { Destroy(gameObject); return; }
            rt.position += velocity * Time.deltaTime;
            var c = text.color;
            c.a = Mathf.Clamp01(lifetime / 0.4f);
            text.color = c;
        }
    }
}
