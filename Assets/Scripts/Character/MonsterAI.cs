using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Character
{
    /// <summary>
    /// 简易怪物 AI —— 挂在怪物 GameObject 上
    /// 行为：在出生点附近巡逻，发现玩家后追击和攻击
    /// </summary>
    [RequireComponent(typeof(CharacterStats))]
    [RequireComponent(typeof(Rigidbody))]
    public class MonsterAI : MonoBehaviour
    {
        [Header("AI 设置")]
        public float patrolRadius = 10f;     // 巡逻半径
        public float detectRange = 15f;      // 发现玩家距离
        public float attackRange = 3f;       // 攻击距离
        public float attackDamage = 10f;     // 攻击力
        public float attackCooldown = 2f;    // 攻击间隔（秒）
        public float moveSpeed = 3f;

        [Header("经验奖励")]
        public long expReward = 50;
        public long spiritStoneReward = 10;
        public long cultivationReward = 30;   // 击杀同时给修为，支撑境界突破

        [System.Serializable]
        public class DropEntry
        {
            public string itemName;    // 掉落物品名（与 Assets/Data/Items 里的 ItemData.itemName 一致）
            [Range(0f, 1f)]
            public float chance = 0.1f; // 掉率
            public int minCount = 1;
            public int maxCount = 1;
        }

        [Header("物品掉落")]
        public DropEntry[] drops;      // 为空则不掉物品

        [Header("CSV 掉落表标签（运行时设置，优先于 drops）")]
        public string sceneTag;        // 对应 CSV 的 scene，如"炼气副本"
        public string dropType = "normal"; // normal/elite/boss

        private enum AIState { Patrol, Chase, Attack, Dead }

        private CharacterStats myStats;
        private Rigidbody rb;
        private Transform player;
        private Vector3 spawnPosition;
        private Vector3 patrolTarget;
        private AIState state = AIState.Patrol;
        private float attackTimer;
        private float patrolWaitTimer;

        private void Awake()
        {
            myStats = GetComponent<CharacterStats>();
            rb = GetComponent<Rigidbody>();
            rb.freezeRotation = true;
            rb.useGravity = true;
            spawnPosition = transform.position;

            // 设置怪物基础名称
            if (myStats.profile.characterName == "无名修士")
                myStats.profile.characterName = "妖兽";
        }

        private void Start()
        {
            // 查找玩家
            var playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
                player = playerObj.transform;

            // 头顶血条（受击才显示，满血自动隐藏）
            if (Application.isPlaying)
                XiuXian.UI.WorldHpBar.Attach(transform, new Color(1f, 0.25f, 0.2f));

            // 名字兜底：副本怪等由生成方在 AddComponent 之后才写 profile，
            // Awake 里改不到；放到 Start（所有 Awake 之后）保证击杀计数用的
            // 目标名与任务表一致。空名或预制体残留的默认名都归一为「妖兽」。
            if (myStats != null && myStats.profile != null &&
                (string.IsNullOrEmpty(myStats.profile.characterName) || myStats.profile.characterName == "无名修士"))
                myStats.profile.characterName = "妖兽";
        }

        private void Update()
        {
            // ESC 暂停：怪物移动用 rb.velocity 直接赋值、不依赖 deltaTime，
            // 必须显式冻结，否则暂停时妖兽照样追着玩家砍。
            if (XiuXian.UI.UIManager.Instance != null && XiuXian.UI.UIManager.Instance.IsPaused) return;

            // 死亡检测
            if (myStats != null && myStats.profile.currentHealth <= 0 && state != AIState.Dead)
            {
                state = AIState.Dead;
                rb.velocity = Vector3.zero;

                // 发放击杀奖励：OnKilledBy 原本无人调用，打怪其实一直不掉经验，这里统一补上
                GrantKillRewards(player);

                Destroy(gameObject, 1.5f);
                return;
            }

            if (state == AIState.Dead) return;

            // 延迟查找玩家
            if (player == null)
            {
                var playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null) player = playerObj.transform;
                return;
            }

            float distToPlayer = Vector3.Distance(transform.position, player.position);

            // 状态切换
            switch (state)
            {
                case AIState.Patrol:
                    if (distToPlayer < detectRange)
                        state = AIState.Chase;
                    break;
                case AIState.Chase:
                    if (distToPlayer > detectRange * 1.5f)
                        state = AIState.Patrol;
                    else if (distToPlayer < attackRange)
                        state = AIState.Attack;
                    break;
                case AIState.Attack:
                    if (distToPlayer > attackRange * 1.2f)
                        state = AIState.Chase;
                    break;
            }

            // 执行状态
            switch (state)
            {
                case AIState.Patrol: DoPatrol(); break;
                case AIState.Chase:  DoChase();  break;
                case AIState.Attack: DoAttack(); break;
            }
        }

        private void DoPatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) < 1f || patrolWaitTimer > 0)
            {
                patrolWaitTimer -= Time.deltaTime;
                if (patrolWaitTimer <= 0)
                {
                    patrolTarget = spawnPosition + new Vector3(
                        Random.Range(-patrolRadius, patrolRadius), 0,
                        Random.Range(-patrolRadius, patrolRadius)
                    );
                    patrolWaitTimer = Random.Range(1f, 3f);
                }
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
                return;
            }

            MoveTowards(patrolTarget, moveSpeed * 0.5f);
        }

        private void DoChase()
        {
            if (player == null) return;
            MoveTowards(player.position, moveSpeed);
        }

        private void DoAttack()
        {
            attackTimer -= Time.deltaTime;
            rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (attackTimer <= 0)
            {
                attackTimer = attackCooldown;
                var targetStats = player.GetComponent<CharacterStats>();
                if (targetStats != null)
                {
                    targetStats.TakeDamage(attackDamage);
                }
            }
        }

        private void MoveTowards(Vector3 target, float speed)
        {
            Vector3 dir = (target - transform.position);
            dir.y = 0;
            if (dir.magnitude < 0.5f) return;
            dir.Normalize();

            rb.velocity = new Vector3(dir.x * speed, rb.velocity.y, dir.z * speed);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(dir),
                5f * Time.deltaTime
            );
        }

        // ================== 受伤与死亡 ==================

        /// <summary>
        /// 被击败时调用（兼容外部显式击杀；死亡检测内部已统一发放奖励）
        /// </summary>
        public void OnKilledBy(Transform killer)
        {
            if (state == AIState.Dead) return;
            state = AIState.Dead;

            GrantKillRewards(killer);

            // 播放死亡效果后销毁
            rb.velocity = Vector3.zero;
            Destroy(gameObject, 1.5f);
        }

        /// <summary>
        /// 发放击杀奖励并飘字提示
        /// </summary>
        private void GrantKillRewards(Transform killer)
        {
            if (killer == null) return;
            var killerStats = killer.GetComponent<CharacterStats>();
            if (killerStats == null) return;

            // 先加灵石再给经验：GainExperience 内部会触发属性刷新（HUD 重读灵石），
            // 顺序反了 HUD 就会漏掉这波灵石、与商城标题数值不一致。
            killerStats.profile.spiritStones += spiritStoneReward;
            killerStats.GainExperience(expReward);

            // 击杀也给修为：走 CultivationSystem 入口，修为足够时自动推进小阶段
            if (cultivationReward > 0)
            {
                var killerCult = killer.GetComponent<XiuXian.Cultivation.CultivationSystem>();
                if (killerCult != null) killerCult.AddCultivationPoints(cultivationReward);
            }

            Debug.Log($"[击杀] 获得 {expReward} 经验, {spiritStoneReward} 灵石, {cultivationReward} 修为");

            // 物品掉落：按掉落表逐条 roll，命中的直接进击杀者背包
            string dropText = RollDrops(killer);

            // 任务系统：击杀玩家者计数（两条死亡路径都会走到这里）
            if (Application.isPlaying && killer.CompareTag("Player"))
                Quest.QuestBridge.PublishKill(myStats != null ? myStats.profile.characterName : name);

            if (Application.isPlaying)
                XiuXian.UI.FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 2.6f,
                    $"击败！经验+{expReward} 灵石+{spiritStoneReward} 修为+{cultivationReward}",
                    new Color(1f, 0.85f, 0.3f), 20f);

            if (!string.IsNullOrEmpty(dropText))
                XiuXian.UI.FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 3.2f,
                    dropText, new Color(0.4f, 1f, 0.55f), 20f);
        }

        /// <summary>
        /// 按掉落表 roll 物品并放入击杀者背包，返回用于飘字的汇总文本（无掉落返回空）。
        /// 优先走 CSV 掉落表（sceneTag 非空时），CSV 没配才回退到代码写死的 drops。
        /// </summary>
        private string RollDrops(Transform killer)
        {
            var inv = killer.GetComponent<XiuXian.Inventory.InventorySystem>();
            if (inv == null) return null;

            // 1) CSV 掉落表优先
            DropEntry[] table = drops;
            if (!string.IsNullOrEmpty(sceneTag))
            {
                var csvDrops = XiuXian.Core.DropTableRegistry.Roll(sceneTag, dropType, XiuXian.Core.ItemLookup.Instance);
                if (csvDrops != null && csvDrops.Count > 0)
                    table = csvDrops.ToArray();
            }

            if (table == null || table.Length == 0) return null;
            var db = XiuXian.Core.GameManager.Instance != null
                ? XiuXian.Core.GameManager.Instance.itemDatabase : null;
            if (db == null) return null;

            var got = new System.Collections.Generic.List<string>();
            foreach (var d in table)
            {
                if (d == null || string.IsNullOrEmpty(d.itemName)) continue;
                if (Random.value > d.chance) continue;

                XiuXian.Data.ItemData item = null;
                foreach (var it in db)
                {
                    if (it != null && it.itemName == d.itemName) { item = it; break; }
                }
                if (item == null) continue;

                int count = Mathf.Max(1, Random.Range(d.minCount, d.maxCount + 1));

                // 装备掉落：克隆一份并随机 ±10% 数值（同件装备掉落属性浮动）
                ItemData itemToGive = item;
                if (item.itemType == ItemType.Equipment && item.linkedEquipment != null)
                    itemToGive = MakeRandomizedEquipment(item);

                int leftover = inv.AddItem(itemToGive, count);
                int real = count - leftover;
                if (real > 0) got.Add(item.itemName + "x" + real);
            }

            if (got.Count == 0) return null;
            string text = "获得 " + string.Join("、", got);
            Debug.Log("[掉落] " + text);
            return text;
        }

        /// <summary>克隆装备并随机 ±10% 数值，返回新的 ItemData（不影响原 ScriptableObject）。</summary>
        private ItemData MakeRandomizedEquipment(ItemData baseItem)
        {
            float mult = Random.Range(0.9f, 1.1f);
            var newEquip = Object.Instantiate(baseItem.linkedEquipment);
            newEquip.baseBonus.attack *= mult;
            newEquip.baseBonus.defense *= mult;
            newEquip.baseBonus.maxHealth *= mult;
            newEquip.baseBonus.maxMana *= mult;
            newEquip.name = baseItem.linkedEquipment.name + "_roll" + Random.Range(100, 999);

            var newItem = Object.Instantiate(baseItem);
            newItem.linkedEquipment = newEquip;
            // 名字后加 +x.x% 标识（可选，便于辨认）
            string pct = mult >= 1f ? $"+{(mult - 1f) * 100:F0}%" : $"{(mult - 1f) * 100:F0}%";
            newItem.itemName = baseItem.itemName + " " + pct;
            return newItem;
        }
    }
}
