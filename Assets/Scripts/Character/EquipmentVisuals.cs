using System.Collections.Generic;
using UnityEngine;
using XiuXian.Core;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Character
{
    /// <summary>
    /// 换装外观：把身上穿的装备真的“穿”到 3D 模型上。
    /// 思路（v2）：衣服=染衣，甲片=小挂件。
    ///   铠甲：把角色主身体网格染色（品质色）→ 整个人换一身衣服；再加肩甲/护心镜/腰带点缀。
    ///   头盔/鞋/武器/项链/戒指/法宝：小尺寸贴片，挂在骨骼上，跟着动作走。
    /// 所有偏移按身高比例（h），尺寸按 f=h/1.8 缩放，换职业换模型也自动贴合。
    /// </summary>
    public class EquipmentVisuals : MonoBehaviour
    {
        /// <summary>外观容器名：PlayerModelLoader 收尾隐藏渲染器时会跳过它，避免穿戴物被一起隐藏。</summary>
        public const string OverlayName = "EquipmentOverlay";

        class Part
        {
            public Transform t;
            public string anchor;      // head / chest / hips / footL / footR / handR / handL / back
            public Vector3 offset;     // 相对锚点的偏移（单位=身高比例）
            public Vector3 euler;      // 相对玩家朝向的旋转
            public float spin;         // 每秒自转角速度（法宝用）
        }

        InventorySystem inv;
        Transform model;
        GameObject overlay;
        readonly List<Part> parts = new List<Part>();

        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<Renderer, Color> baseColors = new Dictionary<Renderer, Color>();

        // 模型包围盒（骨骼缺失时的兜底定位）
        float minY, maxY, h = 1.9f, cx = 0f, cz = 0f;
        float boundsTimer;
        bool boundsReady;

        float findTimer;
        string gearSignature = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null && player.GetComponent<EquipmentVisuals>() == null)
                player.AddComponent<EquipmentVisuals>();
        }

        void Start()
        {
            inv = GetComponent<InventorySystem>();
            if (inv != null) inv.OnEquipmentChanged += Rebuild;
            FindModel();
            Rebuild();
        }

        void OnDestroy()
        {
            if (inv != null) inv.OnEquipmentChanged -= Rebuild;
            ClearBodyTint();
        }

        void FindModel()
        {
            model = null;
            foreach (Transform child in transform)
            {
                if (child.name.StartsWith("PlayerModel") || child.name == "jianxiu" || child.name == "PlayerJianxiu")
                {
                    model = child;
                    break;
                }
            }
            CacheBones();
            RefreshBounds();
        }

        void CacheBones()
        {
            bones.Clear();
            if (model == null) return;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!bones.ContainsKey("head") && n.Contains("head")) bones["head"] = t;
                else if (!bones.ContainsKey("chest") && (n.Contains("spine") || n.Contains("chest"))) bones["chest"] = t;
                else if (!bones.ContainsKey("hips") && (n.Contains("hips") || n.Contains("pelvis"))) bones["hips"] = t;
            }
            Debug.Log($"[换装] 骨骼 head={bones.ContainsKey("head")} chest={bones.ContainsKey("chest")} hips={bones.ContainsKey("hips")}");
        }

        void RefreshBounds()
        {
            boundsReady = false;
            if (model == null) return;
            bool any = false;
            Bounds b = new Bounds();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (overlay != null && r.transform.IsChildOf(overlay.transform)) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any) return;
            minY = b.min.y;
            maxY = b.max.y;
            h = Mathf.Max(0.6f, maxY - minY);
            cx = b.center.x;
            cz = b.center.z;
            boundsReady = true;
        }

        void Update()
        {
            findTimer -= Time.deltaTime;
            if (findTimer <= 0f)
            {
                findTimer = 1.2f;
                if (model == null)
                {
                    FindModel();
                    CacheBones();
                    if (model != null) Rebuild();
                }
                string sig = GearSignature();
                if (sig != gearSignature)
                {
                    gearSignature = sig;
                    Rebuild();
                }
            }

            boundsTimer -= Time.deltaTime;
            if (boundsTimer <= 0f)
            {
                boundsTimer = 0.35f;
                RefreshBounds();
            }
        }

        void LateUpdate()
        {
            if (parts.Count == 0 || model == null) return;
            if (!boundsReady && bones.Count == 0) return;

            Quaternion rootRot = transform.rotation;
            foreach (var p in parts)
            {
                if (p.t == null) continue;
                Vector3 anchorPos = AnchorWorld(p.anchor);
                Vector3 worldOffset = rootRot * (p.offset * h);
                p.t.position = anchorPos + worldOffset;
                p.t.rotation = rootRot * Quaternion.Euler(p.euler);
                if (p.spin != 0f) p.t.Rotate(Vector3.up, p.spin * Time.deltaTime, Space.Self);
            }
        }

        Vector3 AnchorWorld(string key)
        {
            Transform bone = null;
            bones.TryGetValue(key, out bone);
            if (bone != null && bone.gameObject.activeInHierarchy) return bone.position;

            // 骨骼缺失：按包围盒比例推一个点（比例都是保守值，宁可信“贴身”不要“飘出去”）
            float y;
            float dx = 0f, dz = 0f;
            switch (key)
            {
                case "head": y = minY + h * 0.88f; break;
                case "chest": y = minY + h * 0.66f; break;
                case "hips": y = minY + h * 0.50f; break;
                case "footL": y = minY + h * 0.04f; dx = -0.06f * h; break;
                case "footR": y = minY + h * 0.04f; dx = 0.06f * h; break;
                case "handR": y = minY + h * 0.52f; dx = 0.20f * h; dz = 0.05f * h; break;
                case "handL": y = minY + h * 0.52f; dx = -0.20f * h; dz = 0.05f * h; break;
                case "back": y = minY + h * 0.62f; dz = -0.12f * h; break;
                default: y = minY + h * 0.62f; break;
            }
            Vector3 p = new Vector3(cx, y, cz);
            return p + transform.rotation * new Vector3(dx, 0f, dz);
        }

        // ================= 生成 =================

        public void Rebuild()
        {
            if (inv == null) inv = GetComponent<InventorySystem>();
            if (inv == null) return;

            if (overlay == null)
            {
                overlay = new GameObject(OverlayName);
                overlay.transform.SetParent(transform, false);
            }
            for (int i = overlay.transform.childCount - 1; i >= 0; i--)
                Destroy(overlay.transform.GetChild(i).gameObject);
            parts.Clear();

            if (model == null) FindModel();
            if (!boundsReady) RefreshBounds();
            if (h <= 0.01f) h = 1.9f;

            ClearBodyTint();

            for (int i = 0; i < inv.equippedItems.Length; i++)
            {
                var eq = inv.equippedItems[i];
                if (eq == null || string.IsNullOrEmpty(eq.equipmentName)) continue;
                BuildSlot(eq);
            }
            gearSignature = GearSignature();
        }

        string GearSignature()
        {
            if (inv == null || inv.equippedItems == null) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < inv.equippedItems.Length; i++)
            {
                var eq = inv.equippedItems[i];
                if (eq == null) continue;
                sb.Append(eq.equipmentName).Append(':').Append((int)eq.rarity).Append('|');
            }
            return sb.ToString();
        }

        void BuildSlot(EquipmentData eq)
        {
            Color c = eq.GetRarityColor();
            Color metal = Color.Lerp(c, Color.white, 0.28f);
            Color dark = Color.Lerp(c, Color.black, 0.55f);
            string nm = eq.equipmentName ?? "";
            float f = Mathf.Max(0.55f, h / 1.8f);

            switch (eq.slot)
            {
                case EquipmentSlot.Armor:
                    // ① 染衣：主身体整体换成这件衣服的品级色（这才是“穿上”的主体）
                    ApplyArmorLook(c);
                    // ② 甲片：小一号的肩甲 / 护心镜 / 腰带，只做镶边点缀
                    Add("PauldronL", "chest", new Vector3(-0.135f, 0.105f, 0f),
                        new Vector3(0.10f, 0.075f, 0.11f) * f, Vector3.zero, metal, PrimitiveType.Sphere);
                    Add("PauldronR", "chest", new Vector3(0.135f, 0.105f, 0f),
                        new Vector3(0.10f, 0.075f, 0.11f) * f, Vector3.zero, metal, PrimitiveType.Sphere);
                    Add("ChestPlate", "chest", new Vector3(0f, 0.035f, 0.085f),
                        new Vector3(0.085f, 0.006f, 0.085f) * f, new Vector3(90f, 0f, 0f), metal, PrimitiveType.Cylinder);
                    Add("Belt", "hips", new Vector3(0f, 0.02f, 0f),
                        new Vector3(0.23f, 0.010f, 0.18f) * f, Vector3.zero, dark, PrimitiveType.Cylinder);
                    break;

                case EquipmentSlot.Helmet:
                    if (nm.Contains("盔"))
                    {
                        Add("HelmDome", "head", new Vector3(0f, 0.032f, 0f),
                            new Vector3(0.125f, 0.095f, 0.13f) * f, Vector3.zero, c, PrimitiveType.Sphere);
                        Add("HelmBrim", "head", new Vector3(0f, 0.002f, 0.01f),
                            new Vector3(0.145f, 0.004f, 0.15f) * f, Vector3.zero, dark, PrimitiveType.Cylinder);
                    }
                    else
                    {
                        // 冠 / 巾：小杯口 + 一颗宝珠
                        Add("Crown", "head", new Vector3(0f, 0.040f, 0f),
                            new Vector3(0.095f, 0.030f, 0.095f) * f, Vector3.zero, c, PrimitiveType.Cylinder);
                        Add("CrownGem", "head", new Vector3(0f, 0.075f, 0.025f),
                            Vector3.one * 0.030f * f, Vector3.zero, metal, PrimitiveType.Sphere);
                    }
                    break;

                case EquipmentSlot.Boots:
                    Add("BootL", "footL", new Vector3(0f, 0.025f, 0.02f),
                        new Vector3(0.062f, 0.05f, 0.12f) * f, Vector3.zero, c, PrimitiveType.Cube);
                    Add("BootR", "footR", new Vector3(0f, 0.025f, 0.02f),
                        new Vector3(0.062f, 0.05f, 0.12f) * f, Vector3.zero, c, PrimitiveType.Cube);
                    break;

                case EquipmentSlot.Weapon:
                    Add("Blade", "handR", new Vector3(0f, 0.24f, 0f),
                        new Vector3(0.020f, 0.44f, 0.009f) * f, new Vector3(0f, 0f, -12f), metal, PrimitiveType.Cube);
                    Add("Guard", "handR", new Vector3(0f, 0.025f, 0f),
                        new Vector3(0.10f, 0.016f, 0.026f) * f, new Vector3(0f, 0f, -12f), dark, PrimitiveType.Cube);
                    Add("Hilt", "handR", new Vector3(0f, -0.035f, 0f),
                        new Vector3(0.030f, 0.075f, 0.030f) * f, new Vector3(0f, 0f, -12f), dark, PrimitiveType.Cube);
                    break;

                case EquipmentSlot.Necklace:
                    int beads = 12;
                    for (int i = 0; i < beads; i++)
                    {
                        float a = i * Mathf.PI * 2f / beads;
                        float r = 0.082f;
                        Add("Bead" + i, "chest",
                            new Vector3(Mathf.Cos(a) * r, 0.175f + Mathf.Sin(a) * 0.030f, Mathf.Sin(a) * r),
                            Vector3.one * 0.017f * f, Vector3.zero, metal, PrimitiveType.Sphere);
                    }
                    Add("Pendant", "chest", new Vector3(0f, 0.125f, 0.072f),
                        new Vector3(0.028f, 0.038f, 0.028f) * f, Vector3.zero, c, PrimitiveType.Sphere);
                    break;

                case EquipmentSlot.Ring:
                    Add("Ring", "handL", new Vector3(0f, 0.03f, 0.008f),
                        new Vector3(0.024f, 0.008f, 0.024f) * f, new Vector3(0f, 0f, 90f), c, PrimitiveType.Cylinder);
                    Add("RingGem", "handL", new Vector3(0f, 0.03f, 0.026f),
                        Vector3.one * 0.012f * f, Vector3.zero, metal, PrimitiveType.Sphere);
                    break;

                case EquipmentSlot.Accessory:
                    Add("Talisman", "back", new Vector3(0f, 0.28f, -0.11f),
                        Vector3.one * 0.065f * f, Vector3.zero, c, PrimitiveType.Sphere, true);
                    Add("TalismanGlow", "back", new Vector3(0f, 0.28f, -0.11f),
                        Vector3.one * 0.10f * f, Vector3.zero, metal, PrimitiveType.Sphere, true, 0.32f);
                    break;
            }
        }

        void Add(string name, string anchor, Vector3 offset, Vector3 scale, Vector3 euler, Color color,
            PrimitiveType type, bool emissive = false, float spin = 45f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(overlay.transform, false);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null)
                r.sharedMaterial = emissive ? RenderCache.Emissive(color) : RenderCache.Solid(color);

            parts.Add(new Part
            {
                t = go.transform,
                anchor = anchor,
                offset = offset,
                euler = euler,
                spin = emissive ? spin : 0f,
            });
        }

        // ================= 染衣：把主身体网格换成装备颜色 =================

        static string ColorProp(Material m)
        {
            if (m == null) return null;
            if (m.HasProperty("_BaseColor")) return "_BaseColor";
            if (m.HasProperty("_Color")) return "_Color";
            return null;
        }

        /// <summary>体积最大的那个渲染器当作“身体/衣服”，别去染脸和眼睛。</summary>
        Renderer MainRenderer()
        {
            if (model == null) return null;
            Renderer best = null;
            float bestVol = -1f;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (overlay != null && r.transform.IsChildOf(overlay.transform)) continue;
                var s = r.bounds.size;
                float vol = s.x * s.y * s.z;
                if (vol > bestVol) { bestVol = vol; best = r; }
            }
            return best;
        }

        void ApplyArmorLook(Color c)
        {
            var main = MainRenderer();
            if (main == null) return;
            TintRenderer(main, c, 0.62f);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r == main) continue;
                if (overlay != null && r.transform.IsChildOf(overlay.transform)) continue;
                TintRenderer(r, c, 0.30f);
            }
        }

        void TintRenderer(Renderer r, Color c, float amount)
        {
            var mat = r.sharedMaterial;
            string prop = ColorProp(mat);
            if (prop == null) return;
            Color baseC;
            if (!baseColors.TryGetValue(r, out baseC))
            {
                baseC = mat.GetColor(prop);
                baseColors[r] = baseC;
            }
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(prop, Color.Lerp(baseC, c, amount));
            r.SetPropertyBlock(mpb);
        }

        void ClearBodyTint()
        {
            foreach (var kv in baseColors)
            {
                var r = kv.Key;
                if (r == null) continue;
                var mat = r.sharedMaterial;
                string prop = ColorProp(mat);
                if (prop == null) continue;
                var mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                mpb.SetColor(prop, kv.Value);
                r.SetPropertyBlock(mpb);
            }
            baseColors.Clear();
        }
    }
}
