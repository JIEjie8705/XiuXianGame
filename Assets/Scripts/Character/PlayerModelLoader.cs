using System.Collections.Generic;
using System.Text;
using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Character
{
    /// <summary>
    /// 玩家外观统一入口：按职业加载 3D 模型，并把原来的胶囊体/贴图全部隐藏。
    /// 幂等——已有模型就复用，多余的旧模型会被清掉，不会出现"胶囊体+模型"或"模型叠模型"。
    /// </summary>
    public class PlayerModelLoader : MonoBehaviour
    {
        /// <summary>排障开关：打开后把玩家下所有 Renderer 的开关状态写到 persistentDataPath/player_model_diag.log</summary>
        public static bool DiagEnabled = false;

        void Start()
        {
            Apply(gameObject);
        }

        /// <summary>确保玩家有职业模型，且只显示模型、不显示胶囊体。</summary>
        public static GameObject Apply(GameObject playerRoot)
        {
            if (playerRoot == null) return null;
            Transform root = playerRoot.transform;

            var st = playerRoot.GetComponent<CharacterStats>();
            string wantClass = (st != null && st.profile != null) ? st.profile.GetClassName() : "剑修";
            string wantName = "PlayerModel_" + wantClass;   // 名字里带职业，用来判断"该不该换模型"

            // 1. 收集所有历史遗留的模型子物体（PlayerModel / PlayerModel_xxx / jianxiu / PlayerJianxiu），只留一份
            var found = new List<Transform>();
            foreach (Transform child in root)
            {
                if (child.name.StartsWith("PlayerModel") || child.name == "jianxiu" || child.name == "PlayerJianxiu")
                    found.Add(child);
            }

            GameObject model = null;
            if (found.Count > 0)
            {
                model = found[0].gameObject;
                for (int i = 1; i < found.Count; i++)
                {
                    Debug.Log($"[玩家模型] 清理重复模型 {found[i].name}");
                    Object.Destroy(found[i].gameObject);
                }
                // 职业变了就必须换模型：剑修/法师/医师是三个不同的 fbx，不能沿用
                if (model.name != wantName)
                {
                    Debug.Log($"[玩家模型] 职业变化，替换模型：{model.name} → {wantName}");
                    Object.Destroy(model);
                    model = null;
                }
            }

            // 2. 没有模型（或职业变了）就按职业加载一个
            if (model == null)
            {
                string path = GetModelPathByClass(playerRoot);
                GameObject prefab = LoadModelAsset(path);
                if (prefab != null)
                {
                    model = Object.Instantiate(prefab, root);
                    model.name = wantName;
                    model.transform.localPosition = new Vector3(0f, -1f, 0f);
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = Vector3.one * 200f;
                    var rb = model.GetComponent<Rigidbody>();
                    if (rb != null) Object.Destroy(rb);
                    var col = model.GetComponent<Collider>();
                    if (col != null) Object.Destroy(col);
                    Debug.Log($"[玩家模型] 已加载 {path}（职业 {wantClass}）");
                }
                else
                {
                    Debug.LogWarning($"[玩家模型] 没找到模型文件: {path}");
                }
            }

            // 3. 模型上的渲染器全部打开
            if (model != null)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    r.enabled = true;
            }

            // 4. 玩家本体以及子物体里除模型之外的所有渲染器全部关掉（胶囊体/贴图都在这里被隐藏）
            //    但换装外观 EquipmentOverlay 必须留着，否则重载模型时穿着的衣服兵器会被一起隐藏
            Transform overlay = root.Find(EquipmentVisuals.OverlayName);
            int hidden = 0;
            foreach (var r in playerRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (model != null && r.transform.IsChildOf(model.transform)) continue;
                if (overlay != null && r.transform.IsChildOf(overlay)) continue;
                if (r.enabled) { r.enabled = false; hidden++; }
            }

            Debug.Log($"[玩家模型] 外观收敛：模型={(model == null ? "无" : model.name)}，隐藏本体渲染器 {hidden} 个");
            if (DiagEnabled) WriteDiag(playerRoot, model);
            return model;
        }

        static void WriteDiag(GameObject playerRoot, GameObject model)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine($"=== Apply {System.DateTime.Now:HH:mm:ss} player={playerRoot.name} model={(model == null ? "无" : model.name)}");
                foreach (var r in playerRoot.GetComponentsInChildren<Renderer>(true))
                {
                    string rel = r.transform == playerRoot.transform
                        ? "(self)"
                        : RelPath(r.transform, playerRoot.transform);
                    string shader = r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-";
                    sb.AppendLine($"  {(r.enabled ? "ON " : "off")} {r.GetType().Name} @ {rel} shader={shader}");
                }
                foreach (var c in playerRoot.GetComponentsInChildren<Collider>(true))
                    sb.AppendLine($"  collider {c.GetType().Name} @ {(c.transform == playerRoot.transform ? "(self)" : RelPath(c.transform, playerRoot.transform))}");
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(Application.persistentDataPath, "player_model_diag.log"), sb.ToString());
            }
            catch (System.Exception e) { Debug.LogWarning($"[玩家模型] 诊断写入失败: {e.Message}"); }
        }

        static string RelPath(Transform t, Transform root)
        {
            var parts = new List<string>();
            while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }

        static GameObject LoadModelAsset(string path)
        {
            // 优先走 Resources（打包后也能用），编辑器下再回退 AssetDatabase
            var res = Resources.Load<GameObject>("Characters/" + System.IO.Path.GetFileNameWithoutExtension(path));
            if (res != null) return res;
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
            return null;
#endif
        }

        /// <summary>根据玩家职业取模型路径（优先 职业表_Class.csv 的「模型路径」列）</summary>
        static string GetModelPathByClass(GameObject playerRoot)
        {
            var stats = playerRoot.GetComponent<CharacterStats>();
            var cls = (stats != null && stats.profile != null) ? stats.profile.characterClass : CharacterClass.Swordsman;

            var row = XiuXian.Data.ClassTable.ByEnumName(cls.ToString());
            if (row != null && !string.IsNullOrEmpty(row.modelPath)) return row.modelPath;

            switch (cls)
            {
                case CharacterClass.Mage: return "Assets/Art/Characters/fashi.fbx";
                case CharacterClass.Alchemist: return "Assets/Art/Characters/yishi.fbx";
                default: return "Assets/Art/Characters/jianxiu.fbx";
            }
        }
    }
}
