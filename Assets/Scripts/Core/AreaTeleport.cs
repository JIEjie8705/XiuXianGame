using UnityEngine;
using UnityEngine.SceneManagement;

namespace XiuXian.Core
{
    /// <summary>
    /// 区域传送点：靠近按R传送到另一个独立场景
    /// </summary>
    public class AreaTeleport : MonoBehaviour
    {
        public string targetAreaName = "野外";
        public Vector3 targetPosition = new Vector3(10, 1, 0);
        public string areaDesc = "前往野外";
        public Color groundColor = new Color(0.3f, 0.5f, 0.3f);
        public string mobType = "野狼";
        public int mobCount = 5;
        public string bossName = "野狼王";
        public string npcList = "无";
        public string gatherList = "灵木";
        private Transform player;

        void Update()
        {
            if (player == null)
            {
                var pgo = GameObject.FindGameObjectWithTag("Player");
                if (pgo != null) player = pgo.transform;
                return;
            }
            float dist = Vector3.Distance(transform.position, player.position);
            if (dist < 3f && Input.GetKeyDown(KeyCode.R))
            {
                TeleportToNewScene();
            }
        }

        void TeleportToNewScene()
        {
            string sceneName = $"Map_{targetAreaName}";
            bool sceneExists = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).name == sceneName)
                {
                    sceneExists = true;
                    break;
                }
            }
            if (!sceneExists)
            {
                var newScene = SceneManager.CreateScene(sceneName);
                GenerateMapContent(newScene);
                Debug.Log($"[场景] 创建新地图：{sceneName}");
            }
            player.position = targetPosition;
            Debug.Log($"[传送] {areaDesc}！");
        }

        void GenerateMapContent(Scene scene)
        {
            // 地面（颜色从CSV读）
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = $"{scene.name}_地面";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(10f, 1f, 10f);
            SceneManager.MoveGameObjectToScene(ground, scene);
            var grend = ground.GetComponent<Renderer>();
            grend.sharedMaterial = new Material(Shader.Find("Standard"));
            grend.sharedMaterial.color = groundColor;
            // 小怪（红色圆柱）
            for (int i = 0; i < mobCount; i++)
            {
                var mob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                mob.name = $"{scene.name}_{mobType}{i+1}";
                float angle = i * (360f / mobCount) * Mathf.Deg2Rad;
                mob.transform.position = new Vector3(Mathf.Cos(angle)*5f, 1f, Mathf.Sin(angle)*5f);
                mob.transform.localScale = new Vector3(0.8f, 1.5f, 0.8f);
                SceneManager.MoveGameObjectToScene(mob, scene);
                var mrend = mob.GetComponent<Renderer>();
                mrend.sharedMaterial = new Material(Shader.Find("Standard"));
                mrend.sharedMaterial.color = new Color(0.8f, 0.2f, 0.2f);
            }
            // Boss（大紫色圆柱）
            if (!string.IsNullOrEmpty(bossName) && bossName != "无")
            {
                var boss = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                boss.name = $"{scene.name}_Boss_{bossName}";
                boss.transform.position = new Vector3(0, 1.5f, -5f);
                boss.transform.localScale = new Vector3(1.5f, 3f, 1.5f);
                SceneManager.MoveGameObjectToScene(boss, scene);
                var brend = boss.GetComponent<Renderer>();
                brend.sharedMaterial = new Material(Shader.Find("Standard"));
                brend.sharedMaterial.color = new Color(0.5f, 0.2f, 0.8f);
            }
        }

        void OnGUI()
        {
            if (player == null) return;
            float dist = Vector3.Distance(transform.position, player.position);
            if (dist > 3f) return;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            var pos = cam.WorldToScreenPoint(transform.position);
            GUI.Label(new Rect(pos.x - 80, Screen.height - pos.y - 40, 160, 30),
                $"[R] {areaDesc}");
        }
    }
}
