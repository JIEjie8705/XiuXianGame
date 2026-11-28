using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 副本入口：靠近按R进入副本（传送到副本区域）
    /// </summary>
    public class DungeonEntrance : MonoBehaviour
    {
        public string dungeonId;
        public string dungeonName;
        public int reqLevel;
        public int mobCount = 5;
        public string bossName = "Boss";
        public string dropTableId = "";
        public long rewardExp = 100;
        public long rewardGold = 50;
        private Transform player;

        void Start()
        {
            var pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo != null) player = pgo.transform;
        }

        void Update()
        {
            if (player == null)
            {
                var pgo = GameObject.FindGameObjectWithTag("Player");
                if (pgo != null) player = pgo.transform;
                return;
            }
            float dist = Vector3.Distance(transform.position, player.position);
            if (dist < XiuXian.Core.InteractTable.Dist("dungeon_gate", 3f) && XiuXian.Core.KeyBindings.Down("Transfer"))
            {
                EnterDungeon();
            }
        }

        void OnGUI()
        {
            if (player == null) return;
            float dist = Vector3.Distance(transform.position, player.position);
            if (dist > XiuXian.Core.InteractTable.Dist("dungeon_gate", 3f)) return;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            var pos = cam.WorldToScreenPoint(transform.position);
            GUI.Label(new Rect(pos.x - 80, Screen.height - pos.y - 40, 160, 30),
                $"[R] 进入 {dungeonName} (需{reqLevel}级)");
        }

        void EnterDungeon()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                // 传送到副本区域
                player.transform.position = transform.position + Vector3.back * 3f;
                Debug.Log($"[副本] 进入 {dungeonName}！");
                // 刷怪：在副本周围生成5只小怪+1个Boss
                SpawnMonsters(player.transform.position);
            }
        }

        void SpawnMonsters(Vector3 center)
        {
            // 小怪：按CSV配置数量生成
            for (int i = 0; i < mobCount; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                float angle = i * (360f / mobCount) * Mathf.Deg2Rad;
                float r = 3f;
                go.transform.position = center + new Vector3(Mathf.Cos(angle)*r, 0.5f, Mathf.Sin(angle)*r);
                go.transform.localScale = new Vector3(0.8f, 1.2f, 0.8f);
                go.name = $"{dungeonName}_小怪{i+1}";
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = new Material(Shader.Find("Standard"));
                rend.sharedMaterial.color = XiuXian.Core.UITheme.C("pal.fx_red");
            }
            // Boss：用CSV配置的名字
            var boss = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            boss.transform.position = center + Vector3.forward * 4f;
            boss.transform.localScale = new Vector3(1.5f, 2f, 1.5f);
            boss.name = $"{dungeonName}_{bossName}";
            var brend = boss.GetComponent<Renderer>();
            brend.sharedMaterial = new Material(Shader.Find("Standard"));
            brend.sharedMaterial.color = XiuXian.Core.UITheme.C("ui.c181");
            Debug.Log($"[副本] 刷了{mobCount}只小怪+1个{bossName}");
        }
    }
}
