using UnityEngine;
using UnityEngine.SceneManagement;

namespace XiuXian.Core
{
    /// <summary>
    /// 新地图生成器：运行时动态创建新场景
    /// </summary>
    public class NewMapGenerator : MonoBehaviour
    {
        public static NewMapGenerator Instance;

        void Awake()
        {
            Instance = this;
        }

        /// <summary>
        /// 创建一个新地图场景，返回场景名
        /// </summary>
        public string CreateNewMap(string mapName)
        {
            var scene = SceneManager.CreateScene(mapName);
            Debug.Log($"[地图] 创建新场景：{mapName}");
            // 在新场景里生成地面和装饰
            GenerateMapContent(mapName);
            return mapName;
        }

        void GenerateMapContent(string mapName)
        {
            // 生成地面
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = $"{mapName}_地面";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(10f, 1f, 10f);
            var grend = ground.GetComponent<Renderer>();
            grend.sharedMaterial = new Material(Shader.Find("Standard"));
            grend.sharedMaterial.color = new Color(0.3f, 0.5f, 0.3f);
            // 生成几个装饰圆柱
            for (int i = 0; i < 5; i++)
            {
                var deco = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                deco.name = $"{mapName}_装饰{i+1}";
                float angle = i * 72f * Mathf.Deg2Rad;
                deco.transform.position = new Vector3(Mathf.Cos(angle)*5f, 1f, Mathf.Sin(angle)*5f);
                deco.transform.localScale = new Vector3(0.5f, 2f, 0.5f);
                var drend = deco.GetComponent<Renderer>();
                drend.sharedMaterial = new Material(Shader.Find("Standard"));
                drend.sharedMaterial.color = new Color(0.5f, 0.3f, 0.2f);
            }
        }

        /// <summary>
        /// 传送玩家到指定场景
        /// </summary>
        public void TeleportToMap(string mapName, Vector3 position)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                // 如果场景还没创建，先创建
                bool sceneExists = false;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    if (SceneManager.GetSceneAt(i).name == mapName)
                    {
                        sceneExists = true;
                        break;
                    }
                }
                if (!sceneExists) CreateNewMap(mapName);
                player.transform.position = position;
                Debug.Log($"[传送] 传送到 {mapName}！");
            }
        }
    }
}
