using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Character
{
    /// <summary>
    /// 角色属性管理器 —— 挂在主角 GameObject 上
    /// 负责：属性计算、升级、回血回蓝、装备属性加成汇总
    /// </summary>
    public class CharacterStats : MonoBehaviour
    {
        [Header("角色档案")]
        public CharacterProfile profile;

        [Header("装备加成（由 InventorySystem 更新）")]
        public AttributeBonus equipmentBonus;

        [Header("Buff加成（临时效果）")]
        public AttributeBonus buffBonus;

        // ====== 计算后的最终属性（只读） ======
        public float FinalMaxHealth => profile.maxHealth + equipmentBonus.maxHealth + buffBonus.maxHealth;
        public float FinalMaxMana => profile.maxMana + equipmentBonus.maxMana + buffBonus.maxMana;
        public float FinalAttack => profile.attack + equipmentBonus.attack + buffBonus.attack;
        public float FinalDefense => profile.defense + equipmentBonus.defense + buffBonus.defense;
        public float FinalSpeed => profile.speed + equipmentBonus.speed + buffBonus.speed;
        public float FinalCritRate => Mathf.Clamp01(profile.critRate + equipmentBonus.critRate + buffBonus.critRate);
        public float FinalCritDamage => profile.critDamage + equipmentBonus.critDamage + buffBonus.critDamage;

        /// <summary>修炼速度倍率：基础值 + 装备/Buff 加成（悟道丹等临时加成走这里）。</summary>
        public float FinalCultivationSpeed => Mathf.Max(0.1f,
            profile.cultivationSpeed + equipmentBonus.cultivationSpeed + buffBonus.cultivationSpeed);

        // 事件系统，供 UI 监听
        public System.Action OnHealthChanged;
        public System.Action OnManaChanged;
        public System.Action OnLevelUp;
        public System.Action OnStatsChanged;

        private void Awake()
        {
            if (profile == null)
                profile = new CharacterProfile();
        }

        private void Start()
        {
            // 旧存档兼容：realmExp 为新增字段，缺失时用历史总经验迁移
            if (profile.realmExp <= 0 && profile.experience > 0)
                profile.realmExp = profile.experience;
            // 不主动改 level，等读档完成后由突破逻辑处理同步
        }

        // ============= 生命值 =============

        /// <summary>
        /// 受伤扣血
        /// </summary>
        /// <summary>护心镜免死冷却（秒），60秒内只能触发一次。</summary>
        float heartMirrorTimer;
        /// <summary>受击闪白计时。</summary>
        float flashTimer;
        Color originalColor;
        bool colorCached;

        void CacheColor()
        {
            if (colorCached) return;
            var r = GetComponent<Renderer>();
            if (r != null && r.material != null) { originalColor = r.material.color; colorCached = true; }
        }

        public void TakeDamage(float damage)
        {
            TakeDamage(damage, false);
        }

        /// <summary>
        /// 受伤扣血（isCritical 仅影响飘字样式）
        /// </summary>
        public void TakeDamage(float damage, bool isCritical)
        {
            float actualDamage = Mathf.Max(1, damage - FinalDefense * 0.5f);
            profile.currentHealth = Mathf.Max(0, profile.currentHealth - actualDamage);

            ShowDamageFeedback(actualDamage, isCritical);

            OnHealthChanged?.Invoke();

            // 护心镜：玩家濒死时免死一次（60秒冷却）
            if (profile.currentHealth <= 0 && CompareTag("Player"))
            {
                if (heartMirrorTimer <= 0f && WearingHeartMirror())
                {
                    profile.currentHealth = Mathf.Max(1f, FinalMaxHealth * 0.15f);
                    heartMirrorTimer = 60f;
                    OnHealthChanged?.Invoke();
                    XiuXian.UI.UIManager.Instance?.ShowNotification("护心镜一震，挡下致命一击！（+15%血）");
                    return;
                }
                OnDeath();
            }
        }

        /// <summary>检查是否穿了护心镜（已穿戴装备里名字含"护心镜"）。</summary>
        bool WearingHeartMirror()
        {
            var inv = GetComponent<XiuXian.Inventory.InventorySystem>();
            if (inv == null || inv.equippedItems == null) return false;
            foreach (var eq in inv.equippedItems)
            {
                if (eq != null && eq.equipmentName != null && eq.equipmentName.Contains("护心镜")) return true;
            }
            return false;
        }

        /// <summary>
        /// 受击视觉反馈：伤害飘字 + 玩家受击镜头震动
        /// </summary>
        private void ShowDamageFeedback(float actualDamage, bool isCritical)
        {
            if (!Application.isPlaying) return;

            bool isPlayer = CompareTag("Player");
            Vector3 pos = transform.position + Vector3.up * 1.9f
                        + new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.35f, 0.35f));

            if (isCritical)
                XiuXian.UI.FloatingTextManager.Spawn(pos, $"暴击 {actualDamage:F0}!", new Color(1f, 0.55f, 0.1f), 34f);
            else
            {
                Color c = isPlayer ? new Color(1f, 0.35f, 0.3f) : Color.white;
                XiuXian.UI.FloatingTextManager.Spawn(pos, actualDamage.ToString("F0"), c, isPlayer ? 26f : 22f);
            }

            if (isPlayer && XiuXian.Camera.CameraController.Instance != null)
                XiuXian.Camera.CameraController.Instance.Shake(0.18f, 0.25f);

            // 受击闪白：怪和玩家都闪红一下
            flashTimer = 0.12f;
            CacheColor();
        }

        /// <summary>
        /// 回血
        /// </summary>
        public void Heal(float amount)
        {
            profile.currentHealth = Mathf.Min(FinalMaxHealth, profile.currentHealth + amount);
            OnHealthChanged?.Invoke();
        }

        /// <summary>
        /// 按百分比回血
        /// </summary>
        public void HealPercent(float percent)
        {
            Heal(FinalMaxHealth * percent);
        }

        // ============= 法力值 =============

        /// <summary>
        /// 消耗法力
        /// </summary>
        public bool ConsumeMana(float cost)
        {
            if (profile.currentMana < cost) return false;
            profile.currentMana -= cost;
            OnManaChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 回蓝
        /// </summary>
        public void RestoreMana(float amount)
        {
            profile.currentMana = Mathf.Min(FinalMaxMana, profile.currentMana + amount);
            OnManaChanged?.Invoke();
        }

        // ============= 经验与升级 =============

        /// <summary>
        /// 获得经验：累加到境界内经验 realmExp，按当前境界每级需求换算 1-9 级。
        /// 满 9 级后经验继续积攒（用于突破后按新境界折算）。
        /// </summary>
        public void GainExperience(long exp)
        {
            if (exp <= 0) return;
            profile.experience += exp;
            // 只累积经验，不自动升级；手动点升级按钮才升
            profile.realmExp += exp;
            OnStatsChanged?.Invoke();
        }

        /// <summary>
        /// 手动升级一级：检查经验够不够升一级，够就升一级并应用属性加成。
        /// </summary>
        public bool TryLevelUp()
        {
            if (profile.level >= 9)
            {
                Debug.Log("[升级] 已达本境界9级，无法再升");
                return false;
            }
            long step = profile.GetRealmLevelStepExp();
            long need = (profile.level) * step; // 升到下一级需要的累计经验
            if (profile.realmExp < need)
            {
                Debug.Log($"[升级] 经验不足，需 {need} 当前 {profile.realmExp}");
                return false;
            }
            profile.level++;
            ApplyLevelGain();
            OnStatsChanged?.Invoke();
            Debug.Log($"[升级] 升到 {profile.level} 级！");
            return true;
        }

        /// <summary>
        /// 升级处理：提升基础属性（境界内等级由 profile.level 反映，不再自增）。
        /// </summary>
        private void ApplyLevelGain()
        {
            float healthGain = 20f;
            float manaGain = 10f;
            float attackGain = 3f;
            float defenseGain = 2f;

            switch (profile.characterClass)
            {
                case CharacterClass.Swordsman:
                    attackGain = 5f; defenseGain = 2f;
                    break;
                case CharacterClass.Mage:
                    attackGain = 3f; manaGain = 20f; defenseGain = 1f;
                    break;
                case CharacterClass.Body:
                    healthGain = 40f; attackGain = 4f; defenseGain = 4f;
                    manaGain = 3f;
                    break;
                case CharacterClass.Alchemist:
                    healthGain = 15f; attackGain = 2f; defenseGain = 3f;
                    break;
                case CharacterClass.Talisman:
                    attackGain = 4f; manaGain = 15f;
                    break;
            }

            profile.maxHealth += healthGain;
            profile.maxMana += manaGain;
            profile.attack += attackGain;
            profile.defense += defenseGain;
            profile.speed += 0.5f;

            // 升级回满
            profile.currentHealth = FinalMaxHealth;
            profile.currentMana = FinalMaxMana;

            Debug.Log($"[升级] {profile.characterName} 达到 {profile.GetRealmName()} {profile.level} 级！");
            OnLevelUp?.Invoke();
            OnHealthChanged?.Invoke();
            OnManaChanged?.Invoke();

            // 玩家升级触发自动存档（怪身上也挂 CharacterStats，只给玩家存）
            if (CompareTag("Player"))
                XiuXian.Core.GameManager.Instance?.AutoSave();
        }

        // ============= 死亡 =============

        private void OnDeath()
        {
            Debug.Log($"[死亡] {profile.characterName} 陨落了！");

            // 只有玩家走死亡惩罚流程，怪死亡不处理（掉落/经验已在 MonsterAI.GrantKillRewards 做）
            if (!CompareTag("Player")) return;

            // 1) 扣 10% 当前修为（至少扣 1，不能变负）
            long lost = System.Math.Max(1, (long)(profile.cultivationPoints * 0.10f));
            profile.cultivationPoints = System.Math.Max(0, profile.cultivationPoints - lost);

            // 2) 回村复活：传送到青石村出生点，回满 50% 血
            profile.currentHealth = FinalMaxHealth * 0.5f;
            profile.currentMana = FinalMaxMana * 0.5f;
            OnHealthChanged?.Invoke();
            OnManaChanged?.Invoke();

            var tr = GetComponent<Transform>();
            if (tr != null) tr.position = new Vector3(0f, 1f, 0f);

            XiuXian.UI.UIManager.Instance?.ShowNotification(
                $"你气绝身亡，被同门抬回青石村……修为-{lost}（-10%），半血复活。");
            Debug.Log($"[死亡] 玩家回村复活，扣除修为 {lost}");
        }

        // ============= 自然恢复（每帧微恢复） =============

        private void Update()
        {
            if (heartMirrorTimer > 0) heartMirrorTimer -= Time.deltaTime;

            // 受击闪白
            if (flashTimer > 0)
            {
                flashTimer -= Time.deltaTime;
                var r = GetComponent<Renderer>();
                if (r != null && r.material != null)
                {
                    CacheColor();
                    r.material.color = Color.Lerp(Color.white, originalColor, Mathf.Clamp01(1f - flashTimer / 0.12f));
                }
            }

            // 脱离战斗后缓慢恢复（简化版：始终缓慢回血回蓝）
            if (profile.currentHealth < FinalMaxHealth)
            {
                profile.currentHealth += FinalMaxHealth * 0.01f * Time.deltaTime;
                profile.currentHealth = Mathf.Min(profile.currentHealth, FinalMaxHealth);
            }
            if (profile.currentMana < FinalMaxMana)
            {
                profile.currentMana += FinalMaxMana * 0.02f * Time.deltaTime;
                profile.currentMana = Mathf.Min(profile.currentMana, FinalMaxMana);
            }
        }
    }
}
