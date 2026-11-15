using UnityEngine;

namespace XiuXian.Data
{
    /// <summary>
    /// 每个修仙境界的详细配置数据
    /// 使用方法：Assets 右键 → Create → XiuXian → Realm Data
    /// </summary>
    [CreateAssetMenu(fileName = "NewRealmData", menuName = "XiuXian/Realm Data")]
    public class CultivationRealmData : ScriptableObject
    {
        [Header("境界信息")]
        public CultivationRealm realm;
        public string realmName = "境界名称";
        public string description = "境界描述";

        [Header("突破条件")]
        public long requiredCultivationPoints = 1000;
        public float baseBreakthroughChance = 0.5f; // 基础突破成功率
        public bool requiresTribulation = false;      // 是否需要渡劫

        [Header("境界属性加成")]
        public AttributeBonus realmBonus;

        [Header("每小阶段修为要求")]
        public long stageExpMultiplier = 500; // 初期=1x, 中期=2x, 后期=3x, 大圆满=4x

        [Header("解锁内容")]
        public string unlockedSkills = ""; // 解锁的技能ID列表，逗号分隔
        public string unlockedAreas = "";  // 解锁的区域ID列表

        /// <summary>
        /// 获取指定小阶段需要的累计修为
        /// </summary>
        public long GetStageRequirement(RealmStage stage)
        {
            return stageExpMultiplier * ((int)stage + 1);
        }
    }
}
