using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 地表贴图加载器：从 StreamingAssets/Maps/terrain 读真实地表贴图（png/jpg）。
    /// 文件名由 地图表_Map.csv 指定，换图只要改 CSV 或替换文件，不用重编译。
    /// 读不到就返回 null，调用处自动退回程序生成的噪点贴图。
    /// </summary>
    public static class MapSurface
    {
        public const string Dir = "Maps/terrain";

        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static string FullPath(string fileName)
        {
            return Path.Combine(Application.streamingAssetsPath, Dir, fileName.Trim());
        }

        /// <summary>按文件名载入（带缓存）；缺失/读失败返回 null</summary>
        public static Texture2D Load(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string key = fileName.Trim();
            if (key.Length == 0) return null;

            Texture2D hit;
            if (cache.TryGetValue(key, out hit)) return hit;

            string path = FullPath(key);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[地表贴图] 找不到 {Dir}/{key}（回退程序贴图）");
                cache[key] = null;
                return null;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!tex.LoadImage(bytes))
                {
                    Debug.LogWarning($"[地表贴图] 解码失败 {key}（回退程序贴图）");
                    Object.Destroy(tex);
                    cache[key] = null;
                    return null;
                }
                tex.name = "MapSurface_" + key;
                tex.wrapMode = TextureWrapMode.Repeat;   // 地形层是按 UV 平铺的
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 4;
                tex.Apply(true, false);
                cache[key] = tex;
                Debug.Log($"[地表贴图] 载入 {key}：{tex.width}×{tex.height}");
                return tex;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[地表贴图] 读 {key} 出错：{e.Message}");
                cache[key] = null;
                return null;
            }
        }

        public static void ClearCache()
        {
            foreach (var kv in cache) if (kv.Value != null) Object.Destroy(kv.Value);
            cache.Clear();
        }
    }
}
