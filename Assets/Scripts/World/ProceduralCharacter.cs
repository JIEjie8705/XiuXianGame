using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace XiuXian.World
{
    /// <summary>
    /// 外观表（StreamingAssets/外观表_Appearance.csv）：给没有 fbx 的角色配程序化外观。
    /// 只负责“长什么样”，体型倍率仍以 角色表_Character.csv 为准。
    /// </summary>
    public static class AppearanceTable
    {
        public class Row
        {
            public string name;
            public string form;      // 修士 / 妖兵 / 幽魂
            public string mainHex;
            public string subHex;
            public float heightMul = 1f;
            public string hat;       // 斗笠 / 发冠 / 角 / 无
            public bool glow;

            public Color Main { get { return Parse(mainHex, new Color(0.85f, 0.82f, 0.75f)); } }
            public Color Sub { get { return Parse(subHex, new Color(0.45f, 0.4f, 0.35f)); } }

            static Color Parse(string hex, Color fb)
            {
                Color c;
                if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out c)) return c;
                return fb;
            }
        }

        static Dictionary<string, Row> map;

        static void Ensure()
        {
            if (map != null) return;
            map = new Dictionary<string, Row>();
            string p = Path.Combine(Application.streamingAssetsPath, "外观表_Appearance.csv");
            if (!File.Exists(p)) { Debug.LogWarning("[外观] 找不到 " + p); return; }

            string[] lines = File.ReadAllLines(p, System.Text.Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 6) continue;
                var r = new Row
                {
                    name = c[0].Trim(),
                    form = c[1].Trim(),
                    mainHex = c[2].Trim(),
                    subHex = c[3].Trim(),
                    heightMul = F(c[4], 1f),
                    hat = c[5].Trim(),
                    glow = c.Length > 6 && c[6].Trim() == "1",
                };
                if (!string.IsNullOrEmpty(r.name) && !map.ContainsKey(r.name)) map[r.name] = r;
            }
            Debug.Log($"[外观] 加载 {map.Count} 条程序化外观配置");
        }

        public static Row Get(string name)
        {
            Ensure();
            if (string.IsNullOrEmpty(name)) return null;
            Row r;
            return map.TryGetValue(name, out r) ? r : null;
        }

        public static List<Row> All { get { Ensure(); return new List<Row>(map.Values); } }

        static float F(string s, float fb)
        {
            float v;
            return float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fb;
        }
    }

    /// <summary>标记“这个角色用的是程序化身体”，占位立牌扫描时据此跳过，避免立牌和 3D 身体叠在一起。</summary>
    public class ProceduralModelTag : MonoBehaviour { }

    /// <summary>
    /// 程序化角色模型：用基础几何体拼一个能看的人形，替掉“没有 fbx 就一个胶囊”的占位。
    /// 三种形态：修士（道袍＋袖＋冠/斗笠）、妖兵（甲片＋角＋刀）、幽魂（悬浮袍影＋发光眼）。
    /// 尺寸全部按目标身高 h 等比例算，脚底落在 root 原点。
    /// </summary>
    public static class ProceduralCharacter
    {
        /// <summary>按外观表拼一个模型；表里没配这个角色就返回 null（调用方自己退回胶囊）。</summary>
        public static GameObject Build(string name, float targetHeight)
        {
            var row = AppearanceTable.Get(name);
            if (row == null) return null;

            float h = Mathf.Max(0.6f, targetHeight) * row.heightMul;

            var root = new GameObject(name + "_Procedural");
            root.transform.position = Vector3.zero;

            switch (row.form)
            {
                case "幽魂": BuildGhost(root.transform, row, h); break;
                case "妖兵": BuildSoldier(root.transform, row, h); break;
                default: BuildCultivator(root.transform, row, h); break;
            }

            var col = root.AddComponent<CapsuleCollider>();
            col.height = h;
            col.radius = Mathf.Max(0.18f, h * 0.24f);
            col.center = new Vector3(0f, h * 0.5f, 0f);
            col.isTrigger = false;

            root.AddComponent<ProceduralModelTag>();
            return root;
        }

        // ============ 修士（NPC） ============
        static void BuildCultivator(Transform t, AppearanceTable.Row row, float h)
        {
            Color main = row.Main, sub = row.Sub;

            // 道袍下摆（圆柱）
            Part(t, PrimitiveType.Cylinder, "Robe", new Vector3(0f, 0.24f * h, 0f),
                new Vector3(0.56f * h, 0.24f * h, 0.56f * h), Vector3.zero, main);
            // 上身
            Part(t, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.56f * h, 0f),
                new Vector3(0.32f * h, 0.26f * h, 0.32f * h), Vector3.zero, main);
            // 腰带
            Part(t, PrimitiveType.Cube, "Sash", new Vector3(0f, 0.40f * h, 0f),
                new Vector3(0.40f * h, 0.05f * h, 0.34f * h), Vector3.zero, sub);
            // 双袖
            Part(t, PrimitiveType.Capsule, "SleeveL", new Vector3(-0.21f * h, 0.56f * h, 0.02f * h),
                new Vector3(0.10f * h, 0.22f * h, 0.10f * h), new Vector3(0f, 0f, 12f), main);
            Part(t, PrimitiveType.Capsule, "SleeveR", new Vector3(0.21f * h, 0.56f * h, 0.02f * h),
                new Vector3(0.10f * h, 0.22f * h, 0.10f * h), new Vector3(0f, 0f, -12f), main);
            // 手
            Part(t, PrimitiveType.Sphere, "HandL", new Vector3(-0.24f * h, 0.40f * h, 0.02f * h),
                Vector3.one * (0.075f * h), Vector3.zero, sub);
            Part(t, PrimitiveType.Sphere, "HandR", new Vector3(0.24f * h, 0.40f * h, 0.02f * h),
                Vector3.one * (0.075f * h), Vector3.zero, sub);
            // 头
            Part(t, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.80f * h, 0f),
                Vector3.one * (0.27f * h), Vector3.zero, sub);
            // 头发/发髻
            Part(t, PrimitiveType.Sphere, "Hair", new Vector3(0f, 0.86f * h, -0.02f * h),
                new Vector3(0.26f * h, 0.16f * h, 0.26f * h), Vector3.zero, new Color(0.18f, 0.16f, 0.15f));

            switch (row.hat)
            {
                case "斗笠":
                    Part(t, PrimitiveType.Cylinder, "Hat", new Vector3(0f, 0.94f * h, 0f),
                        new Vector3(0.62f * h, 0.025f * h, 0.62f * h), Vector3.zero, sub);
                    Part(t, PrimitiveType.Cylinder, "HatTop", new Vector3(0f, 0.97f * h, 0f),
                        new Vector3(0.22f * h, 0.03f * h, 0.22f * h), Vector3.zero, sub);
                    break;
                case "发冠":
                    Part(t, PrimitiveType.Cube, "Crown", new Vector3(0f, 0.92f * h, 0.03f * h),
                        new Vector3(0.16f * h, 0.06f * h, 0.12f * h), Vector3.zero, main);
                    break;
            }

            // 脚下布鞋
            Part(t, PrimitiveType.Cube, "ShoeL", new Vector3(-0.09f * h, 0.03f * h, 0.02f * h),
                new Vector3(0.12f * h, 0.06f * h, 0.22f * h), Vector3.zero, sub);
            Part(t, PrimitiveType.Cube, "ShoeR", new Vector3(0.09f * h, 0.03f * h, 0.02f * h),
                new Vector3(0.12f * h, 0.06f * h, 0.22f * h), Vector3.zero, sub);
        }

        // ============ 妖兵 ============
        static void BuildSoldier(Transform t, AppearanceTable.Row row, float h)
        {
            Color main = row.Main, sub = row.Sub;

            Part(t, PrimitiveType.Cube, "Legs", new Vector3(0f, 0.26f * h, 0f),
                new Vector3(0.26f * h, 0.52f * h, 0.20f * h), Vector3.zero, sub);
            Part(t, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.60f * h, 0f),
                new Vector3(0.34f * h, 0.24f * h, 0.30f * h), Vector3.zero, main);
            // 胸甲
            Part(t, PrimitiveType.Cube, "Chest", new Vector3(0f, 0.66f * h, 0.05f * h),
                new Vector3(0.30f * h, 0.26f * h, 0.14f * h), Vector3.zero, sub);
            // 臂
            Part(t, PrimitiveType.Capsule, "ArmL", new Vector3(-0.22f * h, 0.60f * h, 0f),
                new Vector3(0.11f * h, 0.20f * h, 0.11f * h), new Vector3(0f, 0f, 14f), main);
            Part(t, PrimitiveType.Capsule, "ArmR", new Vector3(0.22f * h, 0.60f * h, 0f),
                new Vector3(0.11f * h, 0.20f * h, 0.11f * h), new Vector3(0f, 0f, -14f), main);
            // 头
            Part(t, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.84f * h, 0f),
                Vector3.one * (0.25f * h), Vector3.zero, sub);
            // 双角
            Part(t, PrimitiveType.Cylinder, "HornL", new Vector3(-0.12f * h, 0.95f * h, 0f),
                new Vector3(0.05f * h, 0.07f * h, 0.05f * h), new Vector3(0f, 0f, 22f), new Color(0.25f, 0.2f, 0.16f));
            Part(t, PrimitiveType.Cylinder, "HornR", new Vector3(0.12f * h, 0.95f * h, 0f),
                new Vector3(0.05f * h, 0.07f * h, 0.05f * h), new Vector3(0f, 0f, -22f), new Color(0.25f, 0.2f, 0.16f));
            // 刀
            Part(t, PrimitiveType.Cube, "Blade", new Vector3(0.30f * h, 0.52f * h, 0.10f * h),
                new Vector3(0.05f * h, 0.40f * h, 0.02f * h), new Vector3(0f, 0f, -18f), new Color(0.72f, 0.74f, 0.78f));
            // 眼
            Part(t, PrimitiveType.Sphere, "EyeL", new Vector3(-0.07f * h, 0.87f * h, 0.10f * h),
                Vector3.one * (0.045f * h), Vector3.zero, new Color(0.95f, 0.55f, 0.15f));
            Part(t, PrimitiveType.Sphere, "EyeR", new Vector3(0.07f * h, 0.87f * h, 0.10f * h),
                Vector3.one * (0.045f * h), Vector3.zero, new Color(0.95f, 0.55f, 0.15f));
        }

        // ============ 幽魂 ============
        static void BuildGhost(Transform t, AppearanceTable.Row row, float h)
        {
            Color main = row.Main, sub = row.Sub;
            float lift = 0.14f * h;   // 悬浮离地

            // 下摆袍影（上宽下窄用两段）
            Part(t, PrimitiveType.Cylinder, "CloakLow", new Vector3(0f, lift + 0.16f * h, 0f),
                new Vector3(0.60f * h, 0.16f * h, 0.60f * h), Vector3.zero, main);
            Part(t, PrimitiveType.Cylinder, "CloakHigh", new Vector3(0f, lift + 0.40f * h, 0f),
                new Vector3(0.44f * h, 0.13f * h, 0.44f * h), Vector3.zero, main);
            // 上身
            Part(t, PrimitiveType.Capsule, "Body", new Vector3(0f, lift + 0.60f * h, 0f),
                new Vector3(0.34f * h, 0.20f * h, 0.32f * h), Vector3.zero, main);
            // 兜帽（用球压缩出帽形）
            Part(t, PrimitiveType.Sphere, "Hood", new Vector3(0f, lift + 0.84f * h, -0.02f * h),
                new Vector3(0.30f * h, 0.30f * h, 0.32f * h), Vector3.zero, sub);
            // 面部暗影
            Part(t, PrimitiveType.Sphere, "Face", new Vector3(0f, lift + 0.82f * h, 0.09f * h),
                new Vector3(0.20f * h, 0.20f * h, 0.12f * h), Vector3.zero, new Color(0.08f, 0.07f, 0.10f));
            // 发光眼
            Color eye = row.glow ? new Color(0.75f, 0.95f, 1f) : new Color(0.9f, 0.85f, 0.6f);
            Part(t, PrimitiveType.Sphere, "EyeL", new Vector3(-0.075f * h, lift + 0.84f * h, 0.15f * h),
                Vector3.one * (0.055f * h), Vector3.zero, eye);
            Part(t, PrimitiveType.Sphere, "EyeR", new Vector3(0.075f * h, lift + 0.84f * h, 0.15f * h),
                Vector3.one * (0.055f * h), Vector3.zero, eye);
            // 双臂（垂着）
            Part(t, PrimitiveType.Capsule, "ArmL", new Vector3(-0.24f * h, lift + 0.56f * h, 0f),
                new Vector3(0.09f * h, 0.20f * h, 0.09f * h), new Vector3(0f, 0f, 8f), main);
            Part(t, PrimitiveType.Capsule, "ArmR", new Vector3(0.24f * h, lift + 0.56f * h, 0f),
                new Vector3(0.09f * h, 0.20f * h, 0.09f * h), new Vector3(0f, 0f, -8f), main);

            if (row.hat == "角")
            {
                Part(t, PrimitiveType.Cylinder, "HornL", new Vector3(-0.10f * h, lift + 0.98f * h, 0f),
                    new Vector3(0.05f * h, 0.08f * h, 0.05f * h), new Vector3(0f, 0f, 20f), sub);
                Part(t, PrimitiveType.Cylinder, "HornR", new Vector3(0.10f * h, lift + 0.98f * h, 0f),
                    new Vector3(0.05f * h, 0.08f * h, 0.05f * h), new Vector3(0f, 0f, -20f), sub);
            }
        }

        static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 pos,
            Vector3 scale, Vector3 euler, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = XiuXian.Core.RenderCache.Solid(color);
            return go;
        }
    }
}
