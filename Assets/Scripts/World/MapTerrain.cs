using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace XiuXian.Core
{
    /// <summary>
    /// 地图外观配置：一张地图长什么样，全部来自 地图表_Map.csv（第 16 列起）。
    /// 老的单色 RGB 列（6~8）保留做低地底色兜底。
    /// </summary>
    public class MapVisualConfig
    {
        public string mapId = "MAP001";
        public string biome = "grassland";     // grassland / forest / snow / volcano
        public float size = 100f;              // 地形边长（米）
        public float height = 4f;              // 起伏高度（米），0 = 完全平坦
        public Color lowColor = new Color(0.35f, 0.55f, 0.30f);
        public Color highColor = new Color(0.45f, 0.58f, 0.30f);
        public int trees = 30;
        public int rocks = 15;
        public int grass = 60;
        public float water = -1f;              // 水面高度，< 0 表示没水

        // 真实地表贴图（StreamingAssets/Maps/terrain 下的文件名，来自 CSV 第 26~29 列）
        public string texLow = "";
        public string texDirt = "";
        public string texRock = "";
        public string texHigh = "";
        public float tile = 0f;                // 平铺倍数，0 = 用各层默认（14/13/11/15）

        public static float ParseF(string s, float fallback)
        {
            float v;
            return float.TryParse((s ?? "").Trim(), out v) ? v : fallback;
        }

        /// <summary>从 地图表_Map.csv 的一行解析（新列缺失时全部走默认值）</summary>
        public static MapVisualConfig FromCsvCols(string[] cols)
        {
            var c = new MapVisualConfig();
            if (cols == null || cols.Length == 0) return c;

            c.mapId = cols[0].Trim();
            if (cols.Length >= 9)
            {
                c.lowColor = new Color(ParseF(cols[6], 0.3f), ParseF(cols[7], 0.5f), ParseF(cols[8], 0.3f));
                c.highColor = c.lowColor;
            }
            if (cols.Length >= 25)
            {
                string b = cols[15].Trim().ToLower();
                if (!string.IsNullOrEmpty(b)) c.biome = b;
                c.size = ParseF(cols[16], 100f);
                c.height = ParseF(cols[17], 4f);
                c.highColor = new Color(ParseF(cols[18], c.lowColor.r), ParseF(cols[19], c.lowColor.g), ParseF(cols[20], c.lowColor.b));
                c.trees = Mathf.Max(0, (int)ParseF(cols[21], 30f));
                c.rocks = Mathf.Max(0, (int)ParseF(cols[22], 15f));
                c.grass = Mathf.Max(0, (int)ParseF(cols[23], 60f));
                c.water = ParseF(cols[24], -1f);
            }
            // 26 列起是真实地表贴图：低地 / 泥土 / 岩石 / 高处 / 平铺倍数
            if (cols.Length >= 30)
            {
                c.texLow = cols[25].Trim();
                c.texDirt = cols[26].Trim();
                c.texRock = cols[27].Trim();
                c.texHigh = cols[28].Trim();
                c.tile = ParseF(cols[29], 0f);
            }
            return c;
        }

        /// <summary>按地图ID从 地图表_Map.csv 捞一行（主城地面、按名字查地图时用）</summary>
        public static MapVisualConfig LoadMapRow(string mapId)
        {
            var fallback = new MapVisualConfig();
            fallback.mapId = mapId;
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "地图表_Map.csv");
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning("[地图] 找不到 地图表_Map.csv，外观走默认");
                    return fallback;
                }
                var lines = System.IO.File.ReadAllLines(path);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var cols = lines[i].Split(',');
                    if (cols.Length == 0) continue;
                    if (cols[0].Trim() == mapId) return FromCsvCols(cols);
                }
                Debug.LogWarning($"[地图] 表里没有 {mapId}，外观走默认");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[地图] 读表失败：{e.Message}");
            }
            return fallback;
        }
    }

    /// <summary>
    /// 程序化地形：按 CSV 的外观配置生成 Unity Terrain（起伏 + 四层地表贴图混合 + 树/石/草 + 水面 + 雾）。
    /// 不依赖美术资源，贴图也是程序生成的；有 Assets/Resources/Art/Terrain/grass.png 时优先用它做草地层。
    /// </summary>
    public static class MapTerrain
    {
        public const string RootPrefix = "MapTerrain_";
        const int HeightRes = 129;   // 高度图分辨率（2^n + 1）
        const int AlphaRes = 128;    // 地表混合图分辨率

        static readonly List<GameObject> built = new List<GameObject>();

        // 主城那块手搭的 Ground：一旦被 SetActive(false)，GameObject.Find 就找不到它了，
        // 所以这里缓存引用，回主城时还能把它开回来。
        static GameObject mainGround;
        static GameObject MainGround
        {
            get
            {
                if (mainGround == null) mainGround = GameObject.Find("Ground");
                return mainGround;
            }
        }

        static bool fogSaved;
        static bool fogOrigEnabled;
        static Color fogOrigColor;
        static float fogOrigDensity;
        static FogMode fogOrigMode;
        static Color fogOrigBg;

        // ==================== 对外接口 ====================

        /// <summary>按配置在场景里生成一整块地形；center 是地形中心（一般用传送落点）</summary>
        public static GameObject Build(MapVisualConfig cfg, Vector3 center, Scene scene)
        {
            if (cfg == null) return null;
            Clear();

            float sz = Mathf.Clamp(cfg.size, 40f, 300f);
            float hMax = Mathf.Max(0.4f, cfg.height);
            int seed = StableSeed(cfg.mapId + cfg.biome);

            // 水位高于「陆地基准」1 米时，地形外圈再下沉成环岛，水只在地图边缘露出来，
            // 避免一整块半透明水板把整张地图泡住（那看起来像个大圆盘）。
            float water = cfg.water;
            float landBase = water >= 0f ? water + 1f : 0f;
            float total = landBase + hMax + 0.8f;

            var td = new TerrainData();
            td.heightmapResolution = HeightRes;
            td.size = new Vector3(sz, total, sz);
            td.alphamapResolution = AlphaRes;

            // ---- 高度：多倍频噪声 + 中心压平（传送落点附近必须是平地，否则玩家会卡进土里） ----
            var heights = new float[HeightRes, HeightRes];
            for (int y = 0; y < HeightRes; y++)
            {
                for (int x = 0; x < HeightRes; x++)
                {
                    float u = x / (HeightRes - 1f);
                    float v = y / (HeightRes - 1f);
                    float n = Fbm(u, v, seed);
                    float dx = (u - 0.5f) * sz;
                    float dz = (v - 0.5f) * sz;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    float flat = Mathf.Clamp01((dist - 6f) / 8f);    // 6 米内全平（落点安全），14 米外全起伏

                    float world = landBase + n * flat * hMax;         // 陆地：永远高于水位
                    if (water >= 0f)
                    {
                        // 地图最外圈 18% 下沉到水面以下，形成环岛浅水
                        float rimR = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                        float rim = Mathf.Clamp01((rimR - 0.82f) / 0.18f);
                        world -= rim * (landBase + 0.6f);
                    }
                    heights[y, x] = Mathf.Clamp01(world / total);
                }
            }
            td.SetHeights(0, 0, heights);

            // ---- 四层地表：低地 / 泥土 / 岩石 / 高处 ----
            var palette = Palette(cfg);
            var grassTex = Resources.Load<Texture2D>("Art/Terrain/grass");
            // 优先用 CSV 指定的真实地表贴图；没有就退回程序生成的噪点贴图
            Texture2D t0 = MapSurface.Load(cfg.texLow);
            Texture2D t1 = MapSurface.Load(cfg.texDirt);
            Texture2D t2 = MapSurface.Load(cfg.texRock);
            Texture2D t3 = MapSurface.Load(cfg.texHigh);
            if (t0 == null && cfg.biome == "grassland") t0 = grassTex;

            float baseTile = cfg.tile > 0f ? cfg.tile : 0f;
            var layers = new TerrainLayer[4];
            layers[0] = MakeLayer(t0 != null ? t0 : MakeTex(palette[0], 0.55f, seed + 11), new Vector2(baseTile > 0f ? baseTile : 14f, baseTile > 0f ? baseTile : 14f));
            layers[1] = MakeLayer(t1 != null ? t1 : MakeTex(palette[1], 0.7f, seed + 22), new Vector2(baseTile > 0f ? baseTile : 13f, baseTile > 0f ? baseTile : 13f));
            layers[2] = MakeLayer(t2 != null ? t2 : MakeTex(palette[2], 0.9f, seed + 33), new Vector2(baseTile > 0f ? baseTile : 11f, baseTile > 0f ? baseTile : 11f));
            layers[3] = MakeLayer(t3 != null ? t3 : MakeTex(palette[3], 0.5f, seed + 44), new Vector2(baseTile > 0f ? baseTile : 15f, baseTile > 0f ? baseTile : 15f));
            td.terrainLayers = layers;

            // ---- 分层权重：按高度和坡度混（草地/林土/雪地打底，岩石只出现在真正的陡坡） ----
            float cellMeters = sz / (HeightRes - 1f);
            var alpha = new float[AlphaRes, AlphaRes, 4];
            for (int y = 0; y < AlphaRes; y++)
            {
                for (int x = 0; x < AlphaRes; x++)
                {
                    int hx = Mathf.Clamp(Mathf.RoundToInt(x / (AlphaRes - 1f) * (HeightRes - 1)), 0, HeightRes - 1);
                    int hy = Mathf.Clamp(Mathf.RoundToInt(y / (AlphaRes - 1f) * (HeightRes - 1)), 0, HeightRes - 1);
                    float hgt = (heights[hy, hx] * total - landBase) / Mathf.Max(0.4f, hMax); // 相对陆地基准的起伏，负=水面以下
                    float tan = SlopeAt(heights, hx, hy, total, cellMeters);
                    // 35° 以下算缓坡（tan 0.7），只有更陡的地方才逐步换成岩石，最多占七成，保证地表主色始终是 biome 底色
                    float rock = Mathf.Clamp01((tan - 0.55f) / 0.75f) * 0.7f;

                    float a0 = Mathf.Clamp01(1f - Mathf.Abs(hgt) * 2.0f);          // 低地
                    float a1 = Mathf.Clamp01(0.45f - Mathf.Abs(hgt - 0.28f) * 1.8f); // 泥土过渡带
                    float a3 = Mathf.Clamp01(hgt * 1.8f - 0.30f);                  // 高处
                    float a2 = rock;
                    float flat = 1f - rock;
                    a0 *= flat; a1 *= flat; a3 *= flat;

                    float sum = a0 + a1 + a2 + a3;
                    if (sum < 0.0001f) { a0 = 1f; sum = 1f; }
                    alpha[y, x, 0] = a0 / sum;
                    alpha[y, x, 1] = a1 / sum;
                    alpha[y, x, 2] = a2 / sum;
                    alpha[y, x, 3] = a3 / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);

            // ---- 生成 Terrain 对象 ----
            var go = Terrain.CreateTerrainGameObject(td);
            go.name = RootPrefix + cfg.mapId;
            go.transform.position = new Vector3(center.x - sz * 0.5f, 0f, center.z - sz * 0.5f);
            int groundLayer = LayerMask.NameToLayer("Ground");
            go.layer = groundLayer >= 0 ? groundLayer : 8;   // 放到 Ground 层，鼠标点击移动的射线能打中
            if (scene.IsValid()) SceneManager.MoveGameObjectToScene(go, scene);
            built.Add(go);

            // ---- 装饰：树 / 石 / 草 ----
            var decor = new GameObject("MapDecor_" + cfg.mapId);
            decor.transform.position = Vector3.zero;
            if (scene.IsValid()) SceneManager.MoveGameObjectToScene(decor, scene);
            built.Add(decor);

            var trunkMat = SolidMat(new Color(0.30f, 0.22f, 0.14f));
            var leafMat = SolidMat(palette[0] * 1.15f);
            var rockMat = SolidMat(new Color(0.46f, 0.45f, 0.42f));
            var grassMat = SolidMat(palette[0] * 1.35f);

            var rnd = new System.Random(seed);
            // 水里（低于水面）不种东西
            for (int i = 0; i < cfg.trees; i++)
                ScatterOne(td, go, sz, rnd, 10f, 0.8f, 1.6f, (pos, sc) =>
                {
                    if (water >= 0f && pos.y < water + 0.35f) return null;
                    return MakeTree(decor.transform, pos, sc, trunkMat, leafMat);
                });
            for (int i = 0; i < cfg.rocks; i++)
                ScatterOne(td, go, sz, rnd, 8f, 0.5f, 1.8f, (pos, sc) =>
                {
                    if (water >= 0f && pos.y < water + 0.2f) return null;
                    return MakeRock(decor.transform, pos, sc, rockMat);
                });
            for (int i = 0; i < cfg.grass; i++)
                ScatterOne(td, go, sz, rnd, 6f, 0.6f, 1.4f, (pos, sc) =>
                {
                    if (water >= 0f && pos.y < water + 0.3f) return null;
                    return MakeGrass(decor.transform, pos, sc, grassMat);
                });

            // ---- 水面（只在边缘环岛露出，不再是盖住整张图的半透明板） ----
            if (cfg.water >= 0f)
            {
                var waterGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
                waterGo.name = "MapWater_" + cfg.mapId;
                Object.Destroy(waterGo.GetComponent<Collider>());
                waterGo.transform.position = new Vector3(center.x, cfg.water, center.z);
                waterGo.transform.localScale = new Vector3(sz * 1.04f / 10f, 1f, sz * 1.04f / 10f);
                waterGo.GetComponent<Renderer>().sharedMaterial = WaterMat(new Color(0.22f, 0.42f, 0.52f), 0.5f);
                if (scene.IsValid()) SceneManager.MoveGameObjectToScene(waterGo, scene);
                built.Add(waterGo);
            }

            ApplyFog(cfg.biome);
            Debug.Log($"[地形] {cfg.mapId} 生成完成：{sz}×{sz} 米，起伏 {hMax} 米，树 {cfg.trees} / 石 {cfg.rocks} / 草 {cfg.grass}，样式 {cfg.biome}");
            return go;
        }

        /// <summary>清掉上一次生成的地形（切区域前调用）</summary>
        public static void Clear()
        {
            for (int i = 0; i < built.Count; i++)
                if (built[i] != null) Object.Destroy(built[i]);
            built.Clear();
            RestoreFog();
        }

        /// <summary>主城那块手搭的 Ground 显隐（区域地形自带碰撞，主城平面要收起来）</summary>
        public static void SetMainGroundVisible(bool visible)
        {
            var g = MainGround;
            if (g != null && g.activeSelf != visible) g.SetActive(visible);
        }

        /// <summary>给主城那块 Ground 换上更细的地表贴图（没有区域地形时也不至于是一块纯色）</summary>
        public static void DressMainGround(MapVisualConfig cfg)
        {
            var g = MainGround;
            if (g == null) return;
            var rend = g.GetComponent<Renderer>();
            if (rend == null) return;

            var pal = Palette(cfg ?? new MapVisualConfig());
            // 主城也用 CSV 指定的真实地表贴图（MAP001 新手村）
            var tex = cfg != null ? MapSurface.Load(cfg.texLow) : null;
            if (tex == null) tex = MakeTex(pal[0], 0.5f, StableSeed("main" + (cfg == null ? "" : cfg.biome)));
            var mat = new Material(Shader.Find("Standard"));
            mat.mainTexture = tex;
            float t = cfg != null && cfg.tile > 0f ? cfg.tile : 16f;
            mat.mainTextureScale = new Vector2(t, t);
            mat.color = Color.white;
            mat.SetFloat("_Glossiness", 0.12f);
            rend.sharedMaterial = mat;
        }

        // ==================== 高度 / 噪声 ====================

        static float Fbm(float u, float v, int seed)
        {
            float sum = 0f, amp = 1f, total = 0f;
            int period = 4;
            for (int o = 0; o < 4; o++)
            {
                sum += TileNoise(u, v, period, seed + o * 31) * amp;
                total += amp;
                amp *= 0.5f;
                period *= 2;
            }
            float n = sum / total;
            return Mathf.Clamp01(Mathf.Pow(n, 1.15f));
        }

        /// <summary>可平铺的 value noise：网格周期内循环，保证贴图和地形没有接缝</summary>
        static float TileNoise(float u, float v, int period, int seed)
        {
            float fx = u * period, fy = v * period;
            int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float a = Hash(Mod(ix, period), Mod(iy, period), seed);
            float b = Hash(Mod(ix + 1, period), Mod(iy, period), seed);
            float c = Hash(Mod(ix, period), Mod(iy + 1, period), seed);
            float d = Hash(Mod(ix + 1, period), Mod(iy + 1, period), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static int StableSeed(string key)
        {
            unchecked
            {
                int h = 1000003;
                for (int i = 0; i < key.Length; i++) h = h * 31 + key[i];
                return h & 0x7FFFFFFF;
            }
        }

        /// <summary>
        /// 真实坡度（近似 tan 值）：相邻两格归一化高差 × 地形总高 = 米，再除以两格的水平距离（米）。
        /// 这样不同尺寸/不同起伏的地图算出来的坡度是可比的，不会被固定的放大系数一路顶到饱和。
        /// </summary>
        static float SlopeAt(float[,] h, int hx, int hy, float worldHeight, float cellMeters)
        {
            int n = h.GetLength(0);
            int x0 = Mathf.Clamp(hx - 1, 0, n - 1), x1 = Mathf.Clamp(hx + 1, 0, n - 1);
            int y0 = Mathf.Clamp(hy - 1, 0, n - 1), y1 = Mathf.Clamp(hy + 1, 0, n - 1);
            float dX = Mathf.Abs(h[hy, x1] - h[hy, x0]);
            float dY = Mathf.Abs(h[y1, hx] - h[y0, hx]);
            float run = Mathf.Max(0.001f, cellMeters * 2f);
            float dh = (dX + dY) * worldHeight;   // 米
            return dh / run;                      // tan(坡角)
        }

        // ==================== 材质 / 贴图 ====================

        static Color[] Palette(MapVisualConfig cfg)
        {
            switch (cfg.biome)
            {
                case "snow":
                    return new[] { new Color(0.84f, 0.87f, 0.90f), new Color(0.60f, 0.58f, 0.55f), new Color(0.44f, 0.46f, 0.50f), new Color(0.96f, 0.98f, 1.00f) };
                case "volcano":
                    return new[] { new Color(0.24f, 0.16f, 0.13f), new Color(0.33f, 0.22f, 0.17f), new Color(0.19f, 0.17f, 0.17f), new Color(0.78f, 0.30f, 0.10f) };
                case "forest":
                    return new[] { new Color(0.20f, 0.34f, 0.17f), new Color(0.29f, 0.24f, 0.15f), new Color(0.35f, 0.35f, 0.31f), new Color(0.25f, 0.41f, 0.20f) };
                default:
                    Color low = cfg.lowColor;
                    return new[] { low, new Color(low.r * 0.78f, low.g * 0.72f, low.b * 0.66f), new Color(0.42f, 0.40f, 0.36f), cfg.highColor };
            }
        }

        static TerrainLayer MakeLayer(Texture2D tex, Vector2 tile)
        {
            var l = new TerrainLayer();
            l.diffuseTexture = tex;
            l.tileSize = tile;
            l.smoothness = 0.06f;
            l.metallic = 0f;
            return l;
        }

        static Texture2D MakeTex(Color baseCol, float contrast, int seed)
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float u = x / (S - 1f), v = y / (S - 1f);
                    float n1 = TileNoise(u, v, 8, seed);
                    float n2 = TileNoise(u, v, 32, seed + 7);
                    float n3 = TileNoise(u, v, 64, seed + 13);
                    float n = n1 * 0.55f + n2 * 0.30f + n3 * 0.15f;
                    float d = (n - 0.5f) * 2f * contrast;
                    var c = baseCol * (1f + d);
                    c.r += (n3 - 0.5f) * 0.05f;
                    c.g += (n2 - 0.5f) * 0.04f;
                    c.b += (n1 - 0.5f) * 0.04f;
                    c.a = 1f;
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 6;
            tex.Apply(true);
            return tex;
        }

        static Material SolidMat(Color c)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = c;
            m.SetFloat("_Glossiness", 0.08f);
            return m;
        }

        static Material WaterMat(Color tint, float alpha)
        {
            var m = new Material(Shader.Find("Standard"));
            var c = new Color(0.16f, 0.34f, 0.46f, alpha);
            m.color = c;
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.SetFloat("_Glossiness", 0.6f);
            return m;
        }

        // ==================== 装饰 ====================

        delegate GameObject DecorFactory(Vector3 pos, float scale);

        static void ScatterOne(TerrainData td, GameObject terrainGo, float sz, System.Random rnd, float keepCenter, float minSc, float maxSc, DecorFactory make)
        {
            for (int guard = 0; guard < 12; guard++)
            {
                float u = (float)rnd.NextDouble();
                float v = (float)rnd.NextDouble();
                float dx = (u - 0.5f) * sz, dz = (v - 0.5f) * sz;
                if (Mathf.Sqrt(dx * dx + dz * dz) < keepCenter) continue;   // 落点附近不挡路

                float y = td.GetInterpolatedHeight(u, v);
                var basePos = terrainGo.transform.position;
                var pos = new Vector3(basePos.x + u * sz, basePos.y + y, basePos.z + v * sz);
                float sc = Mathf.Lerp(minSc, maxSc, (float)rnd.NextDouble());
                make(pos, sc);
                return;
            }
        }

        static GameObject MakeTree(Transform parent, Vector3 pos, float scale, Material trunk, Material leaf)
        {
            var root = new GameObject("Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            root.transform.localScale = Vector3.one;

            var t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            t.name = "Trunk";
            t.transform.SetParent(root.transform, false);
            t.transform.localPosition = new Vector3(0f, 1.15f * scale, 0f);
            t.transform.localScale = new Vector3(0.17f * scale, 1.15f * scale, 0.17f * scale);
            Object.Destroy(t.GetComponent<Collider>());
            var tre = t.GetComponent<Renderer>();
            tre.sharedMaterial = trunk;

            for (int i = 0; i < 3; i++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                c.name = "Crown" + i;
                c.transform.SetParent(root.transform, false);
                c.transform.localPosition = new Vector3(0f, (2.25f + i * 0.62f) * scale, 0f);
                float w = (1.35f - i * 0.28f) * scale;
                c.transform.localScale = new Vector3(w, (1.0f - i * 0.12f) * scale, w);
                Object.Destroy(c.GetComponent<Collider>());
                c.GetComponent<Renderer>().sharedMaterial = leaf;
            }
            return root;
        }

        static GameObject MakeRock(Transform parent, Vector3 pos, float scale, Material mat)
        {
            var rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.name = "Rock";
            rock.transform.SetParent(parent, false);
            rock.transform.position = pos + new Vector3(0f, 0.22f * scale, 0f);
            rock.transform.rotation = Quaternion.Euler(Random.Range(-18f, 18f), Random.Range(0f, 360f), Random.Range(-14f, 14f));
            rock.transform.localScale = new Vector3(0.9f * scale, 0.5f * scale, 1.1f * scale);
            Object.Destroy(rock.GetComponent<Collider>());
            rock.GetComponent<Renderer>().sharedMaterial = mat;
            return rock;
        }

        static GameObject MakeGrass(Transform parent, Vector3 pos, float scale, Material mat)
        {
            var g = new GameObject("Grass");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            for (int i = 0; i < 3; i++)
            {
                var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = "Blade";
                blade.transform.SetParent(g.transform, false);
                blade.transform.localPosition = new Vector3(Random.Range(-0.18f, 0.18f) * scale, 0.26f * scale, Random.Range(-0.18f, 0.18f) * scale);
                blade.transform.localRotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
                blade.transform.localScale = new Vector3(0.06f * scale, 0.52f * scale, 0.06f * scale);
                Object.Destroy(blade.GetComponent<Collider>());
                blade.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return g;
        }

        // ==================== 氛围 ====================

        static void ApplyFog(string biome)
        {
            var cam = UnityEngine.Camera.main;
            if (!fogSaved)
            {
                fogOrigEnabled = RenderSettings.fog;
                fogOrigColor = RenderSettings.fogColor;
                fogOrigDensity = RenderSettings.fogDensity;
                fogOrigMode = RenderSettings.fogMode;
                if (cam != null) fogOrigBg = cam.backgroundColor;
                fogSaved = true;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Color sky;
            switch (biome)
            {
                case "snow":
                    sky = new Color(0.82f, 0.88f, 0.95f);
                    RenderSettings.fogDensity = 0.012f;
                    break;
                case "volcano":
                    sky = new Color(0.38f, 0.18f, 0.12f);
                    RenderSettings.fogDensity = 0.016f;
                    break;
                case "forest":
                    sky = new Color(0.26f, 0.36f, 0.27f);
                    RenderSettings.fogDensity = 0.011f;
                    break;
                default:
                    sky = new Color(0.63f, 0.74f, 0.84f);
                    RenderSettings.fogDensity = 0.006f;
                    break;
            }
            RenderSettings.fogColor = sky;
            if (cam != null) cam.backgroundColor = sky;   // 远景不再是一块突兀的灰底
        }

        static void RestoreFog()
        {
            if (!fogSaved) return;
            RenderSettings.fog = fogOrigEnabled;
            RenderSettings.fogColor = fogOrigColor;
            RenderSettings.fogDensity = fogOrigDensity;
            RenderSettings.fogMode = fogOrigMode;
            var cam = UnityEngine.Camera.main;
            if (cam != null) cam.backgroundColor = fogOrigBg;
            fogSaved = false;
        }
    }
}


