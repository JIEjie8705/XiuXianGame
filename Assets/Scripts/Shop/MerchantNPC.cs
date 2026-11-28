using UnityEngine;
using XiuXian.UI;

namespace XiuXian.Shop
{
    /// <summary>
    /// 商人 NPC —— 挂在商人 GameObject 上
    /// 玩家走近出现头顶提示，按 F 打开/关闭商店面板
    /// </summary>
    public class MerchantNPC : MonoBehaviour
    {
        [Header("交互设置")]
        public float interactRange = XiuXian.Core.InteractTable.Dist("interact_merchant", 6f);
        public ShopSystem shop;

        private Transform player;
        private bool inRange;

        private void Start()
        {
            if (shop == null) shop = GetComponent<ShopSystem>();
            var po = GameObject.FindGameObjectWithTag("Player");
            if (po != null) player = po.transform;
        }

        private void Update()
        {
            if (player == null)
            {
                var po = GameObject.FindGameObjectWithTag("Player");
                if (po != null) player = po.transform;
                return;
            }

            inRange = Vector3.Distance(transform.position, player.position) <= interactRange;

            if (UIManager.Instance == null) return;

            // 按 F 开关商店；离开交互范围后自动关闭，避免隔空交易
            if (inRange && XiuXian.Core.KeyBindings.Down("Interact"))
            {
                UIManager.Instance.ToggleShop(shop);
            }
            else if (!inRange)
            {
                UIManager.Instance.CloseShop(shop);
            }
        }

        public bool IsPlayerInRange() => inRange;
    }
}
