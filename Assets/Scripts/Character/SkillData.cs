using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Character
{
    /// <summary>
    /// 单个技能的数据定义（ScriptableObject）
    /// 使用方法：Assets 右键 → Create → XiuXian → Skill
    /// </summary>
    [CreateAssetMenu(fileName = "NewSkill", menuName = "XiuXian/Skill")]
    public class SkillData : ScriptableObject
    {
        [Header("基本信息")]
        public string skillName = "新技能";
        public string description = "";
        public Sprite icon;
        public SkillType skillType = SkillType.Active;
        public DamageType damageType = DamageType.Physical;
        public Element element = Element.None;

        [Header("数值")]
        public float baseDamage = 50f;
        public float damageMultiplier = 1.5f;  // 攻击力倍率
        public float manaCost = 20f;
        public float cooldown = 5f;            // 冷却时间（秒）
        public float castTime = 0f;            // 施法时间（0=瞬发）
        public float range = 5f;               // 攻击范围

        [Header("境界要求")]
        public CultivationRealm requiredRealm = CultivationRealm.Mortal;
        public int requiredLevel = 1;

        [Header("升级")]
        public int skillLevel = 1;           // 技能等级（1-10）
        public int maxSkillLevel = 10;
        // 每级伤害+15%，冷却-5%（在CalculateDamage和实际施法时生效）
        public float damageBonusPerLevel = 0.15f;
        public float cooldownReductionPerLevel = 0.05f;

        [Header("特效")]
        public GameObject castEffectPrefab;     // 施法特效
        public GameObject hitEffectPrefab;      // 命中特效
        public AudioClip castSound;             // 施法音效

        /// <summary>
        /// 计算最终伤害
        /// </summary>
        public float CalculateDamage(CharacterStats caster, CharacterStats target)
        {
            bool crit;
            return CalculateDamage(caster, target, out crit);
        }

        /// <summary>
        /// 计算最终伤害，并输出是否暴击
        /// </summary>
        public float CalculateDamage(CharacterStats caster, CharacterStats target, out bool isCritical)
        {
            isCritical = false;
            float atk = caster.FinalAttack;
            float def = target.FinalDefense;
            // 技能等级加成：每级伤害+15%
            float levelMul = 1f + (skillLevel - 1) * damageBonusPerLevel;
            float rawDamage = (baseDamage + atk * damageMultiplier) * levelMul;

            // 物理伤害受防御减免
            if (damageType == DamageType.Physical)
            {
                rawDamage = Mathf.Max(1, rawDamage - def * 0.3f);
            }
            // 法术伤害受防御减免较少
            else if (damageType == DamageType.Magical)
            {
                rawDamage = Mathf.Max(1, rawDamage - def * 0.1f);
            }
            // 真实伤害无视防御
            // DamageType.True → 不减免

            // 暴击判定
            if (Random.value < caster.FinalCritRate)
            {
                rawDamage *= caster.FinalCritDamage;
                isCritical = true;
            }

            return rawDamage;
        }
    }
}
