using UnityEngine;

namespace XiuXian.NPC
{
    /// <summary>
    /// NPC交互：靠近按E对话/打开功能
    /// </summary>
    public class NPCInteractable : MonoBehaviour
    {
        public string npcName = "NPC";
        public string dialogText = "你好，修仙者。";
        public string functionType = "talk"; // talk/shop/craft
        private bool playerInRange;

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player")) playerInRange = true;
        }

        void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player")) playerInRange = false;
        }

        void OnGUI()
        {
            if (!playerInRange) return;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            var pos = cam.WorldToScreenPoint(transform.position);
            GUI.Label(new Rect(pos.x - 60, Screen.height - pos.y - 60, 120, 30),
                $"[E] {npcName}");
        }

        void Update()
        {
            if (playerInRange && Input.GetKeyDown(KeyCode.E))
            {
                Interact();
            }
        }

        void Interact()
        {
            Debug.Log($"[NPC] {npcName}: {dialogText}");
            switch (functionType)
            {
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
