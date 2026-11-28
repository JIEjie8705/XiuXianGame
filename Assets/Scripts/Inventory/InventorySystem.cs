using UnityEngine;
using System.Collections.Generic;
using XiuXian.Data;
using XiuXian.Character;

namespace XiuXian.Inventory
{
    /// <summary>
    /// 背包中的一格物品（物品数据 + 数量）
    /// </summary>
    [System.Serializable]
    public class InventorySlot
    {
        public ItemData itemData;
        public int count;

        public InventorySlot(ItemData data, int count)
        {
            this.itemData = data;
            this.count = count;
        }

        public bool IsEmpty => itemData == null || count <= 0;
    }

    [System.Serializable]
    public class InventorySaveEntry
    {
        public string itemId;
        public int count;
    }

    /// <summary>
    /// 背包系统 —— 挂在主角 GameObject 上
    /// 管理物品增删、装备穿戴、属性加成汇总
    /// </summary>
    public class InventorySystem : MonoBehaviour
    {
        [Header("背包设置")]
        public int maxSlots = 40; // 背包最大格数

        [Header("已装备物品")]
        public EquipmentData[] equippedItems = new EquipmentData[7]; // 对应7个装备槽

        [Header("装备强化等级（0~10，对应7个槽位）")]
        public int[] enhanceLevels = new int[7];

        [Header("背包内容")]
        public List<InventorySlot> inventory = new List<InventorySlot>();

        private CharacterStats characterStats;
        private XiuXian.Cultivation.CultivationSystem cultivation;

        private XiuXian.Cultivation.CultivationSystem GetCultivation()
        {
            if (cultivation == null)
                cultivation = GetComponent<XiuXian.Cultivation.CultivationSystem>();
            return cultivation;
        }

        // 事件
        public System.Action OnInventoryChanged;
        public System.Action OnEquipmentChanged;

        private void Awake()
        {
            characterStats = GetComponent<CharacterStats>();

            // 初始化空背包
            for (int i = inventory.Count; i < maxSlots; i++)
            {
                inventory.Add(new InventorySlot(null, 0));
            }
            EnsureVipSlots();
        }

        /// <summary>仙缘等级送的额外背包格：按等级表 bag_slots 扩列，不够就补空槽。</summary>
        public void EnsureVipSlots()
        {
            int target = maxSlots + XiuXian.Vip.VipSystem.BagSlots;
            for (int i = inventory.Count; i < target; i++)
                inventory.Add(new InventorySlot(null, 0));
        }

        // ================== 背包操作 ==================

        /// <summary>
        /// 添加物品到背包
        /// </summary>
        /// <returns>未能放入的数量（背包满时）</returns>
        public int AddItem(ItemData item, int count = 1)
        {
            if (item == null) return count;

            EnsureVipSlots();
            int remaining = count;

            // 可堆叠物品：先找已有的堆叠
            if (item.IsStackable)
            {
                for (int i = 0; i < inventory.Count && remaining > 0; i++)
                {
                    if (inventory[i].itemData == item && inventory[i].count < item.maxStack)
                    {
                        int canAdd = Mathf.Min(remaining, item.maxStack - inventory[i].count);
                        inventory[i].count += canAdd;
                        remaining -= canAdd;
                    }
                }
            }

            // 剩余放到空格子
            for (int i = 0; i < inventory.Count && remaining > 0; i++)
            {
                if (inventory[i].IsEmpty)
                {
                    int canAdd = Mathf.Min(remaining, item.maxStack);
                    inventory[i] = new InventorySlot(item, canAdd);
                    remaining -= canAdd;
                }
            }

            OnInventoryChanged?.Invoke();

            // 成就/图鉴：拿到新物品就点亮
            if (remaining < count && Application.isPlaying)
                XiuXian.Core.AchievementSystem.Instance.OnObtain(item.itemName);

            if (remaining > 0)
                Debug.Log($"[背包] 背包已满，{remaining} 个 {item.itemName} 无法放入");

            return remaining;
        }

        /// <summary>
        /// 丢弃指定槽位的物品（从背包移除，不可找回）
        /// </summary>
        public bool DropItemAt(int index, out string message)
        {
            message = null;
            if (index < 0 || index >= inventory.Count) return false;
            var slot = inventory[index];
            if (slot == null || slot.IsEmpty) return false;

            string name = slot.itemData != null ? slot.itemData.itemName : "物品";
            int count = slot.count;
            inventory[index] = new InventorySlot(null, 0);
            OnInventoryChanged?.Invoke();

            message = $"丢弃了 {name} x{count}";
            Debug.Log($"[背包] {message}");
            return true;
        }

        /// <summary>
        /// 从背包移除指定数量的物品
        /// </summary>
        public bool RemoveItem(ItemData item, int count = 1)
        {
            int totalCount = CountItem(item);
            if (totalCount < count) return false;

            int remaining = count;
            for (int i = inventory.Count - 1; i >= 0 && remaining > 0; i--)
            {
                if (inventory[i].itemData == item)
                {
                    int toRemove = Mathf.Min(remaining, inventory[i].count);
                    inventory[i].count -= toRemove;
                    remaining -= toRemove;

                    if (inventory[i].count <= 0)
                    {
                        inventory[i] = new InventorySlot(null, 0);
                    }
                }
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 从指定槽位移除物品，供商店等需要精确槽位语义的调用方使用
        /// </summary>
        public bool RemoveItemAt(int index, int count = 1)
        {
            if (count <= 0 || index < 0 || index >= inventory.Count) return false;
            var slot = inventory[index];
            if (slot == null || slot.IsEmpty || slot.count < count) return false;

            slot.count -= count;
            if (slot.count <= 0)
                inventory[index] = new InventorySlot(null, 0);

            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 统计背包中某物品的总数量
        /// </summary>
        public int CountItem(ItemData item)
        {
            int total = 0;
            foreach (var slot in inventory)
            {
                if (slot.itemData == item)
                    total += slot.count;
            }
            return total;
        }

        /// <summary>
        /// 检查背包是否有空位
        /// </summary>
        public bool HasEmptySlot()
        {
            foreach (var slot in inventory)
            {
                if (slot.IsEmpty) return true;
            }
            return false;
        }

        /// <summary>
        /// 返回当前背包还能容纳指定物品的数量，包含未叠满的堆叠
        /// </summary>
        public int GetAddCapacity(ItemData item)
        {
            if (item == null) return 0;

            int capacity = 0;
            int maxStack = Mathf.Max(1, item.maxStack);
            foreach (var slot in inventory)
            {
                if (slot == null || slot.IsEmpty)
                {
                    capacity += item.IsStackable ? maxStack : 1;
                }
                else if (item.IsStackable && slot.itemData == item)
                {
                    capacity += Mathf.Max(0, maxStack - slot.count);
                }
            }
            return capacity;
        }

        /// <summary>
        /// 导出可用 JsonUtility 序列化的背包数据；ScriptableObject 以资产名作为稳定 ID
        /// </summary>
        public List<InventorySaveEntry> GetSaveEntries()
        {
            var entries = new List<InventorySaveEntry>();
            foreach (var slot in inventory)
            {
                if (slot == null || slot.IsEmpty || slot.itemData == null) continue;
                entries.Add(new InventorySaveEntry
                {
                    itemId = slot.itemData.name,
                    count = slot.count
                });
            }
            return entries;
        }

        /// <summary>
        /// 从存档恢复背包。旧存档没有背包数据时不会调用此方法
        /// </summary>
        public void RestoreFromSave(IEnumerable<InventorySaveEntry> entries, IEnumerable<ItemData> itemDatabase)
        {
            inventory.Clear();
            for (int i = 0; i < maxSlots; i++)
                inventory.Add(new InventorySlot(null, 0));
            EnsureVipSlots();

            if (entries == null)
            {
                OnInventoryChanged?.Invoke();
                return;
            }

            foreach (var entry in entries)
            {
                if (entry == null || entry.count <= 0 || string.IsNullOrEmpty(entry.itemId)) continue;

                ItemData item = null;
                if (itemDatabase != null)
                {
                    foreach (var candidate in itemDatabase)
                    {
                        if (candidate != null && candidate.name == entry.itemId)
                        {
                            item = candidate;
                            break;
                        }
                    }
                }

                if (item == null)
                {
                    Debug.LogWarning($"[背包] 读档时找不到物品资产：{entry.itemId}，已跳过 {entry.count} 个");
                    continue;
                }

                int leftover = AddItem(item, entry.count);
                if (leftover > 0)
                    Debug.LogWarning($"[背包] 读档时空间不足，{leftover} 个 {item.itemName} 未能恢复");
            }

            OnInventoryChanged?.Invoke();
        }

        // ================== 物品效果结算 ==================

        /// <summary>
        /// 结算消耗品效果；状态已满时返回 false 以免浪费丹药
        /// </summary>
        private bool ApplyConsumableEffect(ItemData item, out string message)
        {
            message = null;
            var profile = characterStats.profile;
            var cult = GetCultivation();

            switch (item.consumableType)
            {
                case ConsumableType.HealthPotion:
                    if (profile.currentHealth >= characterStats.FinalMaxHealth)
                    {
                        message = "生命已满，无需使用";
                        return false;
                    }
                    characterStats.Heal(item.restoreAmount);
                    message = $"恢复 {item.restoreAmount:F0} 点生命";
                    return true;

                case ConsumableType.ManaPotion:
                    if (profile.currentMana >= characterStats.FinalMaxMana)
                    {
                        message = "法力已满，无需使用";
                        return false;
                    }
                    characterStats.RestoreMana(item.restoreAmount);
                    message = $"恢复 {item.restoreAmount:F0} 点法力";
                    return true;

                case ConsumableType.CultivationPill:
                    if (cult == null)
                    {
                        message = "找不到修炼系统";
                        return false;
                    }
                    cult.UseCultivationPill(item.cultivationExpGain, item.breakthroughBonus);
                    message = $"获得 {item.cultivationExpGain} 点修为";
                    return true;

                case ConsumableType.BreakthroughPill:
                    if (cult == null)
                    {
                        message = "找不到修炼系统";
                        return false;
                    }
                    cult.UseCultivationPill(0, item.breakthroughBonus);
                    message = $"突破成功率提升 {item.breakthroughBonus * 100:F0}%";
                    return true;

                case ConsumableType.ExperiencePill:
                    long exp = item.cultivationExpGain > 0 ? item.cultivationExpGain : 100L;
                    characterStats.GainExperience(exp);
                    message = $"获得 {exp} 点经验";
                    return true;

                default:
                    // 按名字识别符箓（CSV 里符箓只写了描述，没枚举类型）
                    return UseTalisman(item, out message);
            }
        }

        /// <summary>符箓类物品：火符/雷符打最近怪，土盾符加防，遁地符回城。</summary>
        bool UseTalisman(ItemData item, out string message)
        {
            message = null;
            string n = item.itemName ?? "";

            if (n.Contains("火符"))
            {
                var target = FindNearestMonster();
                if (target == null) { message = "附近没有敌人"; return false; }
                float dmg = 50f + characterStats.profile.attack * 0.5f;
                target.GetComponent<CharacterStats>()?.TakeDamage(dmg);
                message = $"火符爆开，对 {target.name} 造成 {dmg:F0} 点伤害";
                return true;
            }
            if (n.Contains("雷符"))
            {
                var target = FindNearestMonster();
                if (target == null) { message = "附近没有敌人"; return false; }
                float dmg = 100f + characterStats.profile.attack * 1.0f;
                target.GetComponent<CharacterStats>()?.TakeDamage(dmg);
                message = $"天雷轰顶，对 {target.name} 造成 {dmg:F0} 点伤害";
                return true;
            }
            if (n.Contains("土盾符"))
            {
                var buff = GetComponent<XiuXian.Buff.BuffSystem>();
                buff?.AddBuff("土盾", new XiuXian.Data.AttributeBonus { defense = 15f }, 30f);
                message = "土盾符生效，防御+15 持续30秒";
                return true;
            }
            if (n.Contains("遁地符"))
            {
                var tr = transform;
                tr.position = new Vector3(0f, 1f, 0f);
                message = "遁地符发动，已回到青石村";
                return true;
            }

            message = $"{n} 暂时无法使用";
            return false;
        }

        Transform FindNearestMonster()
        {
            var playerTr = transform;
            var monsters = FindObjectsOfType<XiuXian.Character.MonsterAI>();
            Transform best = null; float bestDist = 30f; // 30 码内才能打
            foreach (var m in monsters)
            {
                var ms = m.GetComponent<CharacterStats>();
                if (ms == null || ms.profile.currentHealth <= 0) continue;
                float d = Vector3.Distance(playerTr.position, m.transform.position);
                if (d < bestDist) { bestDist = d; best = m.transform; }
            }
            return best;
        }

        // ================== 装备系统 ==================

        /// <summary>
        /// 使用背包条目：消耗品直接使用，装备物品则穿戴
        /// </summary>
        public bool UseItemAt(int index, out string message)
        {
            message = null;
            if (index < 0 || index >= inventory.Count) return false;

            InventorySlot slot = inventory[index];
            if (slot.IsEmpty) return false;

            ItemData item = slot.itemData;

            if (item.itemType == ItemType.Equipment)
                return EquipFromItem(item, out message);

            // 灵石物品（材料类）：点击整格兑换为灵石货币，打通"打怪掉灵石物品→入账"
            if (item.itemName == "灵石")
            {
                if (characterStats == null || characterStats.profile == null)
                {
                    message = "角色数据未就绪";
                    return false;
                }
                int n = slot.count;
                characterStats.profile.spiritStones += n;
                inventory[index] = new InventorySlot(null, 0);
                OnInventoryChanged?.Invoke();
                // 灵石是角色属性：必须同时触发属性变化，HUD 的灵石数字才会跟着刷新，
                // 否则商城标题已更新而左上角 HUD 还停在旧值。
                characterStats.OnStatsChanged?.Invoke();
                message = $"兑换了 {n} 枚灵石";
                Debug.Log($"[使用] {message}");
                return true;
            }

            if (!ApplyConsumableEffect(item, out message)) return false;

            RemoveItem(item, 1);
            ApplyPillBuff(item);
            Debug.Log($"[使用] {item.itemName}：{message}");
            return true;
        }

        /// <summary>
        /// 丹药附带的限时 Buff：聚灵丹=短时攻击提升，悟道丹=长时修炼速度提升。
        /// 把丹药消耗和修炼线/战斗线打通，buffBonus 字段由此真正写入。
        /// </summary>
        private void ApplyPillBuff(ItemData item)
        {
            var bs = GetComponent<XiuXian.Buff.BuffSystem>();
            if (bs == null) return;

            switch (item.itemName)
            {
                case "聚灵丹":
                    bs.AddBuff("聚灵丹", new AttributeBonus { attack = 15f }, 300f);
                    break;
                case "悟道丹":
                    bs.AddBuff("悟道丹", new AttributeBonus { cultivationSpeed = 0.5f }, 600f);
                    break;
                case "破境丹":
                    // 破境丹除了突破成功率加成，短时小幅攻防提升，方便突破后立刻试炼
                    bs.AddBuff("破境丹", new AttributeBonus { attack = 8f, defense = 5f }, 180f);
                    break;
            }
        }

        /// <summary>
        /// 由装备物品穿戴对应装备
        /// </summary>
        private bool EquipFromItem(ItemData item, out string message)
        {
            message = null;
            EquipmentData equip = item.linkedEquipment;
            if (equip == null)
            {
                message = $"{item.itemName} 没有关联装备模板";
                Debug.LogWarning($"[装备] {message}（请在 ItemData.linkedEquipment 中指定）");
                return false;
            }

            int slotIndex = (int)equip.slot;

            if (!equip.CanEquip(characterStats.profile))
            {
                message = $"条件不足：需要等级 {equip.requiredLevel}、境界 {equip.requiredRealm.GetDescription()}";
                Debug.Log($"[装备] {message}");
                return false;
            }

            // 先扣背包再穿戴：RemoveItem 失败会返回 false，不会出现"穿了但没扣"
            if (!RemoveItem(item, 1))
            {
                message = $"背包中没有 {item.itemName}";
                return false;
            }

            EquipmentData old = equippedItems[slotIndex];
            if (old != null)
            {
                ItemData oldItem = FindEquipmentItem(old);
                if (oldItem != null) AddItem(oldItem, 1);
                else Debug.LogWarning($"[装备] 找不到 {old.equipmentName} 对应的装备物品，旧装备已丢失");
            }

            equippedItems[slotIndex] = MakeInstance(equip);
            RecalculateEquipmentBonus();
            OnEquipmentChanged?.Invoke();

            message = $"穿上了 {equip.equipmentName}" + (old != null ? $"（换下 {old.equipmentName}）" : "");
            Debug.Log($"[装备] {message}");
            return true;
        }

        /// <summary>
        /// 查找某件装备对应的装备类物品（linkedEquipment 指向它）
        /// </summary>
        private ItemData FindEquipmentItem(EquipmentData equip)
        {
            if (equip == null) return null;
            EquipmentData want = equip.TemplateOrSelf;
            // 先看背包里是否已有该装备对应物品（可堆叠/复用）
            foreach (var s in inventory)
            {
                if (s.itemData != null && s.itemData.itemType == ItemType.Equipment &&
                    s.itemData.linkedEquipment != null && s.itemData.linkedEquipment.TemplateOrSelf == want)
                    return s.itemData;
            }
            // 兜底：开局直接穿戴在身上的装备，背包里并没有对应物品，
            // 只翻背包就会「找不到 → 卸下后丢失」。改从全局物品库查同名装备物品，
            // 这样卸下后能正常放回背包，由玩家在背包里选择穿戴或丢弃。
            var db = XiuXian.Core.GameManager.Instance != null
                ? XiuXian.Core.GameManager.Instance.itemDatabase
                : null;
            if (db != null)
            {
                foreach (var it in db)
                {
                    if (it != null && it.itemType == ItemType.Equipment &&
                        it.linkedEquipment != null && it.linkedEquipment.TemplateOrSelf == want)
                        return it;
                }
            }
            return null;
        }

        /// <summary>
        /// 卸下指定槽位的装备并放回背包
        /// </summary>
        public EquipmentData Unequip(EquipmentSlot slot)
        {
            int slotIndex = (int)slot;
            EquipmentData old = equippedItems[slotIndex];

            if (old == null) return null;

            ItemData oldItem = FindEquipmentItem(old);
            if (oldItem != null)
            {
                int leftover = AddItem(oldItem, 1);
                if (leftover > 0)
                    Debug.LogWarning($"[装备] 背包已满，{leftover} 件 {old.equipmentName} 未能放回");
            }
            else
            {
                Debug.LogWarning($"[装备] 找不到 {old.equipmentName} 对应的装备物品，卸下后丢失");
            }

            equippedItems[slotIndex] = null;
            RecalculateEquipmentBonus();
            OnEquipmentChanged?.Invoke();

            Debug.Log($"[装备] 卸下了 {old.equipmentName}");
            return old;
        }

        /// <summary>
        /// 重新计算所有装备的属性加成总和（含灵石强化等级加成）。
        /// 读档/外部改强化等级后调用。
        /// </summary>
        public void RecalculateEquipmentBonus()
        {
            AttributeBonus total = AttributeBonus.Zero;

            for (int i = 0; i < equippedItems.Length; i++)
            {
                var equip = equippedItems[i];
                if (equip == null) continue;
                total = total + equip.baseBonus;

                int lv = (enhanceLevels != null && i < enhanceLevels.Length) ? Mathf.Max(0, enhanceLevels[i]) : 0;
                if (lv > 0)
                {
                    // 强化每级：攻击 +20% 基础值，其余属性 +10% 基础值（乘算叠加在该装备上）
                    total.attack += equip.baseBonus.attack * 0.2f * lv;
                    total.defense += equip.baseBonus.defense * 0.1f * lv;
                    total.maxHealth += equip.baseBonus.maxHealth * 0.1f * lv;
                    total.maxMana += equip.baseBonus.maxMana * 0.1f * lv;
                    total.speed += equip.baseBonus.speed * 0.1f * lv;
                    total.critRate += equip.baseBonus.critRate * 0.1f * lv;
                }
            }

            // 洗练词条（只写在实例上，模板不受影响）
            for (int i = 0; i < equippedItems.Length; i++)
            {
                var eqi = equippedItems[i];
                if (eqi == null) continue;
                total = total + eqi.GetPolishBonus();
            }

            characterStats.equipmentBonus = total;

            // ===== 套装加成（套装表_Set.csv）：按已穿戴同套装件数解锁 =====
            var counts = new Dictionary<string, int>();
            for (int i = 0; i < equippedItems.Length; i++)
            {
                var eq = equippedItems[i];
                if (eq == null || string.IsNullOrEmpty(eq.setId)) continue;
                counts[eq.setId] = (counts.ContainsKey(eq.setId) ? counts[eq.setId] : 0) + 1;
            }
            var activated = new List<string>();
            var setBonus = XiuXian.Core.SetTable.Collect(counts, activated);
            characterStats.equipmentBonus = characterStats.equipmentBonus + setBonus;
            if (activated.Count > 0)
            {
                Debug.Log("[套装] 生效：" + string.Join("；", activated));
                if (Application.isPlaying)
                    XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("SET_Bonus", "套装生效：{0}", string.Join("；", activated)));
            }

            characterStats.OnStatsChanged?.Invoke();
        }

        /// <summary>读取某槽位强化等级。</summary>
        public int GetEnhanceLevel(EquipmentSlot slot)
        {
            int i = (int)slot;
            return (enhanceLevels != null && i >= 0 && i < enhanceLevels.Length) ? enhanceLevels[i] : 0;
        }

        /// <summary>设置某槽位强化等级并刷新属性（0~10）。</summary>
        public void SetEnhanceLevel(EquipmentSlot slot, int level)
        {
            int i = (int)slot;
            if (enhanceLevels == null || i < 0 || i >= enhanceLevels.Length) return;
            enhanceLevels[i] = Mathf.Clamp(level, 0, 10);
            RecalculateEquipmentBonus();
            OnEquipmentChanged?.Invoke();
        }

        /// <summary>
        /// 获取指定槽位的已装备物品
        /// </summary>
        public EquipmentData GetEquipped(EquipmentSlot slot)
        {
            return equippedItems[(int)slot];
        }

        // ================== 装备实例化 + 词条洗练 ==================

        /// <summary>
        /// 由模板克隆出一件不落盘的装备实例：属性可独立改（强化/洗练），不会污染模板资产。
        /// </summary>
        public static EquipmentData MakeInstance(EquipmentData src)
        {
            if (src == null) return null;
            // 已经是实例就直接返回，避免套娃
            if (src.IsInstance) return src;

            var inst = ScriptableObject.CreateInstance<EquipmentData>();
            inst.name = src.name + "_inst";
            inst.equipmentName = src.equipmentName;
            inst.description = src.description;
            inst.icon = src.icon;
            inst.slot = src.slot;
            inst.rarity = src.rarity;
            inst.setId = src.setId;
            inst.baseBonus = src.baseBonus;
            inst.requiredRealm = src.requiredRealm;
            inst.requiredLevel = src.requiredLevel;
            inst.sellPrice = src.sellPrice;
            inst.template = src;
            inst.polishAffixIds = new List<string>();
            return inst;
        }

        /// <summary>
        /// 洗练某个槽位的装备：按洗练配置表扣灵石，重掷词条条数与数值。
        /// </summary>
        public bool PolishEquip(EquipmentSlot slot, out string message)
        {
            message = null;
            int i = (int)slot;
            if (i < 0 || equippedItems == null || i >= equippedItems.Length || equippedItems[i] == null)
            {
                message = "该槽位没有装备，先穿上一件再来洗练";
                return false;
            }

            var eq = equippedItems[i];
            var cfg = XiuXian.Core.PolishConfigTable.Get((int)eq.rarity);
            if (cfg == null || cfg.count <= 0)
            {
                message = $"{eq.equipmentName} 这个品质没有可洗练词条";
                return false;
            }

            long stones = characterStats != null && characterStats.profile != null ? characterStats.profile.spiritStones : 0;
            if (stones < cfg.cost)
            {
                message = $"灵石不足：洗练一次需要 {cfg.cost}，当前 {stones}";
                return false;
            }

            characterStats.profile.spiritStones -= cfg.cost;

            // 第一次洗练时把模板提升为实例
            if (!eq.IsInstance)
            {
                eq = MakeInstance(eq);
                equippedItems[i] = eq;
            }

            var rolled = new List<string>();
            var used = new HashSet<string>();
            for (int n = 0; n < cfg.count; n++)
            {
                var row = XiuXian.Core.PolishTable.RollOne((int)eq.rarity, used);
                if (row == null) break;
                used.Add(row.id);
                float v = Random.Range(row.min, row.max);
                rolled.Add(row.id + ":" + v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            }

            eq.polishAffixIds = rolled;
            RecalculateEquipmentBonus();
            OnEquipmentChanged?.Invoke();

            string text = eq.GetPolishText();
            message = $"洗练完成（-{cfg.cost} 灵石）：{eq.equipmentName} {text}";
            Debug.Log("[洗练] " + message);
            if (Application.isPlaying)
                XiuXian.UI.UIManager.Instance?.ShowNotification(message);
            return true;
        }

        /// <summary>导出每槽位的洗练词条（写档用），形如 "P01:8.4;P03:42"。</summary>
        public string[] GetPolishSave()
        {
            string[] data = new string[equippedItems != null ? equippedItems.Length : 0];
            for (int i = 0; i < data.Length; i++)
            {
                var eq = equippedItems[i];
                data[i] = (eq != null && eq.polishAffixIds != null && eq.polishAffixIds.Count > 0)
                    ? string.Join(";", eq.polishAffixIds.ToArray())
                    : "";
            }
            return data;
        }

        /// <summary>读档时把词条还原到对应槽位的装备实例上。</summary>
        public void ApplyPolishSave(string[] data)
        {
            if (data == null) return;
            for (int i = 0; i < data.Length && i < equippedItems.Length; i++)
            {
                string raw = data[i];
                if (string.IsNullOrEmpty(raw)) continue;
                var eq = equippedItems[i];
                if (eq == null) continue;
                if (!eq.IsInstance)
                {
                    eq = MakeInstance(eq);
                    equippedItems[i] = eq;
                }
                var list = new List<string>();
                foreach (var part in raw.Split(';'))
                    if (!string.IsNullOrEmpty(part)) list.Add(part.Trim());
                eq.polishAffixIds = list;
            }
        }
    }
}
