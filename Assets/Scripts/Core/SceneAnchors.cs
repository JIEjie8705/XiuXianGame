using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>场景占位_Anchor.csv 的一行：给还没做好的模型先留个位置。</summary>
    public class AnchorRow
    {
        public string id, label, modelPath, desc;
        public float x, y, z;
        public float sizeX, sizeY, sizeZ;
    }

    /// <summary>场景占位表读取（改表重进 Play 生效）。</summary>
    public static class AnchorTable
    {
        public const string FileName = "场景占位_Anchor.csv";

        static List<AnchorRow> rows;

        public static List<AnchorRow> All { get { Ensure(); return rows; } }

        public static int Count { get { Ensure(); return rows.Count; } }

        public static void Reload() { rows = null; Ensure(); }

        static void Ensure() { if (rows == null) Load(); }

        static void Load()
        {
            rows = new List<AnchorRow>();
            string p = Path.Combine(Application.streamingAssetsPath, FileName);
            if (!File.Exists(p))
            {
                Debug.LogWarning("[占位] 找不到 " + FileName);
                return;
            }
            var lines = File.ReadAllLines(p, Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var c = lines[i].Split(',');
                if (c.Length < 8) continue;
                rows.Add(new AnchorRow
                {
                    id = c[0].Trim(),
                    label = c[1].Trim(),
                    x = F(c[2], 0f), y = F(c[3], 0f), z = F(c[4], 0f),
                    sizeX = F(c[5], 4f), sizeY = F(c[6], 3f), sizeZ = F(c[7], 4f),
                    modelPath = c.Length > 8 ? c[8].Trim() : "",
                    desc = c.Length > 9 ? c[9].Trim() : "",
                });
            }
            Debug.Log($"[占位] 场景占位 {rows.Count} 处");
        }

        static float F(string s, float fb)
        {
            float v;
            return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : fb;
        }
    }

    /// <summary>
    /// 按 场景占位_Anchor.csv 在主城摆占位体。
    /// 模型路径留空 → 线框空位 + 地面底座 + 悬浮名牌（一眼能看出「这里以后放模型」）；
    /// 填了 Resources 相对路径且能加载 → 直接实例化模型，占位体自动隐藏。
    /// </summary>
    public static class SceneAnchors
    {
        static readonly List<GameObject> built = new List<GameObject>();

        public static int BuildAll()
        {
            if (built.Count > 0) return built.Count;
            var root = new GameObject("[场景占位]");
            foreach (var row in AnchorTable.All)
            {
                if (row == null) continue;
                built.Add(BuildOne(root.transform, row));
            }
            Debug.Log($"[占位] 生成 {built.Count} 处");
            return built.Count;
        }

        static GameObject BuildOne(Transform parent, AnchorRow row)
        {
            var go = new GameObject("占位_" + row.id);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(row.x, row.y, row.z);

            // 1) 有模型就直接摆，占位体不生成
            if (!string.IsNullOrEmpty(row.modelPath))
            {
                var prefab = Resources.Load<GameObject>(row.modelPath);
                if (prefab != null)
                {
                    var inst = Object.Instantiate(prefab, go.transform);
                    inst.transform.localPosition = Vector3.zero;
                    Debug.Log($"[占位] {row.label} 已放置模型 {row.modelPath}");
                    return go;
                }
                Debug.LogWarning($"[占位] {row.label} 的模型路径「{row.modelPath}」在 Resources 里没找到，继续用线框占位");
            }

            var frameColor = UITheme.C("world.anchor_frame", new Color(0.62f, 0.66f, 0.60f));
            var baseColor = UITheme.C("world.anchor_base", new Color(0.30f, 0.34f, 0.28f));

            // 2) 地面底座：一块薄板，标出占地
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Base";
            plate.transform.SetParent(go.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            plate.transform.localScale = new Vector3(row.sizeX, 0.06f, row.sizeZ);
            Object.Destroy(plate.GetComponent<Collider>());
            SetMat(plate, baseColor);

            // 3) 低矮角桩：只勾出四角占地，不挡建筑视线（高度封顶 1 米）
            float t = Mathf.Max(0.12f, Mathf.Min(row.sizeX, row.sizeZ) * 0.04f);
            float hx = row.sizeX * 0.5f, hz = row.sizeZ * 0.5f, hy = Mathf.Min(row.sizeY, 1f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    AddBar(go.transform, new Vector3(sx * hx, hy * 0.5f, sz * hz), new Vector3(t, hy, t), frameColor);

            // 4) 悬浮名牌：正对镜头，写清楚这里以后放什么
            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(go.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, Mathf.Max(1.5f, hy + 0.6f), 0f);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.text = row.label + "（模型占位）";
            tm.fontSize = 42;
            tm.characterSize = 0.07f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = UITheme.C("pal.gold_soft");
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null && tm.font != null) mr.sharedMaterial = tm.font.material;
            var bb = labelGo.AddComponent<XiuXian.UI.Billboard>();
            bb.Init();

            Debug.Log($"[占位] {row.label} 线框占位（{row.sizeX}×{row.sizeY}×{row.sizeZ}）");
            return go;
        }

        static void AddBar(Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Bar";
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = scale;
            Object.Destroy(bar.GetComponent<Collider>());
            SetMat(bar, color);
        }

        static void SetMat(GameObject go, Color color)
        {
            var r = go.GetComponent<MeshRenderer>();
            if (r == null) return;
            var m = new Material(Shader.Find("Standard"));
            m.color = color;
            r.sharedMaterial = m;
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"占位 {AnchorTable.Count} 处 · 已生成 {built.Count}");
            foreach (var row in AnchorTable.All)
                sb.AppendLine($"{row.id} {row.label} ({row.x},{row.y},{row.z}) {row.sizeX}×{row.sizeY}×{row.sizeZ} 模型={(string.IsNullOrEmpty(row.modelPath) ? "未填（线框占位）" : row.modelPath)}");
            return sb.ToString();
        }
    }
}

