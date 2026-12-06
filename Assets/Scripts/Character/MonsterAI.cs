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
        // 默认值全部来自 战斗表_Combat.csv（生成方仍可覆盖单项，如精英/副本怪）
        public float patrolRadius = XiuXian.Core.CombatTable.Value("monster_patrol_radius", 10f);     // 巡逻半径
        public float detectRange = XiuXian.Core.CombatTable.Value("monster_detect_range", 15f);      // 发现玩家距离
        public float attackRange = XiuXian.Core.CombatTable.Value("monster_attack_range", 3f);       // 攻击距离
        public float attackDamage = 35f;     // 攻击力
        public float attackCooldown = XiuXian.Core.CombatTable.Value("monster_attack_cooldown", 2f);    // 攻击间隔（秒）
        public float moveSpeed = XiuXian.Core.CombatTable.Value("monster_move_speed", 3f);

        /// <summary>是否遵守新手村安全区（只有按角色表生成的野外怪设 true；副本/秘境/爬塔/妖潮怪保持 false）</summary>
        public bool respectsSafeZone = false;

        /// <summary>实际侦测范围：受天候影响（雨雾天遮蔽灵识，怪物更晚发现玩家）。</summary>
        public float EffectiveDetectRange
        {
            get { return detectRange * XiuXian.World.WeatherSystem.DetectMul; }
        }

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

        [Header("重生")]
        public float respawnDelay = 15f;   // 死亡后多少秒在出生点重生（0或负数表示不重生）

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

        // 重生相关
        private Renderer[] cachedRenderers;
        private bool[] cachedRendererEnabled;
        private Collider[] cachedColliders;
        private bool[] cachedColliderEnabled;
        private Coroutine respawnRoutine;
        private Vector3 originalScale = Vector3.one;
        private EliteAffix elite;   // 精英词缀（可能为 null，运行时懒取，因为词缀晚于 AI 挂载）

        private void Awake()
        {
            myStats = GetComponent<CharacterStats>();
            rb = GetComponent<Rigidbody>();
            rb.freezeRotation = true;
            // 【不要开重力】部分地图（如 Boss 区域）地面只有贴图没有碰撞体，
       // 开重力会让怪物一路穿地掉出地图。统一把 Y 轴锁死，怪物直接站在生成点高度。
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
            spawnPosition = transform.position;
            originalScale = transform.localScale;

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
                XiuXian.UI.WorldHpBar.Attach(transform, XiuXian.Core.UITheme.C("ui.c180"));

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

                XiuXian.Core.AudioSystem.Play("kill");

                // 发放击杀奖励：OnKilledBy 原本无人调用，打怪其实一直不掉经验，这里统一补上
                GrantKillRewards(player);

                // 分裂词缀：死亡时爆出小妖（放在奖励之后，避免小妖的击杀计数插队）
                if (elite != null) elite.OnKilled();

                BeginRespawn();
                return;
            }

            if (state == AIState.Dead) return;

            // 精英词缀是生成后才挂上的，这里懒取一次
            if (elite == null) elite = GetComponent<EliteAffix>();

            // 掉出地图兜底：任何原因（碰撞体缺失/被挤出地表）导致掉下去，都拉回出生点
            if (transform.position.y < spawnPosition.y - 6f)
            {
                transform.position = spawnPosition;
                if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                Debug.LogWarning($"[怪物] {gameObject.name} 掉出地图，已拉回出生点");
                return;
            }

            // 延迟查找玩家
            if (player == null)
            {
                var playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null) player = playerObj.transform;
                return;
            }

            float distToPlayer = Vector3.Distance(transform.position, player.position);

            // 【安全区】野外怪在安全半径内或开局免仇恨期间不主动开战：
            // 只跳过「进入战斗状态」的判断，已有的追击/攻击会退回巡逻，数值全部来自 安全区_SafeZone.csv
            bool playerProtected = respectsSafeZone &&
                (XiuXian.Core.SafeZone.InGrace || XiuXian.Core.SafeZone.IsProtected(player.position));

            if (playerProtected)
            {
                if (state == AIState.Chase || state == AIState.Attack) state = AIState.Patrol;
            }
            else
            {
                // 状态切换
                switch (state)
                {
                    case AIState.Patrol:
                        if (distToPlayer < EffectiveDetectRange)
                            state = AIState.Chase;
                        break;
                    case AIState.Chase:
                        if (distToPlayer > EffectiveDetectRange * XiuXian.Core.CombatTable.Value("monster_leash_mul", 1.5f))
                            state = AIState.Patrol;
                        else if (distToPlayer < attackRange)
                            state = AIState.Attack;
                        break;
                    case AIState.Attack:
                        if (distToPlayer > attackRange * 1.2f)
                            state = AIState.Chase;
                        break;
                }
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
                if (rb != null && !rb.isKinematic)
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
            if (rb != null && !rb.isKinematic)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (attackTimer <= 0)
            {
                attackTimer = attackCooldown;
                var targetStats = player.GetComponent<CharacterStats>();
                if (targetStats != null)
                {
                    // 直接造成伤害，确保掉血（带上自身五行属性，玩家可能被克制多挨伤害）
                    // 狂暴词缀在残血时提高攻击力
                    float dmg = attackDamage * (elite != null ? elite.AttackMul : 1f);
                    float hpBefore = targetStats.profile.currentHealth;
                    targetStats.TakeDamage(dmg, false, myStats != null ? myStats.element : XiuXian.Data.Element.None);
                    float dealt = Mathf.Max(0f, hpBefore - targetStats.profile.currentHealth);
                    XiuXian.Combat.CombatStats.Instance.AddTaken(dealt);
                    // 吸血词缀：按实际造成的伤害回复自身
                    if (elite != null) elite.OnDealDamage(dealt);
                    // 强制刷新UI血条
                    if (XiuXian.UI.UIManager.Instance != null)
                    {
                        XiuXian.UI.UIManager.Instance.UpdateHealthBar();
                        XiuXian.UI.UIManager.Instance.UpdateManaBar();
                    }
                    Debug.Log($"[怪物攻击] 对玩家造成{Mathf.FloorToInt(attackDamage)}点伤害，玩家剩余血量：{Mathf.FloorToInt(targetStats.profile.currentHealth)}");
                }
            }
        }

        private void MoveTowards(Vector3 target, float speed)
        {
            // 重生出场缩放期间刚体是 kinematic 的，此时写 velocity 会刷警告，直接跳过
            if (rb == null || rb.isKinematic) return;

            Vector3 dir = (target - transform.position);
            dir.y = 0;
            if (dir.magnitude < 0.5f) return;
            dir.Normalize();

            if (elite != null) speed *= elite.SpeedMul;   // 疾行词缀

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

            // 播放死亡效果后进入重生等待
            rb.velocity = Vector3.zero;
            BeginRespawn();
        }

        // ================== 重生 ==================

        /// <summary>隐藏本体并在 respawnDelay 秒后于出生点满血复活</summary>
        void BeginRespawn()
        {
            // 没开重生就直接销毁，保持原行为
            if (respawnDelay <= 0f)
            {
                Destroy(gameObject, 1.5f);
                return;
            }

            CacheVisualParts();
            SetVisualAndCollider(false);

            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.isKinematic = true;
            }

            if (respawnRoutine != null) StopCoroutine(respawnRoutine);
            respawnRoutine = StartCoroutine(RespawnRoutine());
            Debug.Log($"[怪物] {gameObject.name} 已死亡，{respawnDelay:F0} 秒后在出生点重生");
        }

        System.Collections.IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDelay);
            Respawn();
        }

        /// <summary>回到出生点、满血、重置 AI 状态</summary>
        void Respawn()
        {
            transform.position = spawnPosition;

            if (myStats != null && myStats.profile != null)
            {
                myStats.profile.maxHealth = Mathf.Max(myStats.profile.maxHealth, 1f);
                myStats.profile.currentHealth = myStats.FinalMaxHealth;
                myStats.profile.currentMana = myStats.FinalMaxMana;
            }

            SetVisualAndCollider(true);

            // 重生光效：地面绿色扩散光环 + 竖直光柱
            XiuXian.Combat.RespawnEffect.Play(spawnPosition, XiuXian.Core.UITheme.C("ui.c171"));

            // 由小变大的出场缩放，缩放期间锁物理避免被挤飞
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.isKinematic = true;
            }
            StartCoroutine(ScalePopRoutine());

            state = AIState.Patrol;
            attackTimer = 0f;
            patrolWaitTimer = 0f;
            patrolTarget = spawnPosition;

            int hpNow = myStats != null && myStats.profile != null ? Mathf.FloorToInt(myStats.profile.currentHealth) : 0;
            Debug.Log($"[怪物重生] {gameObject.name} 已重生，血量 {hpNow}");
        }

        /// <summary>出场缩放：0.5倍 → 原始大小，0.25秒</summary>
        System.Collections.IEnumerator ScalePopRoutine()
        {
            float dur = 0.25f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / dur);
                transform.localScale = originalScale * Mathf.Lerp(0.5f, 1f, p);
                yield return null;
            }
            transform.localScale = originalScale;
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.velocity = Vector3.zero;
            }
        }

        void CacheVisualParts()
        {
            // 每次都重新取，并把"当前（活着时）的开关状态"一起记下来。
            // 这样重生时按快照恢复，不会把本该隐藏的胶囊体重新打开。
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            cachedRendererEnabled = new bool[cachedRenderers.Length];
            for (int i = 0; i < cachedRenderers.Length; i++)
                cachedRendererEnabled[i] = cachedRenderers[i] != null && cachedRenderers[i].enabled;

            cachedColliders = GetComponentsInChildren<Collider>(true);
            cachedColliderEnabled = new bool[cachedColliders.Length];
            for (int i = 0; i < cachedColliders.Length; i++)
                cachedColliderEnabled[i] = cachedColliders[i] != null && cachedColliders[i].enabled;
        }

        void SetVisualAndCollider(bool on)
        {
            if (cachedRenderers != null)
            {
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    if (cachedRenderers[i] == null) continue;
                    cachedRenderers[i].enabled = on && (cachedRendererEnabled == null ? true : cachedRendererEnabled[i]);
                }
            }
            if (cachedColliders != null)
            {
                for (int i = 0; i < cachedColliders.Length; i++)
                {
                    if (cachedColliders[i] == null) continue;
                    cachedColliders[i].enabled = on && (cachedColliderEnabled == null ? true : cachedColliderEnabled[i]);
                }
            }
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

            // Boss 击杀产出灵玉（数量/每日上限在 抽奖产出_GachaIncome.csv）
            if (Application.isPlaying && dropType == "boss" && killer.CompareTag("Player"))
                XiuXian.Gacha.GachaIncome.Award("boss_kill");

            // 任务系统：击杀玩家者计数（两条死亡路径都会走到这里）
            if (Application.isPlaying && killer.CompareTag("Player"))
            {
                Quest.QuestBridge.PublishKill(myStats != null ? myStats.profile.characterName : name);
                XiuXian.Combat.CombatStats.Instance.AddKill(
                    myStats != null ? myStats.profile.characterName : name, expReward, spiritStoneReward);
                XiuXian.Core.AchievementSystem.Instance.OnKill(myStats != null ? myStats.profile.characterName : name);
                XiuXian.Core.AchievementSystem.Instance.OnSpiritEarned(spiritStoneReward);

                // 灵兽：给出战灵兽涨经验，并按灵兽表判定一次捕捉（表里没配这只兽就跳过）
                string deadName = myStats != null ? myStats.profile.characterName : name;
                XiuXian.Pet.PetManager.OnPlayerKill(deadName, expReward);
                XiuXian.Pet.PetManager.TryCapture(deadName);
            }

            if (Application.isPlaying)
                XiuXian.UI.FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 2.6f,
                    $"击败！经验+{expReward} 灵石+{spiritStoneReward} 修为+{cultivationReward}",
                    XiuXian.Core.UITheme.C("pal.fx_damage"), 20f);

            if (!string.IsNullOrEmpty(dropText))
                XiuXian.UI.FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 3.2f,
                    dropText, XiuXian.Core.UITheme.C("ui.c172"), 20f);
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

                // 掉到地上发光，走近自动拾取（不再直接塞进背包）
                Vector3 dropPos = transform.position
                    + new Vector3(Random.Range(-1.1f, 1.1f), 0f, Random.Range(-1.1f, 1.1f));
                XiuXian.Combat.LootDrop.Spawn(dropPos, item.itemName, count, itemToGive);
                got.Add(item.itemName + "x" + count);
            }

            if (got.Count == 0) return null;
            string text = "掉落 " + string.Join("、", got);
            Debug.Log("[掉落] " + text);
            return text;
        }

        /// <summary>克隆装备并随机浮动数值（区间在 掉落权重表_DropWeight.csv），返回新的 ItemData（不影响原 ScriptableObject）。</summary>
        private ItemData MakeRandomizedEquipment(ItemData baseItem)
        {
            float lo = XiuXian.Core.DropWeightTable.Value("equip_roll_min", 0.9f);
            float hi = XiuXian.Core.DropWeightTable.Value("equip_roll_max", 1.1f);
            if (hi < lo) hi = lo;
            float mult = Random.Range(lo, hi);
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
