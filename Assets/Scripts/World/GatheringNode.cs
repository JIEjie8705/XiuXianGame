using UnityEngine;
using XiuXian.Data;
using XiuXian.Inventory;
using XiuXian.Core;
using XiuXian.UI;

namespace XiuXian.World
{
    /// <summary>
    /// 采集点：矿点/药点/灵木。玩家靠近按F采集。
    /// </summary>
    public class GatheringNode : MonoBehaviour
    {
        public enum NodeType { Ore, Herb, Wood }

        [Header("采集点配置")]
        public NodeType nodeType = NodeType.Ore;
        public string outputItemName = "铁矿";
        public int minAmount = 1;
        public int maxAmount = 3;
        public float cooldown = 30f;

        [Header("状态")]
        public bool isAvailable = true;

        float timer;
        bool playerInRange;

        void Start()
        {
            var r = GetComponent<Renderer>();
            if (r != null)
            {
                switch (nodeType)
                {
                    case NodeType.Ore:  r.material.color = new Color(0.5f, 0.5f, 0.55f); break;
                    case NodeType.Herb: r.material.color = new Color(0.3f, 0.7f, 0.3f); break;
                    case NodeType.Wood: r.material.color = new Color(0.55f, 0.35f, 0.15f); break;
                }
            }
            // 确保有Collider做Trigger
            var col = GetComponent<Collider>();
            if (col == null) col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
        }

        void Update()
        {
            if (!isAvailable)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    isAvailable = true;
                    var r = GetComponent<Renderer>();
                    if (r != null) r.enabled = true;
                }
            }

            if (playerInRange && isAvailable && Input.GetKeyDown(KeyCode.F))
            {
                Harvest();
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                playerInRange = true;
                UIManager.Instance?.ShowNotification($"按 F 采集 {outputItemName}");
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                playerInRange = false;
            }
        }

        void Harvest()
        {
            int amount = Random.Range(minAmount, maxAmount + 1);
            var inv = GameObject.FindGameObjectWithTag("Player")?.GetComponent<InventorySystem>();
            if (inv != null)
            {
                ItemData item = null;
                // 先从背包找
                foreach (var slot in inv.inventory)
                {
                    if (slot.itemData != null && slot.itemData.itemName == outputItemName)
                    { item = slot.itemData; break; }
                }
                // 从数据库找
                if (item == null && GameManager.Instance != null)
                {
                    foreach (var dbItem in GameManager.Instance.itemDatabase)
                    {
                        if (dbItem.itemName == outputItemName) { item = dbItem; break; }
                    }
                }
                if (item != null)
                {
                    inv.AddItem(item, amount);
                    Debug.Log($"[采集] {outputItemName} +{amount}");
                    UIManager.Instance?.ShowNotification($"采集到 {outputItemName} x{amount}");
                }
                else
                {
                    Debug.LogWarning($"[采集] 找不到物品 {outputItemName}");
                }
            }

            isAvailable = false;
            timer = cooldown;
            var r = GetComponent<Renderer>();
            if (r != null) r.enabled = false;
        }
    }
}
