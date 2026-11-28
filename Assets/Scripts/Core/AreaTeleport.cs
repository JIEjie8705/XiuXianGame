using UnityEngine;
using UnityEngine.SceneManagement;

namespace XiuXian.Core
{
    /// <summary>
    /// 区域传送点：靠近按 R 传送到另一个区域。
    /// 区域地面不再是单色平面，而是按 地图表_Map.csv 的外观配置生成的真实地形（起伏+贴图+植被）。
    /// </summary>
    public class AreaTeleport : MonoBehaviour
    {
        [Header("目标区域")]
        public string targetAreaName = "野外";
        public Vector3 targetPosition = new Vector3(10, 1, 0);
        public string areaDesc = "前往野外";

        [Header("旧配置（兜底用）")]
        public Color groundColor = XiuXian.Core.UITheme.C("ui.c029");

        [Header("地图外观（来自 地图表_Map.csv）")]
        public MapVisualConfig cfg = new MapVisualConfig();

        [Header("怪物 / Boss")]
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
            if (dist < XiuXian.Core.InteractTable.Dist("teleport_gate", 3f) && XiuXian.Core.KeyBindings.Down("Transfer"))
            {
                TeleportToNewScene();
            }
        }

        void TeleportToNewScene()
        {
            string sceneName = $"Map_{targetAreaName}";
            Scene scene = default(Scene);
            bool sceneExists = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).name == sceneName)
                {
                    scene = SceneManager.GetSceneAt(i);
                    sceneExists = true;
                    break;
                }
            }

            // 新手村就是主场景本身：不生成额外地形
            bool isHome = targetAreaName == "新手村";

            MapTerrain.Clear();
            if (isHome)
            {
                MapTerrain.SetMainGroundVisible(true);
                if (player != null) player.position = new Vector3(targetPosition.x, 1.1f, targetPosition.z);
                Debug.Log($"[传送] 回到 {targetAreaName}（主城地面）");
                return;
            }

            if (!sceneExists)
            {
                scene = SceneManager.CreateScene(sceneName);
                Debug.Log($"[场景] 创建新地图：{sceneName}");
            }

            var look = cfg ?? new MapVisualConfig();
            if (string.IsNullOrEmpty(look.mapId)) look.mapId = targetAreaName;

            // 区域地形放到离主城很远的地方（按表里入口X错开 400 米），
            // 这样子图有自己完整的一块地，不会和主城的 NPC/器台/传送柱叠在同一个坐标上。
            Vector3 areaCenter = new Vector3(Mathf.Abs(targetPosition.x) * 40f, 0f, 200f);

            MapTerrain.Build(look, areaCenter, scene);
            SpawnMobs(scene, areaCenter);

            if (player != null)
            {
                // 落点跟着地形表面走：地图尺寸/起伏/水面高度都能在表里改，不能再用固定的 2.5 米，
                // 否则水面高的图（寒潭）玩家会正好卡进地里，掉出世界被召回原点。
                Physics.SyncTransforms();
                float surfaceY = GroundY(areaCenter);
                player.position = new Vector3(areaCenter.x, surfaceY + 1.2f, areaCenter.z);
                Debug.Log($"[传送] 落点高度 {surfaceY:F2}（地形表面）");
            }
            Debug.Log($"[传送] {areaDesc}！地形按表生成（{look.biome}，起伏 {look.height} 米），区域中心 {areaCenter}");
        }

        /// <summary>区域怪物：仍用小圆柱表示，但落在真实地形表面上，不再悬空/埋土</summary>
        void SpawnMobs(Scene scene, Vector3 areaCenter)
        {
            for (int i = 0; i < mobCount; i++)
            {
                var mob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                mob.name = $"{scene.name}_{mobType}{i + 1}";
                float angle = i * (360f / Mathf.Max(1, mobCount)) * Mathf.Deg2Rad;
                var xz = new Vector3(areaCenter.x + Mathf.Cos(angle) * 6f, 0f, areaCenter.z + Mathf.Sin(angle) * 6f);
                mob.transform.position = new Vector3(xz.x, GroundY(xz) + 1.2f, xz.z);
                mob.transform.localScale = new Vector3(0.8f, 1.5f, 0.8f);
                if (scene.IsValid()) SceneManager.MoveGameObjectToScene(mob, scene);
                var mrend = mob.GetComponent<Renderer>();
                mrend.sharedMaterial = new Material(Shader.Find("Standard"));
                mrend.sharedMaterial.color = XiuXian.Core.UITheme.C("pal.fx_red");
            }

            if (!string.IsNullOrEmpty(bossName) && bossName != "无")
            {
                var boss = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                boss.name = $"{scene.name}_Boss_{bossName}";
                var xz = new Vector3(areaCenter.x, 0f, areaCenter.z - 7f);
                boss.transform.position = new Vector3(xz.x, GroundY(xz) + 2.2f, xz.z);
                boss.transform.localScale = new Vector3(1.5f, 3f, 1.5f);
                if (scene.IsValid()) SceneManager.MoveGameObjectToScene(boss, scene);
                var brend = boss.GetComponent<Renderer>();
                brend.sharedMaterial = new Material(Shader.Find("Standard"));
                brend.sharedMaterial.color = XiuXian.Core.UITheme.C("ui.c169");
            }
        }

        static float GroundY(Vector3 xz)
        {
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(xz.x, 60f, xz.z), Vector3.down, out hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return 0f;
        }

        void OnGUI()
        {
            if (player == null) return;
            float dist = Vector3.Distance(transform.position, player.position);
            if (dist > XiuXian.Core.InteractTable.Dist("teleport_gate", 3f)) return;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            var pos = cam.WorldToScreenPoint(transform.position);
            GUI.Label(new Rect(pos.x - 80, Screen.height - pos.y - 40, 160, 30),
                $"[R] {areaDesc}");
        }
    }
}
