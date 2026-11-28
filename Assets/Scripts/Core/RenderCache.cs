using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 材质缓存：同色同 shader 只造一份 Material，全局共享。
    /// 之前每只怪/每个掉落/每次重生都 new Material，几百次实例化既吃内存
    /// 又让合批失效。这里统一走缓存，颜色按两位小数归一化，避免色差爆表。
    /// 注意：返回的是共享材质，调用方只读不写（要改颜色请传新颜色拿新材质）。
    /// </summary>
    public static class RenderCache
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Shader stdShader;
        static Shader additiveShader;

        public static int Count => cache.Count;

        static Shader Standard
        {
            get
            {
                if (stdShader == null) stdShader = Shader.Find("Standard");
                if (stdShader == null) stdShader = Shader.Find("Sprites/Default");
                return stdShader;
            }
        }

        static Shader AdditiveShader
        {
            get
            {
                if (additiveShader == null) additiveShader = Shader.Find("Legacy Shaders/Particles/Additive");
                if (additiveShader == null) additiveShader = Shader.Find("Sprites/Default");
                return additiveShader;
            }
        }

        static string Key(string kind, Color c)
        {
            return string.Format("{0}|{1:F2}|{2:F2}|{3:F2}|{4:F2}", kind, c.r, c.g, c.b, c.a);
        }

        /// <summary>不透明/半透明实色（Standard）</summary>
        public static Material Solid(Color c)
        {
            string k = Key("solid", c);
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Standard);
            m.color = c;
            cache[k] = m;
            return m;
        }

        /// <summary>加色发光（光柱/光圈），带 _TintColor 兼容</summary>
        public static Material Additive(Color c)
        {
            string k = Key("add", c);
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(AdditiveShader);
            m.color = c;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
            cache[k] = m;
            return m;
        }

        /// <summary>带自发光（掉落物本体）</summary>
        public static Material Emissive(Color c)
        {
            string k = Key("emi", c);
            if (cache.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Standard);
            m.color = c;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 0.8f);
            cache[k] = m;
            return m;
        }

        /// <summary>一次性清空（场景切换/退出 Play 时调用，防止材质泄漏）</summary>
        public static void Clear()
        {
            cache.Clear();
        }
    }
}
