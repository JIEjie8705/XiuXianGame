using UnityEngine;

namespace XiuXian.Combat
{
    /// <summary>
    /// 怪物重生光效：地面扩散光环 + 竖直光柱，纯代码生成，不依赖任何美术资源
    /// 用法：RespawnEffect.Play(位置, 颜色)
    /// </summary>
    public class RespawnEffect : MonoBehaviour
    {
        private const float Duration = 0.9f;

        private float elapsed;
        private float startRadius = 0.3f;
        private float endRadius = 3.4f;

        private LineRenderer ring;
        private Transform beam;
        private Material beamMat;

        /// <summary>在世界坐标某点播放重生光效</summary>
        public static void Play(Vector3 worldPos, Color color)
        {
            // 往下打一条射线找地面，避免光效悬空
            Vector3 origin = worldPos + Vector3.up * 2f;
            Vector3 groundPos = worldPos;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 8f))
                groundPos = hit.point + Vector3.up * 0.05f;

            var go = new GameObject("RespawnEffect");
            go.transform.position = groundPos;
            var fx = go.AddComponent<RespawnEffect>();
            fx.Build(color);
        }

        private Shader FindShader(string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        private void Build(Color color)
        {
            // ---- 地面扩散光环 ----
            var ringGO = new GameObject("Ring");
            ringGO.transform.SetParent(transform, false);
            ring = ringGO.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 48;
            ring.startWidth = 0.16f;
            ring.endWidth = 0.16f;
            ring.numCornerVertices = 4;
            ring.numCapVertices = 4;
            var ringShader = FindShader(new[] { "Sprites/Default", "Legacy Shaders/Particles/Alpha Blended", "Unlit/Transparent" });
            if (ringShader != null) ring.sharedMaterial = new Material(ringShader);
            ring.startColor = color;
            ring.endColor = color;

            // ---- 竖直光柱 ----
            var beamGO = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beamGO.name = "Beam";
            var bc = beamGO.GetComponent<Collider>();
            if (bc != null) Destroy(bc);
            beamGO.transform.SetParent(transform, false);
            beamGO.transform.localPosition = new Vector3(0f, 3f, 0f);
            beamGO.transform.localScale = new Vector3(1f, 3f, 1f);

            var beamShader = FindShader(new[] { "Legacy Shaders/Particles/Additive", "Sprites/Default", "Unlit/Transparent" });
            if (beamShader != null)
            {
                beamMat = new Material(beamShader);
                beamMat.color = new Color(color.r, color.g, color.b, 1f);
                var mr = beamGO.GetComponent<MeshRenderer>();
                if (mr != null) mr.material = beamMat;
            }
            beam = beamGO.transform;

            UpdateRing(0f);
        }

        private void UpdateRing(float p)
        {
            if (ring == null) return;
            float r = Mathf.Lerp(startRadius, endRadius, p);
            for (int i = 0; i < ring.positionCount; i++)
            {
                float a = (float)i / ring.positionCount * Mathf.PI * 2f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r));
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / Duration);

            // 光环：扩大并淡出
            UpdateRing(p);
            if (ring != null)
            {
                var c = ring.startColor;
                c.a = 1f - p;
                ring.startColor = c;
                ring.endColor = c;
            }

            // 光柱：变粗并淡出
            if (beam != null && beamMat != null)
            {
                float bp = Mathf.Clamp01(p * 1.5f);
                float w = 1f + bp * 1.6f;
                beam.localScale = new Vector3(w, 3f, w);
                var bc2 = beamMat.color;
                bc2.a = 1f - bp;
                beamMat.color = bc2;
            }

            if (p >= 1f) Destroy(gameObject);
        }
    }
}
