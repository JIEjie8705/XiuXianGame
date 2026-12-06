using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 怪物生成工厂：统一负责"有 fbx 就加载模型、没有就用胶囊占位"
    /// 名字 → 模型路径 / 体型倍率 全部来自 角色表_Character.csv
    /// 模型会按真实包围盒自动缩放到目标身高，并让脚底贴地
    /// </summary>
    public static class MonsterFactory
    {
        /// <summary>目标身高（米），角色表体型倍率=1.0 时的身高</summary>
        public static float targetHeight = 1.9f;

        /// <summary>按角色名取模型路径，没配返回空（空 = 生成胶囊占位）</summary>
        public static string GetModelPath(string monsterName)
        {
            if (string.IsNullOrEmpty(monsterName)) return null;
            string tabled = CharacterTable.GetModelPath(monsterName);
            return string.IsNullOrEmpty(tabled) ? null : tabled;
        }

        /// <summary>
        /// 生成一个怪物 GameObject（已挂好视觉，但还没挂 CharacterStats / MonsterAI）
        /// </summary>
        /// <param name="monsterName">怪物名，用于匹配 CSV 模型路径</param>
        /// <param name="fallbackColor">找不到模型时占位体的颜色</param>
        /// <param name="pos">生成位置</param>
        public static GameObject Create(string monsterName, Color fallbackColor, Vector3 pos, float heightOverride = 0f)
        {
            // 体型倍率来自角色表：1.0 = 标准身高 1.9 米，Boss 一般配 1.7~2.2
            float targetH = heightOverride > 0f
                ? heightOverride
                : targetHeight * CharacterTable.GetBodyScale(monsterName);
            string modelPath = GetModelPath(monsterName);

            // 落到真实地面，避免模型悬空或陷地
            pos = SnapToGround(pos);

            // ---- 1. 尝试加载 fbx 模型 ----
            GameObject modelPrefab = null;
            if (!string.IsNullOrEmpty(modelPath))
            {
                modelPrefab = LoadModel(modelPath);
            }

            GameObject root = null;
            if (modelPrefab != null)
            {
                root = new GameObject(monsterName);
                root.transform.position = pos;

                var model = Object.Instantiate(modelPrefab, root.transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                // 去掉模型自带的物理组件，避免和 AI 的刚体打架
                foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rb);
                foreach (var col in model.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);

                FitModel(model, root.transform.position, targetH);

                // 【关键】模型自带的碰撞体已经删掉了，根节点必须自己补一个，
                // 否则后面挂上的 Rigidbody 没有支撑，会直接穿地掉出地图。
                var cap = root.AddComponent<CapsuleCollider>();
                cap.height = Mathf.Max(0.5f, targetH);
                cap.radius = Mathf.Max(0.15f, targetH * 0.25f);
                cap.center = new Vector3(0f, cap.height * 0.5f, 0f);

                Debug.Log($"[怪物工厂] {monsterName} 使用模型 {modelPath}");
            }
            else
            {
                // ---- 2. 有外观表配置的，拼一个程序化人形（修士/妖兵/幽魂），比胶囊占位耐看 ----
                root = XiuXian.World.ProceduralCharacter.Build(monsterName, targetH);
                if (root != null)
                {
                    root.name = monsterName;
                    root.transform.position = pos;
                    Debug.Log($"[怪物工厂] {monsterName} 无 fbx，使用程序化外观（外观表_Appearance.csv）");
                }
                else
                {
                    // ---- 3. 都没配：退回胶囊占位 ----
                    root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    root.name = monsterName;
                    root.transform.localScale = new Vector3(0.8f, 1.1f, 0.8f);
                    // Unity 胶囊原点在几何中心（原始高 2），直接摆在地面高度会让下半身陷进地里；
                    // 抬高半个身高（1 × 缩放 Y）让脚底正好落在地面上
                    root.transform.position = pos + Vector3.up * (1f * root.transform.localScale.y);

                    var rend = root.GetComponent<Renderer>();
                    if (rend != null)
                        rend.sharedMaterial = XiuXian.Core.RenderCache.Solid(fallbackColor);
                    if (!string.IsNullOrEmpty(modelPath))
                        Debug.LogWarning($"[怪物工厂] {monsterName} 模型加载失败，用占位体: {modelPath}");
                }
            }

            root.tag = "Monster";
            return root;
        }

        /// <summary>下落一条射线找地面高度（跳过其他角色，避免站到别的怪头上）</summary>
        private static Vector3 SnapToGround(Vector3 pos)
        {
            var hits = Physics.RaycastAll(pos + Vector3.up * 3f, Vector3.down, 12f);
            float best = float.MinValue;
            bool found = false;
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                // 跳过角色/NPC 的碰撞体，只认真实地表
                if (h.collider.GetComponentInParent<XiuXian.Character.CharacterStats>() != null) continue;
                if (!found || h.point.y > best) { best = h.point.y; found = true; }
            }
            if (found) return new Vector3(pos.x, best, pos.z);
            return pos;
        }

        /// <summary>把模型等比缩放到目标身高，并让脚底落在 root 位置</summary>
        private static void FitModel(GameObject model, Vector3 rootPos, float targetH)
        {
            var bounds = new Bounds();
            bool has = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!has || bounds.size.y <= 0.001f)
            {
                Debug.LogWarning("[怪物工厂] 模型没有可用网格，保持原样");
                return;
            }

            float factor = targetH / bounds.size.y;
            if (factor <= 0f || float.IsNaN(factor) || float.IsInfinity(factor)) factor = 1f;

            // 限制一下极端值，避免某些源文件单位离谱导致模型变成针尖
            factor = Mathf.Clamp(factor, 0.001f, 1000f);
            // 【关键】必须乘在模型原本的缩放上，不能直接赋值。
            // fbx 导入后根节点常带 0.01 之类的导入缩放，直接赋值会把模型放大几十上百倍。
            Vector3 curScale = model.transform.localScale;
            model.transform.localScale = curScale * factor;

            // 缩放是绕 root 位置进行的，所以脚底偏移按同比例换算
            float newMinY = rootPos.y + (bounds.min.y - rootPos.y) * factor;
            model.transform.position += new Vector3(0f, rootPos.y - newMinY, 0f);

            // 复测一次：确认缩放后模型真的落在 root 脚下、高度对得上
            var after = new Bounds();
            bool hasAfter = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!hasAfter) { after = r.bounds; hasAfter = true; }
                else after.Encapsulate(r.bounds);
            }
            if (hasAfter)
                Debug.Log($"[怪物工厂] 缩放后 高={after.size.y:F2}m 底={after.min.y:F2} 中心XZ=({after.center.x:F1},{after.center.z:F1}) 根=({rootPos.x:F1},{rootPos.z:F1})");

            Debug.Log($"[怪物工厂] 模型原始高 {bounds.size.y:F2} → 缩放 {factor:F4} 倍，目标高 {targetH:F1}");
        }

        /// <summary>加载 fbx。编辑器里走 AssetDatabase，打包后走 Resources 兜底</summary>
        private static GameObject LoadModel(string modelPath)
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (prefab != null) return prefab;
#endif
            // 打包/找不到时的兜底：把 fbx 放到 Resources 目录即可按文件名加载
            if (!string.IsNullOrEmpty(modelPath))
            {
                string fileName = System.IO.Path.GetFileNameWithoutExtension(modelPath);
                var fromRes = Resources.Load<GameObject>(fileName);
                if (fromRes != null) return fromRes;
            }
            return null;
        }
    }
}
