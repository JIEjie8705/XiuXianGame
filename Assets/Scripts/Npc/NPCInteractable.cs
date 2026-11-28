using UnityEngine;

namespace XiuXian.NPC
{
    /// <summary>
    /// NPC交互：靠近显示提示，按 F 对话/打开功能。
    /// 距离判定为主（不依赖触发器，玩家用 Rigidbody 移动时更可靠），触发器只做补充。
    /// </summary>
    public class NPCInteractable : MonoBehaviour
    {
        public string npcName = "NPC";
        public string dialogText = "你好，修仙者。";
        public string functionType = "talk"; // talk/shop/craft/gacha/vip
        public float interactRange = 3.2f;

        bool inRange;
        Transform playerT;

        bool InRange
        {
            get
            {
                if (playerT == null)
                {
                    var p = GameObject.FindWithTag("Player");
                    if (p != null) playerT = p.transform;
                }
                if (playerT == null) return inRange;
                var a = transform.position; a.y = 0f;
                var b = playerT.position; b.y = 0f;
                return Vector3.Distance(a, b) <= interactRange;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player")) inRange = true;
        }

        void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player")) inRange = false;
        }

        void OnGUI()
        {
            if (!InRange) return;
            if (XiuXian.Core.UiModal.AnyOpen()) return;   // 面板打开时不显示“按 F 交谈”
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            var pos = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
            if (pos.z < 0f) return;
            string tip = "按 " + XiuXian.Core.KeyBindings.Label("Talk", "F") + " 与 " + npcName + " 交谈";
            var rect = new Rect(pos.x - 110f, Screen.height - pos.y - 24f, 220f, 30f);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(rect.x + 8f, rect.y + 5f, rect.width, rect.height),
                "<b>" + tip + "</b>");
        }

        void Update()
        {
            if (InRange && XiuXian.Core.KeyBindings.Down("Talk"))
                Interact();
        }

        void Interact()
        {
            Debug.Log($"[NPC] {npcName}: {dialogText}");
            switch (functionType)
            {
                case "gacha":
                    if (XiuXian.UI.GachaPanel.Instance != null) XiuXian.UI.GachaPanel.Instance.Show();
                    else Debug.LogError("[NPC] GachaPanel.Instance 为空");
                    break;
                case "vip":
                    if (XiuXian.UI.VipPanel.Instance != null) XiuXian.UI.VipPanel.Instance.Show();
                    break;
                case "shop":
                    Debug.Log("[NPC] 打开商店...");
                    break;
                case "craft":
                    Debug.Log("[NPC] 打开合成...");
                    break;
                default:
                    Debug.Log($"[NPC] {npcName}: {dialogText}");
                    break;
            }
        }
    }
}
