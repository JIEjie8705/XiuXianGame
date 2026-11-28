using UnityEngine;
using XiuXian.Data;
using XiuXian.Character;

namespace XiuXian.Cultivation
{
    /// <summary>
    /// 修仙境界系统 —— 挂在主角 GameObject 上
    /// 负责：修炼获取修为、小阶段突破、大境界突破、渡劫
    /// </summary>
    public class CultivationSystem : MonoBehaviour
    {
        [Header("引用")]
        public CharacterStats characterStats;

        [Header("修炼设置")]
        public bool isMeditating = false;           // 是否正在打坐修炼
        public float baseCultivationRate = XiuXian.Core.GrowthTable.Value("meditation_rate", 10f);     // 基础修炼速度（修为/秒，来自 成长表_Growth.csv）

        [Header("境界配置表（按境界顺序拖入）")]
        public CultivationRealmData[] realmDataArray;

        // 事件
        public System.Action OnRealmChanged;        // 境界变化
        public System.Action OnStageChanged;        // 小阶段变化
        public System.Action OnCultivationChanged;  // 修为值变化
        public System.Action<bool> OnMeditationChanged; // 修炼状态变化

        private CharacterProfile profile;

        private void Awake()
        {
            if (characterStats == null)
                characterStats = GetComponent<CharacterStats>();
            profile = characterStats.profile;

            // 打坐速率以 成长表_Growth.csv 为唯一来源：预制体/场景里序列化的旧值（曾写死 50）不再生效
            baseCultivationRate = XiuXian.Core.GrowthTable.Value("meditation_rate", baseCultivationRate);
        }

        private void Update()
        {
            // 打坐修炼：基础速率 × 综合修炼速度（含悟道丹等 Buff 临时加成）× 灵根修炼倍率
            if (isMeditating)
            {
                float rootMul = XiuXian.Core.RootTable.CultSpeedMul(profile.rootId);
                // 天候倍率：雷雨/灵脉喷发等天气加成（天候表_Weather.csv）
                float weatherMul = XiuXian.World.WeatherSystem.CultSpeedMul;
                float vipMul = 1f + XiuXian.Vip.VipSystem.MeditationBonus;
                float rate = baseCultivationRate * characterStats.FinalCultivationSpeed * rootMul * weatherMul * vipMul;
                long gain = (long)Mathf.Max(1f, rate * Time.deltaTime);
                AddCultivationPoints(gain);
            }

            // 按 M 键切换打坐
            if (XiuXian.Core.KeyBindings.Down("PanelMeditate"))
            {
                ToggleMeditation();
            }
        }

        // ================== 修炼 ==================

        /// <summary>
        /// 切换打坐修炼状态
        /// </summary>
        public void ToggleMeditation()
        {
            isMeditating = !isMeditating;
            OnMeditationChanged?.Invoke(isMeditating);
            Debug.Log(isMeditating ? "[修炼] 开始打坐修炼..." : "[修炼] 停止修炼");
        }

        /// <summary>
        /// 入定被打断（受击/翻身等），带一句提示，避免玩家以为修为卡住
        /// </summary>
        public void InterruptMeditation()
        {
            if (!isMeditating) return;
            isMeditating = false;
            OnMeditationChanged?.Invoke(false);
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CULT_Interrupted", "受到攻击，入定被打断！（按 {0} 重新打坐）", XiuXian.Core.KeyBindings.Label("PanelMeditate", "M")));
            Debug.Log("[修炼] 受击打断打坐");
        }

        /// <summary>
        /// 增加修为值，自动检查是否可以突破小阶段
        /// </summary>
        public void AddCultivationPoints(long points)
        {
            profile.cultivationPoints += points;
            OnCultivationChanged?.Invoke();

            // 检查是否可以突破小阶段
            CheckStageBreakthrough();
        }

        /// <summary>
        /// 使用丹药增加修为
        /// </summary>
        public void UseCultivationPill(long expGain, float breakthroughBonus = 0f)
        {
            AddCultivationPoints(expGain);

            if (breakthroughBonus > 0)
            {
                profile.breakthroughChance += breakthroughBonus;
                Debug.Log($"[丹药] 突破成功率提升 {breakthroughBonus * 100:F0}%");
            }
        }

        // ================== 突破系统 ==================

        /// <summary>
        /// 检查是否可以自动突破小阶段（初期→中期→后期→大圆满）
        /// </summary>
        private void CheckStageBreakthrough()
        {
            if (profile.stage >= RealmStage.Peak) return; // 已到大圆满
            if (profile.realm == CultivationRealm.Mortal || profile.realm == CultivationRealm.Immortal) return;

            var realmData = GetCurrentRealmData();
            if (realmData == null) return;

            RealmStage nextStage = profile.stage + 1;
            long requirement = realmData.GetStageRequirement(nextStage);

            if (profile.cultivationPoints >= requirement)
            {
                profile.cultivationPoints -= requirement;
                profile.stage = nextStage;

                Debug.Log($"[突破] {profile.GetRealmName()}！");
                OnStageChanged?.Invoke();
                OnRealmChanged?.Invoke();
            }
        }

        /// <summary>
        /// 尝试突破到下一个大境界：条件为境界内经验升满 9 级。
        /// 成功后扣除本境界升满所需经验，剩余经验按新境界的每级需求自动折算等级。
        /// 修为/小阶段（初期→大圆满）保留为独立显示轨道，不再卡突破。
        /// </summary>
        /// <returns>突破是否成功</returns>
        public bool TryBreakthrough()
        {
            // 每次重新拿最新profile（读档后引用可能变了）
            if (characterStats != null)
                profile = characterStats.profile;

            if (profile.realm >= CultivationRealm.Immortal)
            {
                Debug.Log("[突破] 已是最高境界！");
                return false;
            }

            // 同步 level/realmExp/experience
            if (profile.realmExp <= 0 && profile.experience > 0)
                profile.realmExp = profile.experience;
            long step = profile.GetRealmLevelStepExp();
            if (step > 0)
                profile.level = Mathf.Clamp(1 + (int)(profile.realmExp / step), 1, 9);

            var nextRealmData = GetNextRealmData();
            if (nextRealmData == null)
            {
                Debug.Log("[突破] 没有更高的境界数据！");
                return false;
            }

            // 检查境界内经验是否升满 9 级（等级+经验都要满）
            long need = profile.GetRealmExpForBreakthrough();
            if (profile.level < 9 || profile.realmExp < need)
            {
                Debug.Log($"[突破] 条件未满！需9级且经验满（等级 {profile.level}/9，经验 {profile.realmExp}/{need}）");
                return false;
            }

            // 渡劫判定
            if (nextRealmData.requiresTribulation)
            {
                Debug.Log("[渡劫] 天劫降临！");
                bool survived = AttemptTribulation(nextRealmData);
                if (!survived)
                {
                    Debug.Log("[渡劫] 渡劫失败！部分经验散失...");
                    // 失败后保留多少经验，来自 成长表_Growth.csv
                    profile.realmExp = (long)(profile.realmExp * XiuXian.Core.GrowthTable.Value("tribulation_fail_keep", 0.5f));
                    profile.level = profile.GetRealmLevel();
                    characterStats.OnStatsChanged?.Invoke();
                    CultivationFx.PlayRealmBreakthrough((int)profile.realm + 1, false);
                    return false;
                }
            }

            // 突破成功率判定
            // 凡人→炼气必定成功（新手不卡关），后面境界按基础概率
            float chance;
            if (profile.realm == CultivationRealm.Mortal)
            {
                chance = 1f;
            }
            else
            {
                chance = Mathf.Clamp01(
                    nextRealmData.baseBreakthroughChance + profile.breakthroughChance
                );
            }
            float roll = Random.value;
            Debug.Log($"[突破判定] realm={profile.realm} level={profile.level} realmExp={profile.realmExp}/{need} chance={chance} roll={roll}");

            if (roll <= chance)
            {
                // 突破成功：扣掉本境界所需经验，结余经验带入新境界折算等级
                profile.realmExp -= need;
                profile.realm++;
                profile.stage = RealmStage.Early;
                profile.breakthroughChance = 0f;
                profile.level = profile.GetRealmLevel();

                // 应用境界属性加成
                ApplyRealmBonus(nextRealmData);

                int totalLv = (int)profile.realm * 9 + profile.level;
                Debug.Log($"[突破成功] 恭喜踏入 {profile.GetRealmName()}！当前 {profile.level}/9 级（总等级 {totalLv}）" +
                          (profile.realmExp > 0 ? $"，结余经验 {profile.realmExp}" : ""));
                OnRealmChanged?.Invoke();
                XiuXian.Core.AudioSystem.Play("breakthrough");
                // 目标境界的演出：镜头推近 + 天雷 + 顿帧 + 光柱（参数来自 境界演出表_RealmFx.csv）
                CultivationFx.PlayRealmBreakthrough((int)profile.realm, true);
                if (Application.isPlaying && characterStats != null && characterStats.CompareTag("Player"))
                    XiuXian.Core.AchievementSystem.Instance.OnRealm(profile.realm);
                return true;
            }
            else
            {
                // 突破失败
                Debug.Log("[突破失败] 心境不稳，突破失败...");
                profile.realmExp = (long)(profile.realmExp * 0.7f);
                profile.level = profile.GetRealmLevel();
                characterStats.OnStatsChanged?.Invoke();
                return false;
            }
        }

        /// <summary>
        /// 渡劫判定（简化版：基于角色实力和境界）
        /// </summary>
        private bool AttemptTribulation(CultivationRealmData realmData)
        {
            // 渡劫成功率 = 基础 + (等级加成) + (境界加成)，三个系数来自 成长表_Growth.csv
            float tribulationChance = XiuXian.Core.GrowthTable.Value("tribulation_base", 0.5f);
            tribulationChance += profile.level * XiuXian.Core.GrowthTable.Value("tribulation_per_level", 0.005f);
            tribulationChance += (int)profile.realm * XiuXian.Core.GrowthTable.Value("tribulation_per_realm", 0.05f);
            tribulationChance = Mathf.Clamp01(tribulationChance);

            Debug.Log($"[渡劫] 成功率: {tribulationChance * 100:F0}%");
            return Random.value <= tribulationChance;
        }

        /// <summary>
        /// 应用境界突破带来的属性加成
        /// </summary>
        private void ApplyRealmBonus(CultivationRealmData realmData)
        {
            profile.maxHealth += realmData.realmBonus.maxHealth;
            profile.maxMana += realmData.realmBonus.maxMana;
            profile.attack += realmData.realmBonus.attack;
            profile.defense += realmData.realmBonus.defense;
            profile.cultivationSpeed += realmData.realmBonus.cultivationSpeed;

            // 突破回满
            profile.currentHealth = characterStats.FinalMaxHealth;
            profile.currentMana = characterStats.FinalMaxMana;

            characterStats.OnStatsChanged?.Invoke();
            characterStats.OnHealthChanged?.Invoke();
            characterStats.OnManaChanged?.Invoke();
        }

        /// <summary>
        /// GM 测试：直接把境界提升一档（跳经验/渡劫判定，但走完整加成与境界演出）。
        /// </summary>
        public bool DebugAdvanceRealm()
        {
            if (characterStats != null) profile = characterStats.profile;
            if (profile == null) return false;
            if (profile.realm >= CultivationRealm.Immortal)
            {
                Debug.Log("[GM] 已是最高境界（仙人），无法继续提升");
                return false;
            }
            var nextData = GetNextRealmData();
            if (nextData == null)
            {
                Debug.Log("[GM] 找不到下一境界配置");
                return false;
            }

            profile.realm++;
            profile.stage = RealmStage.Early;
            profile.level = 1;
            profile.realmExp = 0;
            ApplyRealmBonus(nextData);

            OnRealmChanged?.Invoke();
            OnStageChanged?.Invoke();
            Debug.Log($"[GM] 境界直接提升为 {profile.GetRealmName()}（跳过经验与渡劫判定）");
            CultivationFx.PlayRealmBreakthrough((int)profile.realm, true);
            return true;
        }

        // ================== 查询接口 ==================

        /// <summary>
        /// 获取当前境界的配置数据
        /// </summary>
        public CultivationRealmData GetCurrentRealmData()
        {
            if (realmDataArray == null || realmDataArray.Length == 0) return null;
            foreach (var data in realmDataArray)
            {
                if (data.realm == profile.realm) return data;
            }
            return null;
        }

        /// <summary>
        /// 获取下一个境界的配置数据
        /// </summary>
        public CultivationRealmData GetNextRealmData()
        {
            if (realmDataArray == null || realmDataArray.Length == 0) return null;
            CultivationRealm next = profile.realm + 1;
            foreach (var data in realmDataArray)
            {
                if (data.realm == next) return data;
            }
            return null;
        }

        /// <summary>
        /// 获取突破到下一境界的进度（0~1）
        /// </summary>
        public float GetBreakthroughProgress()
        {
            var nextData = GetNextRealmData();
            if (nextData == null || nextData.requiredCultivationPoints <= 0) return 1f;
            return Mathf.Clamp01((float)profile.cultivationPoints / nextData.requiredCultivationPoints);
        }

        /// <summary>
        /// 获取当前修炼速度（修为/秒）
        /// </summary>
        public float GetCultivationRate()
        {
            if (!isMeditating) return 0f;
            return baseCultivationRate * characterStats.FinalCultivationSpeed * (1f + XiuXian.Vip.VipSystem.MeditationBonus);
        }

        /// <summary>
        /// 修为条数字口径：当前修为 / 目标需求。
        /// 未满大圆满 → 下一小阶段所需；已大圆满 → 下一境界突破所需。
        /// </summary>
        public void GetCultivationDisplay(out long current, out long need)
        {
            current = profile.cultivationPoints;
            need = 1;
            var realmData = GetCurrentRealmData();
            if (realmData == null) { current = 0; return; }

            if (profile.stage < RealmStage.Peak)
            {
                need = realmData.GetStageRequirement(profile.stage + 1);
            }
            else
            {
                var next = GetNextRealmData();
                need = next != null ? next.requiredCultivationPoints : current;
            }
            if (need <= 0) need = 1;
        }
    }
}
