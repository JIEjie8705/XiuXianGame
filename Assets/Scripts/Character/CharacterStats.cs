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

        [Header("图鉴加成（集齐图鉴永久生效，由 AchievementSystem 写入）")]
        public AttributeBonus codexBonus;

        [Header("经脉加成（打通穴位永久生效，由 MeridianSystem 写入）")]
        public AttributeBonus meridianBonus;

        // ====== 计算后的最终属性（只读） ======
        public float FinalMaxHealth => profile.maxHealth + equipmentBonus.maxHealth + buffBonus.maxHealth + codexBonus.maxHealth + meridianBonus.maxHealth;
        public float FinalMaxMana => profile.maxMana + equipmentBonus.maxMana + buffBonus.maxMana + codexBonus.maxMana + meridianBonus.maxMana;
        public float FinalAttack => profile.attack + equipmentBonus.attack + buffBonus.attack + codexBonus.attack + meridianBonus.attack;
        public float FinalDefense => profile.defense + equipmentBonus.defense + buffBonus.defense + codexBonus.defense + meridianBonus.defense;
        public float FinalSpeed => profile.speed + equipmentBonus.speed + buffBonus.speed + codexBonus.speed + meridianBonus.speed;
        public float FinalCritRate => Mathf.Clamp01(profile.critRate + equipmentBonus.critRate + buffBonus.critRate + codexBonus.critRate + meridianBonus.critRate);
        public float FinalCritDamage => profile.critDamage + equipmentBonus.critDamage + buffBonus.critDamage + codexBonus.critDamage + meridianBonus.critDamage;

        /// <summary>修炼速度倍率：基础值 + 装备/Buff/图鉴/经脉加成（悟道丹等临时加成走这里）。下限来自 成长表_Growth.csv。</summary>
        public float FinalCultivationSpeed => Mathf.Max(XiuXian.Core.GrowthTable.Value("cultivation_speed_min", 0.1f),
            profile.cultivationSpeed + equipmentBonus.cultivationSpeed + buffBonus.cultivationSpeed + codexBonus.cultivationSpeed + meridianBonus.cultivationSpeed);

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
            // 进游戏直接回满血量和蓝量，避免读档残留导致不满血
            profile.currentHealth = FinalMaxHealth;
            profile.currentMana = FinalMaxMana;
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

        /// <summary>自身五行属性（被攻击时决定相克关系），由角色表/怪物工厂设置</summary>
        public XiuXian.Data.Element element = XiuXian.Data.Element.None;

        /// <summary>无敌帧剩余时间（秒）：闪避冲刺期间挡住伤害，是闪避手感的核心。</summary>
        float invulnTimer;
        /// <summary>当前是否处于无敌帧。</summary>
        public bool IsInvulnerable { get { return invulnTimer > 0f; } }

        /// <summary>开启一段无敌帧（取最长，不叠加覆盖），时长来自 战斗表_Combat.csv。</summary>
        public void SetInvulnerable(float seconds)
        {
            if (seconds > invulnTimer) invulnTimer = seconds;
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
            TakeDamage(damage, isCritical, XiuXian.Data.Element.None);
        }

        /// <summary>
        /// 受伤扣血（带攻击方元素，内部结算五行相克倍率）
        /// </summary>
        public void TakeDamage(float damage, bool isCritical, XiuXian.Data.Element attackElement)
        {
            // 无敌帧（闪避冲刺中）：这一下完全挡掉，并给玩家一个「闪避」反馈
            if (invulnTimer > 0f)
            {
                if (Application.isPlaying && CompareTag("Player"))
                {
                    Vector3 p = transform.position + Vector3.up * 2.1f;
                    XiuXian.UI.FloatingTextManager.Spawn(p, "闪避", XiuXian.Core.UITheme.C("pal.gold_light"), 26f);
                    XiuXian.Core.AudioSystem.Play("dodge");
                }
                return;
            }

            // 五行相克：金克木木克土土克水水克火火克金
            float elemMul = XiuXian.Combat.ElementSystem.GetMultiplier(attackElement, element);
            // 减伤系数与伤害下限来自 战斗表_Combat.csv
            float defRate = XiuXian.Core.CombatTable.Value("def_mitigation", 0.1f);
            float minDmg = XiuXian.Core.CombatTable.Value("min_damage", 5f);
            float actualDamage = Mathf.Max(minDmg, (damage - FinalDefense * defRate) * elemMul);

            // 精英词缀·坚韧：受到的伤害按词缀数值减免
            var elite = GetComponent<EliteAffix>();
            if (elite != null) actualDamage *= elite.DamageTakenMul;

            profile.currentHealth = Mathf.Max(0, profile.currentHealth - actualDamage);

            // 打坐中被攻击 → 入定被打断（避免"边挨打边涨修为"）
            if (CompareTag("Player"))
            {
                var cult = GetComponent<XiuXian.Cultivation.CultivationSystem>();
                if (cult != null && cult.isMeditating) cult.InterruptMeditation();
            }

            ShowDamageFeedback(actualDamage, isCritical);

            // 克制/抵抗飘字：让玩家看得见五行起作用了
            if (Application.isPlaying && elemMul > 1.01f)
            {
                string hint = XiuXian.Combat.ElementSystem.GetHint(elemMul);
                if (!string.IsNullOrEmpty(hint))
                {
                    Vector3 p = transform.position + Vector3.up * 2.3f;
                    XiuXian.UI.FloatingTextManager.Spawn(p, $"{hint} ×{elemMul:0.0}",
                        XiuXian.Combat.ElementSystem.GetColor(attackElement), 24f);
                }
            }

            OnHealthChanged?.Invoke();

            // 护心镜：玩家濒死时免死一次（60秒冷却）
            if (profile.currentHealth <= 0 && CompareTag("Player"))
            {
                if (heartMirrorTimer <= 0f && WearingHeartMirror())
                {
                    profile.currentHealth = Mathf.Max(1f, FinalMaxHealth * 0.15f);
                    heartMirrorTimer = 60f;
                    OnHealthChanged?.Invoke();
                    XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("STAT_DeathBlocker", "护心镜一震，挡下致命一击！（+15%血）"));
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
                XiuXian.UI.FloatingTextManager.Spawn(pos, $"暴击 {actualDamage:F0}!", XiuXian.Core.UITheme.C("ui.c163"), 34f);
            else
            {
                Color c = isPlayer ? XiuXian.Core.UITheme.C("ui.c048") : Color.white;
                XiuXian.UI.FloatingTextManager.Spawn(pos, actualDamage.ToString("F0"), c, isPlayer ? 26f : 22f);
            }

            // 音效：打怪是命中声（暴击更脆），自己挨打是闷响
            XiuXian.Core.AudioSystem.Play(isPlayer ? "hurt" : (isCritical ? "hit_crit" : "hit"));

            if (isPlayer && XiuXian.Camera.CameraController.Instance != null)
                XiuXian.Camera.CameraController.Instance.Shake(0.18f, 0.25f);

            // 受击闪白：怪和玩家都闪红一下
            flashTimer = 0.12f;
            CacheColor();

            // 顿帧：暴击/玩家挨打时轻微卡一下，是打击感的主要来源（三档时长来自 战斗表_Combat.csv）
            float stopCrit = XiuXian.Core.CombatTable.Value("hitstop_crit", 0.075f);
            float stopHurt = XiuXian.Core.CombatTable.Value("hitstop_player_hurt", 0.05f);
            float stopNormal = XiuXian.Core.CombatTable.Value("hitstop_normal", 0.028f);
            HitStop(isCritical ? stopCrit : (isPlayer ? stopHurt : stopNormal));
        }

        // ============ 顿帧（hit stop） ============
        Coroutine hitStopCo;

        void HitStop(float dur)
        {
            if (!Application.isPlaying) return;
            if (Time.timeScale <= 0.01f) return;   // 游戏已暂停，不去抢 timeScale
            if (hitStopCo != null) return;         // 上一段还没恢复完，叠着会卡死
            hitStopCo = StartCoroutine(HitStopRoutine(dur));
        }

        System.Collections.IEnumerator HitStopRoutine(float dur)
        {
            float prev = Time.timeScale;
            Time.timeScale = Mathf.Max(0.05f, prev * 0.35f);
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            // 期间若被 ESC 暂停（timeScale 归零），保持暂停状态，不强行恢复
            if (Time.timeScale > 0.01f) Time.timeScale = prev;
            hitStopCo = null;
        }

        /// <summary>
        /// 回血
        /// </summary>
        public void Heal(float amount)
        {
            float before = profile.currentHealth;
            profile.currentHealth = Mathf.Min(FinalMaxHealth, profile.currentHealth + amount);
            OnHealthChanged?.Invoke();
            if (Application.isPlaying && CompareTag("Player"))
                XiuXian.Combat.CombatStats.Instance.AddHeal(profile.currentHealth - before);

            if (Application.isPlaying && profile.currentHealth - before >= 1f)
                XiuXian.Core.AudioSystem.Play("heal");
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
        /// 手动刷新所有属性，升级技能/加buff后调用
        /// </summary>
        public void RefreshStats()
        {
            // 触发UI和伤害系统重新读取最终属性
            OnStatsChanged?.Invoke();
        }

        /// <summary>是否已经死亡</summary>
        public bool IsDead()
        {
            return profile != null && profile.currentHealth <= 0;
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
            if (CompareTag("Player") && Application.isPlaying)
                XiuXian.Core.AchievementSystem.Instance.OnLevel(profile.level);
            XiuXian.Core.AudioSystem.Play("levelup");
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

            // 1) 扣当前修为（比例来自 成长表_Growth.csv，至少扣 1，不能变负）
            //    仙缘等级带 revive_free 的，每天可免罚复活一次（日期记在 VipState.reviveDay）
            bool freeRevive = false;
            var gm = XiuXian.Core.GameManager.Instance;
            var vipRow = XiuXian.Vip.VipSystem.Row;
            if (vipRow != null && vipRow.reviveFree > 0 && gm != null && gm.vip != null &&
                gm.vip.reviveDay != XiuXian.Vip.VipSystem.Today)
            {
                gm.vip.reviveDay = XiuXian.Vip.VipSystem.Today;
                freeRevive = true;
            }

            float deathPenalty = XiuXian.Core.GrowthTable.Value("death_cultivation_penalty", 0.10f);
            long lost = freeRevive ? 0 : System.Math.Max(1, (long)(profile.cultivationPoints * deathPenalty));
            if (lost > 0) profile.cultivationPoints = System.Math.Max(0, profile.cultivationPoints - lost);

            // 2) 回村复活：传送到青石村出生点，回满 50% 血
            profile.currentHealth = FinalMaxHealth * 0.5f;
            profile.currentMana = FinalMaxMana * 0.5f;
            OnHealthChanged?.Invoke();
            OnManaChanged?.Invoke();

            var tr = GetComponent<Transform>();
            if (tr != null) tr.position = new Vector3(0f, 1f, 0f);

            XiuXian.UI.UIManager.Instance?.ShowNotification(
                freeRevive
                    ? "仙缘护体，本次陨落不扣修为，半血复活。"
                    : $"你气绝身亡，被同门抬回青石村……修为-{lost}（-10%），半血复活。");
            Debug.Log(freeRevive
                ? "[死亡] 仙缘免罚复活，修为未扣"
                : $"[死亡] 玩家回村复活，扣除修为 {lost}");
        }

        // ============= 自然恢复（每帧微恢复） =============

        private void Update()
        {
            if (heartMirrorTimer > 0) heartMirrorTimer -= Time.deltaTime;
            if (invulnTimer > 0) invulnTimer -= Time.deltaTime;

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

            // 先关闭自动回血，测试掉血效果
            // if (profile.currentHealth < FinalMaxHealth)
            // {
            //     profile.currentHealth += FinalMaxHealth * 0.01f * Time.deltaTime;
            //     profile.currentHealth = Mathf.Min(profile.currentHealth, FinalMaxHealth);
            // }
            if (profile.currentMana < FinalMaxMana)
            {
                profile.currentMana += FinalMaxMana * 0.02f * Time.deltaTime;
                profile.currentMana = Mathf.Min(profile.currentMana, FinalMaxMana);
            }
        }
    }
}
