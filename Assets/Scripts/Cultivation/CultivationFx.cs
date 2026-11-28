using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Cultivation
{
    /// <summary>
    /// 修炼演出：打坐时的入定压暗 + 环绕灵气光点，突破/渡劫时的天雷与闪屏。
    /// 挂在玩家身上（和 CultivationSystem 同物体），逻辑数值不放这里。
    /// </summary>
    public class CultivationFx : MonoBehaviour
    {
        static CultivationFx instance;

        CultivationSystem cult;
        Canvas canvas;
        Image dimImage;
        Image flashImage;

        float dimTarget;      // 目标透明度
        float dimAlpha;       // 当前透明度
        float flashAlpha;

        GameObject auraRoot;
        Transform[] orbs = new Transform[4];
        float auraAngle;

        void Awake()
        {
            instance = this;
            cult = GetComponent<CultivationSystem>();
            BuildCanvas();
        }

        void OnEnable()
        {
            if (cult != null) cult.OnMeditationChanged += OnMeditationChanged;
        }

        void OnDisable()
        {
            if (cult != null) cult.OnMeditationChanged -= OnMeditationChanged;
        }

        // ================= 打坐 =================

        void OnMeditationChanged(bool on)
        {
            dimTarget = on ? 0.20f : 0f;
            if (on) BuildAura(); else if (auraRoot != null) Destroy(auraRoot);
        }

        void BuildCanvas()
        {
            var go = new GameObject("CultivationFxCanvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 380;          // 低于 HUD，压暗但不影响读数

            dimImage = MakeFullscreenImage(go.transform, XiuXian.Core.UITheme.C("ui.c221"), "Dim");
            flashImage = MakeFullscreenImage(go.transform, XiuXian.Core.UITheme.C("ui.c222"), "Flash");
        }

        Image MakeFullscreenImage(Transform parent, Color c, string nm)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;          // 不挡 UI 点击
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return img;
        }

        void BuildAura()
        {
            if (auraRoot != null) Destroy(auraRoot);
            auraRoot = new GameObject("MeditationAura");
            auraRoot.transform.SetParent(transform, false);
            auraRoot.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            var mat = new Material(Shader.Find("Standard"));
            mat.color = XiuXian.Core.UITheme.C("ui.c223");
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", XiuXian.Core.UITheme.C("ui.c224"));

            for (int i = 0; i < orbs.Length; i++)
            {
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = $"AuraOrb{i}";
                var col = orb.GetComponent<Collider>();
                if (col != null) Destroy(col);
                orb.transform.SetParent(auraRoot.transform, false);
                orb.transform.localScale = Vector3.one * 0.16f;
                var r = orb.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
                orbs[i] = orb.transform;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // 压暗淡入淡出
            dimAlpha = Mathf.MoveTowards(dimAlpha, dimTarget, dt * 1.6f);
            if (dimImage != null)
            {
                var c = dimImage.color;
                c.a = dimAlpha;
                dimImage.color = c;
            }

            // 闪屏衰减
            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.Max(0f, flashAlpha - dt * 2.6f);
                if (flashImage != null)
                {
                    var c = flashImage.color;
                    c.a = flashAlpha;
                    flashImage.color = c;
                }
            }

            // 灵气光点环绕
            if (auraRoot != null)
            {
                auraAngle += dt * 95f;
                for (int i = 0; i < orbs.Length; i++)
                {
                    if (orbs[i] == null) continue;
                    float a = (auraAngle + i * 90f) * Mathf.Deg2Rad;
                    float h = 0.18f + Mathf.Sin(a * 2f) * 0.12f;
                    orbs[i].localPosition = new Vector3(Mathf.Cos(a) * 1.1f, h, Mathf.Sin(a) * 1.1f);
                }
            }
        }

        // ================= 境界演出（渡劫 / 突破） =================

        /// <summary>突破/渡劫演出：按境界查 境界演出表_RealmFx.csv 出镜头推近+天雷+顿帧+光柱。</summary>
        public static void PlayRealmBreakthrough(int realm, bool success)
        {
            if (instance == null) return;
            instance.StartCoroutine(instance.RealmRoutine(realm, success));
        }

        /// <summary>旧接口兼容：默认按筑基档演出。</summary>
        public static void PlayTribulation(bool success) => PlayRealmBreakthrough(2, success);

        System.Collections.IEnumerator RealmRoutine(int realm, bool success)
        {
            var row = XiuXian.Core.RealmFxTable.Get(realm);
            var cam = XiuXian.Camera.CameraController.Instance;
            var player = transform;

            Debug.Log($"[境界演出] 境界{realm}（{row.name}）镜头×{row.zoom:F2} 推近{row.zoomIn:F2}s 天雷×{row.bolts} 震屏{row.shake:F2} 顿帧{row.stop:F2}s 光柱{row.pillar:F1}s 成功={success}");

            Color bolt = success ? XiuXian.Core.UITheme.C("ui.c225") : XiuXian.Core.UITheme.C("ui.c048");
            if (flashImage != null) flashImage.color = new Color(bolt.r, bolt.g, bolt.b, 0f);

            // 1) 镜头推近：视距收缩，把注意力压到角色身上
            float zoomFrom = cam != null ? cam.cinematicZoom : 1f;
            float zoomTo = success ? Mathf.Clamp(row.zoom, 0.2f, 1f) : Mathf.Max(0.55f, row.zoom);
            float t = 0f;
            float inDur = Mathf.Max(0.05f, row.zoomIn);
            while (t < inDur)
            {
                t += Time.unscaledDeltaTime;
                if (cam != null) cam.cinematicZoom = Mathf.Lerp(zoomFrom, zoomTo, t / inDur);
                yield return null;
            }

            // 2) 天雷连劈（失败时雷更少更红）
            int bolts = success ? Mathf.Max(1, row.bolts) : Mathf.Max(2, row.bolts / 2);
            for (int i = 0; i < bolts; i++)
            {
                SpawnBeam(player.position, bolt, 0.55f, 7f);
                flashAlpha = Mathf.Clamp01(row.flash);
                if (flashImage != null)
                {
                    var c = flashImage.color; c.a = flashAlpha; flashImage.color = c;
                }
                if (cam != null) cam.Shake(row.shake * (0.85f + 0.15f * i), 0.32f);
                XiuXian.Core.AudioSystem.Play(success ? row.sound : "hurt");

                yield return StopFrame(row.stop);
                yield return new WaitForSecondsRealtime(Mathf.Max(0.04f, row.interval * 0.5f));
            }

            // 3) 落地光柱 + 冲击光环
            Color glow = success ? XiuXian.Core.UITheme.C("ui.c226") : XiuXian.Core.UITheme.C("ui.c227");
            SpawnBeam(player.position, glow, 1.1f, 5f);
            XiuXian.Combat.RespawnEffect.Play(player.position, glow);

            if (success)
                XiuXian.UI.FloatingTextManager.Spawn(player.position + Vector3.up * 2.1f,
                    $"突破 · {row.name}", XiuXian.Core.UITheme.C("ui.c207"), 28);

            yield return new WaitForSecondsRealtime(0.18f);

            // 4) 镜头还原
            float backT = 0f;
            float backDur = 0.45f;
            float zNow = cam != null ? cam.cinematicZoom : 1f;
            while (backT < backDur)
            {
                backT += Time.unscaledDeltaTime;
                if (cam != null) cam.cinematicZoom = Mathf.Lerp(zNow, 1f, backT / backDur);
                yield return null;
            }
            if (cam != null) cam.cinematicZoom = 1f;
        }

        /// <summary>顿帧：短暂压时间流速，用 unscaled 计时恢复（暂停状态（timeScale≈0）时不抢）。</summary>
        System.Collections.IEnumerator StopFrame(float dur)
        {
            if (dur <= 0f) yield break;
            if (Time.timeScale <= 0.01f) yield break;   // 暂停中，不碰 timeScale

            Time.timeScale = 0.08f;
            float t = 0f;
            while (t < dur && Time.timeScale > 0.01f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (Time.timeScale > 0.01f) Time.timeScale = 1f;
        }

        void SpawnBeam(Vector3 pos, Color color, float radius, float height)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "TribulationBeam";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.position = pos + Vector3.up * (height * 0.5f);
            go.transform.localScale = new Vector3(radius, height * 0.5f, radius);

            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2.4f);
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;

            Destroy(go, 0.35f);
        }
    }
}
