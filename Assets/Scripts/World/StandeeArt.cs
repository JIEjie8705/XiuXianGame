using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.World
{
    /// <summary>
    /// 把场景里的基础几何体占位（圆柱/胶囊/球）换成 3D 图标美术：
    /// 隐藏原 MeshRenderer（保留 Collider 与交互脚本），在旁边放一张 Sprite 立牌，
    /// 立牌按摄像机朝向做 Y 轴 billboard；地面类（传送阵/圆盘）则平铺成贴地法阵。
    /// 资源放 Assets/Resources/Art/World/*.png（key 不带扩展名）。
    /// </summary>
    public static class StandeeArt
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Load(string key, bool bottomPivot)
        {
            string cacheKey = (bottomPivot ? "b:" : "c:") + key;
            if (Cache.TryGetValue(cacheKey, out var s)) return s;

            var tex = Resources.Load<Texture2D>("Art/World/" + key);
            if (tex == null)
            {
                Debug.LogWarning("[Standee] 缺图 Art/World/" + key);
                Cache[cacheKey] = null;
                return null;
            }
            var pivot = bottomPivot ? new Vector2(0.5f, 0.02f) : new Vector2(0.5f, 0.5f);
            s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), pivot, 100f);
            s.name = key;
            Cache[cacheKey] = s;
            return s;
        }

        /// <summary>竖立牌：高度按 worldHeight 米算，底边贴到原物体底边，正面始终转向摄像机。</summary>
        public static void Stand(GameObject root, string key, float worldHeight, bool hideOriginal = true)
        {
            if (root == null) return;
            if (root.GetComponent<StandeeMark>() != null) return;

            var sprite = Load(key, true);
            if (sprite == null) return;

            var mr = FindMeshRenderer(root);
            if (mr == null) return;
            var b = mr.bounds;                       // 世界包围盒（缩放后）
            if (hideOriginal) HideMeshRenderers(mr);

            var art = NewArt(root);
            float spriteH = sprite.bounds.size.y;
            art.transform.position = new Vector3(b.center.x, b.min.y + 0.02f, b.center.z);
            SetWorldScale(art, worldHeight / spriteH);

            var sr = art.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 3200;
            art.AddComponent<BillboardY>();

            AddShadow(art, b.min.y, Mathf.Max(0.8f, worldHeight * 0.55f));

            root.AddComponent<StandeeMark>().key = key;
        }

        /// <summary>贴地法阵：把图平铺在地面上，size 是直径（米）。</summary>
        public static void Flat(GameObject root, string key, float worldSize)
        {
            if (root == null) return;
            if (root.GetComponent<StandeeMark>() != null) return;

            var sprite = Load(key, false);
            if (sprite == null) return;

            var mr = FindMeshRenderer(root);
            if (mr == null) return;
            var b = mr.bounds;
            HideMeshRenderers(mr);

            var art = NewArt(root);
            float spriteW = sprite.bounds.size.x;
            art.transform.position = new Vector3(b.center.x, b.min.y + 0.03f, b.center.z);
            art.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 平躺，正面朝上
            SetWorldScale(art, worldSize / spriteW);

            var sr = art.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 3200;

            root.AddComponent<StandeeMark>().key = key;
        }

        // ---------- 内部工具 ----------

        static Sprite shadowSprite;

        /// <summary>程序生成的柔和圆形投影贴图，让立牌“踩”在地上而不是浮着。</summary>
        static Sprite ShadowSprite()
        {
            if (shadowSprite != null) return shadowSprite;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[S * S];
            float half = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    a = Mathf.Pow(a, 1.6f) * 0.5f;
                    px[y * S + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            shadowSprite = Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 100f);
            shadowSprite.name = "standee_shadow";
            return shadowSprite;
        }

        static void AddShadow(GameObject art, float groundY, float width)
        {
            var sh = new GameObject(art.name + "_Shadow");
            sh.transform.SetParent(art.transform.parent, false);
            sh.transform.position = new Vector3(art.transform.position.x, groundY + 0.03f, art.transform.position.z);
            sh.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            SetWorldScale(sh, width);
            var sr = sh.AddComponent<SpriteRenderer>();
            sr.sprite = ShadowSprite();
            sr.color = new Color(1f, 1f, 1f, 0.75f);
            sr.sortingOrder = 3150;
        }

        static GameObject NewArt(GameObject root)
        {
            var art = new GameObject(root.name + "_Art");
            var parent = root.transform.parent;
            art.transform.SetParent(parent, false);
            art.transform.localRotation = Quaternion.identity;
            return art;
        }

        /// <summary>按“世界尺寸”设缩放：抵消父节点缩放，避免被放大/压扁。</summary>
        static void SetWorldScale(GameObject art, float uniform)
        {
            var ls = art.transform.parent != null ? art.transform.parent.lossyScale : Vector3.one;
            art.transform.localScale = new Vector3(
                uniform / Mathf.Max(0.0001f, Mathf.Abs(ls.x)),
                uniform / Mathf.Max(0.0001f, Mathf.Abs(ls.y)),
                uniform / Mathf.Max(0.0001f, Mathf.Abs(ls.z)));
        }

        static MeshRenderer FindMeshRenderer(GameObject root)
        {
            var own = root.GetComponent<MeshRenderer>();
            if (own != null) return own;
            return root.GetComponentInChildren<MeshRenderer>();
        }

        /// <summary>只隐藏“占位几何体”本身（同 mesh 的渲染器），头顶的名字 TextMesh 要留着。</summary>
        static void HideMeshRenderers(MeshRenderer primary)
        {
            var mesh = primary.GetComponent<MeshFilter>();
            var shared = mesh != null ? mesh.sharedMesh : null;
            foreach (var r in primary.gameObject.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null || r == primary) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (shared != null && mf.sharedMesh != shared) continue;   // 名字牌等非占位网格不隐藏
                r.enabled = false;
            }
            primary.enabled = false;
        }

        /// <summary>清掉某物件已生成的立牌（重开关卡/切场景时用）。</summary>
        public static void Clear(GameObject root)
        {
            if (root == null) return;
            var mark = root.GetComponent<StandeeMark>();
            if (mark != null) Object.Destroy(mark);
            var parent = root.transform.parent;
            if (parent == null) return;
            var art = parent.Find(root.name + "_Art");
            if (art != null) Object.Destroy(art.gameObject);
            var sh = parent.Find(root.name + "_Art_Shadow");
            if (sh != null) Object.Destroy(sh.gameObject);
        }
    }

    /// <summary>标记“这个物件已经换成美术立牌了”，防止重复生成。</summary>
    public class StandeeMark : MonoBehaviour
    {
        public string key;
    }

    /// <summary>贴屏立牌：直接对齐摄像机旋转，画面里永远直立（避免广角下边缘立牌歪倒）。</summary>
    public class BillboardY : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = UnityEngine.Camera.main;   // 注意 System 里有同名命名空间 XiuXian.Camera
            if (cam == null) return;
            transform.rotation = cam.transform.rotation;
        }
    }
}
