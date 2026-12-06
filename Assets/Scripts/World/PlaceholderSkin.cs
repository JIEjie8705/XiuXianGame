using UnityEngine;

namespace XiuXian.World
{
    /// <summary>
    /// 统一给“还没美术资源”的占位物套 3D 图标立牌：
    /// 每 3 秒扫一次场景，把新出现的采集点 / 丹炉器台 / 区域传送碑 / NPC 换成立牌。
    /// 立牌只是盖在原物件上，Collider 与交互脚本都留在原物件上，交互距离不变。
    /// </summary>
    public class PlaceholderSkin : MonoBehaviour
    {
        float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("PlaceholderSkin");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaceholderSkin>();
        }

        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 3f;
            Scan();
        }

        void Scan()
        {
            // 采集点：按产出物品名映射到六张采集图
            foreach (var n in Object.FindObjectsOfType<GatheringNode>())
            {
                StandeeArt.Stand(n.gameObject, GatherKey(n), 1.8f);
            }

            // 丹炉 / 器台
            foreach (var s in Object.FindObjectsOfType<XiuXian.Craft.CraftStationInteractable>())
            {
                bool smith = s.stationName != null && s.stationName.Contains("器");
                StandeeArt.Stand(s.gameObject, smith ? "qitai" : "danlu", smith ? 1.7f : 1.9f);
            }

            // 区域传送碑
            foreach (var t in Object.FindObjectsOfType<XiuXian.Core.AreaTeleport>())
            {
                StandeeArt.Stand(t.gameObject, "chuansongbei", 5.2f);
            }

            // NPC（交互式）：已经有程序化 3D 身体的跳过，不然立牌会盖在模型身上
            foreach (var n in Object.FindObjectsOfType<XiuXian.NPC.NPCInteractable>())
            {
                if (HasProcedural(n.gameObject)) continue;
                string key = NpcKey(n.npcName);
                if (key != null) StandeeArt.Stand(n.gameObject, key, 2.6f);
            }
            // 任务长老
            foreach (var e in Object.FindObjectsOfType<XiuXian.Npc.ElderNPC>())
            {
                if (HasProcedural(e.gameObject)) continue;
                // 优先用物体名（冰原长老/火地使者/云游长老），npcDisplayName 默认值都是“云游长老”会串图
                string key = NpcKey(e.name);
                if (key == null) key = NpcKey(e.npcDisplayName);
                if (key != null) StandeeArt.Stand(e.gameObject, key, 2.6f);
            }
            // 万宝楼商人（独立脚本，游戏物体名 Merchant_WanBaoLou）
            foreach (var m in Object.FindObjectsOfType<XiuXian.Shop.MerchantNPC>())
            {
                if (HasProcedural(m.gameObject)) continue;
                StandeeArt.Stand(m.gameObject, "npc_shangren", 2.6f);
            }

            // 兜底：按物体名把剩下的功能占位也换掉（CraftSystem 的方块工坊、其它系统新建的 Portal）
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
            {
                var go = r.gameObject;
                if (go.GetComponent<StandeeMark>() != null) continue;
                string n = go.name;
                if (n == "Portal" || n.Contains("PortalReturn"))
                    StandeeArt.Flat(go, "chuansongzhen", 4.6f);
                else if (n.Contains("Furnace") || n.Contains("丹炉"))
                    StandeeArt.Stand(go, "danlu", 2.0f);
                else if (n.Contains("Forge") || n.Contains("器台"))
                    StandeeArt.Stand(go, "qitai", 1.9f);
            }
        }

        static bool HasProcedural(GameObject go)
        {
            return go != null && go.GetComponent<ProceduralModelTag>() != null;
        }

        static string GatherKey(GatheringNode n)
        {
            switch (n.outputItemName)
            {
                case "草药": return "caiji_caoyao";
                case "灵芝": return "caiji_lingzhi";
                case "铜矿": return "caiji_tongkuang";
                case "铁矿": return "caiji_tiekuang";
                case "桃木": return "caiji_taomu";
                case "灵木": return "caiji_lingmu";
            }
            switch (n.nodeType)
            {
                case GatheringNode.NodeType.Herb: return "caiji_caoyao";
                case GatheringNode.NodeType.Wood: return "caiji_lingmu";
                default: return "caiji_tiekuang";
            }
        }

        static string NpcKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.Contains("万宝楼") || name.Contains("商人")) return "npc_shangren";
            if (name.Contains("炼丹")) return "npc_liandan";
            if (name.Contains("器师") || name.Contains("铸剑")) return "npc_qishi";
            if (name.Contains("仙缘阁") || name.Contains("阁主")) return "npc_gezhu";
            if (name.Contains("冰原") || name.Contains("寒潭")) return "npc_bingyuan";
            if (name.Contains("火地") || name.Contains("熔岩")) return "npc_huodi";
            if (name.Contains("长老") || name.Contains("Elder") || name.Contains("云游")) return "npc_zhanglao";
            return null;
        }
    }
}
