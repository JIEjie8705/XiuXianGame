using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Combat
{
    /// <summary>
    /// 世界掉落物：彩色光柱 + 悬浮旋转物品，玩家走近自动拾取。
    /// 由 MonsterAI 掉落逻辑生成，不再直接把物品塞进背包。
    /// </summary>
    public class LootDrop : MonoBehaviour
    {
        public string itemName = "";
        public int count = 1;
        public ItemData item;

        /// <summary>自动拾取半径（米）：交互表基准 + 仙缘等级拾取加成</summary>
        public static float PickRange
        {
            get { return XiuXian.Core.InteractTable.Dist("pickup_range", 3f) + XiuXian.Vip.VipSystem.PickupBonus; }
        }
        /// <summary>掉落物存活时间（秒）</summary>
        public const float LifeTime = 90f;

        float life;
        float bobTimer;
        float nextTry;
        Transform beam;
        Transform icon;
        Vector3 iconBasePos;

        static Transform cachedPlayer;
        static XiuXian.Inventory.InventorySystem cachedInv;

        /// <summary>生成一个掉落物</summary>
        public static LootDrop Spawn(Vector3 pos, string itemName, int count, ItemData item, Color? colorOverride = null)
        {
            if (!Application.isPlaying) return null;

            var go = new GameObject($"Loot_{itemName}");
            float groundY = pos.y;
            // 落地：从掉落点向下打一条射线，避免掉到半空
            var hit = Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var h, 20f);
            if (hit) groundY = h.point.y;

            go.transform.position = new Vector3(pos.x, groundY + 0.05f, pos.z);

            var drop = go.AddComponent<LootDrop>();
            drop.itemName = itemName;
            drop.count = count;
            drop.item = item;

            Color c = colorOverride ?? GetColor(item);
            drop.BuildVisual(c);
            return drop;
        }

        static Color GetColor(ItemData item)
        {
            if (item == null) return XiuXian.Core.UITheme.C("ui.c141");
            switch (item.itemType)
            {
                case ItemType.Equipment: return XiuXian.Core.UITheme.C("ui.c023");      // 紫：装备
                case ItemType.Consumable: return XiuXian.Core.UITheme.C("ui.c142");   // 绿：丹药
                case ItemType.Material: return XiuXian.Core.UITheme.C("ui.c143");      // 蓝：材料
                default: return XiuXian.Core.UITheme.C("ui.c144");                  // 金：其它
            }
        }

        void BuildVisual(Color c)
        {
            // ---- 光柱：细圆柱 + 加色着色器 ----
            var beamGO = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beamGO.name = "Beam";
            Destroy(beamGO.GetComponent<Collider>());
            beamGO.transform.SetParent(transform, false);
            beamGO.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            beamGO.transform.localScale = new Vector3(0.28f, 2.2f, 0.28f);

            Color soft = c; soft.a = 0.55f;
            beamGO.GetComponent<Renderer>().sharedMaterial = XiuXian.Core.RenderCache.Additive(soft);
            beam = beamGO.transform;

            // ---- 物品本体：小方块，悬浮旋转 ----
            var iconGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
            iconGO.name = "Icon";
            Destroy(iconGO.GetComponent<Collider>());
            iconGO.transform.SetParent(transform, false);
            iconBasePos = new Vector3(0f, 0.45f, 0f);
            iconGO.transform.localPosition = iconBasePos;
            iconGO.transform.localScale = Vector3.one * 0.32f;

            iconGO.GetComponent<Renderer>().sharedMaterial = XiuXian.Core.RenderCache.Emissive(c);
            icon = iconGO.transform;

            // ---- 地面光圈 ----
            var ringGO = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGO.name = "Ring";
            Destroy(ringGO.GetComponent<Collider>());
            ringGO.transform.SetParent(transform, false);
            ringGO.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ringGO.transform.localScale = new Vector3(1.1f, 0.015f, 1.1f);
            Color ringC = c; ringC.a = 0.35f;
            ringGO.GetComponent<Renderer>().sharedMaterial = XiuXian.Core.RenderCache.Additive(ringC);
        }

        void Update()
        {
            life += Time.deltaTime;

            // 光柱呼吸 + 物品旋转浮动
            bobTimer += Time.deltaTime;
            if (beam != null)
            {
                float s = 0.9f + Mathf.Sin(bobTimer * 3f) * 0.1f;
                beam.localScale = new Vector3(0.28f * s, 2.2f, 0.28f * s);
            }
            if (icon != null)
            {
                icon.Rotate(Vector3.up, 120f * Time.deltaTime, Space.Self);
                icon.localPosition = iconBasePos + Vector3.up * Mathf.Sin(bobTimer * 2f) * 0.08f;
            }

            // 超时消失
            if (life >= LifeTime)
            {
                Destroy(gameObject);
                return;
            }

            // 自动拾取
            EnsurePlayer();
            if (cachedPlayer == null) return;
            if (Time.time < nextTry) return;
            if (Vector3.Distance(cachedPlayer.position, transform.position) > PickRange) return;

            Pickup();
        }

        void Pickup()
        {
            if (cachedInv == null) { Destroy(gameObject); return; }

            int leftover = cachedInv.AddItem(item, count);
            int got = count - leftover;

            if (got <= 0)
            {
                XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("LOOT_BagFull", "背包已满，捡不起来：{0}", itemName));
                nextTry = Time.time + 1.5f;
                return;   // 留在原地，等玩家腾出空间
            }

            XiuXian.UI.FloatingTextManager.Spawn(
                transform.position + Vector3.up * 1.6f,
                $"{itemName} x{got}", XiuXian.Core.UITheme.C("ui.c145"), 22f);

            XiuXian.Core.AudioSystem.Play("pickup");

            Destroy(gameObject);
        }

        static void EnsurePlayer()
        {
            if (cachedPlayer != null) return;
            var p = GameObject.FindWithTag("Player");
            if (p == null) return;
            cachedPlayer = p.transform;
            cachedInv = p.GetComponent<XiuXian.Inventory.InventorySystem>();
        }
    }
}
