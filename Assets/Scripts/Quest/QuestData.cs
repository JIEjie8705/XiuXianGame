using System;
using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Quest
{
    public enum QuestType { Main, Side }

    /// <summary>任务状态：未接取 → 进行中 → 可交付 → 已完成</summary>
    public enum QuestStatus { NotAccepted, InProgress, Ready, Done }

    /// <summary>目标类型</summary>
    public enum ObjectiveType { KillMonster, CollectItem, ReachRealm, ReachLevel }

    /// <summary>
    /// 单个任务目标。requiredCount 对不同类型含义不同：
    /// 击杀=需击败数量，收集=需持有数量，境界=固定1，等级=目标等级。
    /// </summary>
    [Serializable]
    public class QuestObjective
    {
        public ObjectiveType type;
        public int requiredCount = 1;
        public string targetName;                 // 击杀：怪物名；收集：物品名
        public CultivationRealm targetRealm;      // 达到境界用

        public string Describe(int progress)
        {
            int shown = Mathf.Min(progress, requiredCount);
            switch (type)
            {
                case ObjectiveType.KillMonster: return string.Format("击败 {0} {1}/{2}", targetName, shown, requiredCount);
                case ObjectiveType.CollectItem: return string.Format("持有 {0} {1}/{2}", targetName, shown, requiredCount);
                case ObjectiveType.ReachRealm: return string.Format("达到 {0}", RealmName(targetRealm));
                case ObjectiveType.ReachLevel: return string.Format("达到 {0} 级（当前 {1}）", requiredCount, Mathf.Min(progress, requiredCount));
            }
            return "";
        }

        public static string RealmName(CultivationRealm r)
        {
            string[] names = { "凡人", "炼气期", "筑基期", "结丹期", "元婴期", "化神期", "炼虚期", "合体期", "大乘期", "渡劫期", "仙人" };
            int i = (int)r;
            return i >= 0 && i < names.Length ? names[i] : "未知";
        }
    }

    /// <summary>任务奖励（各项均可选，为 0/空则不发放）</summary>
    [Serializable]
    public class QuestReward
    {
        public long gold;
        public long spiritStones;
        public long exp;
        public string itemName;
        public int itemCount = 1;

        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            if (gold > 0) sb.Append(gold + "金币 ");
            if (spiritStones > 0) sb.Append(spiritStones + "灵石 ");
            if (exp > 0) sb.Append(exp + "经验 ");
            if (!string.IsNullOrEmpty(itemName) && itemCount > 0) sb.Append(itemName + " x" + itemCount);
            return sb.ToString().Trim();
        }
    }

    /// <summary>一条任务的定义（静态数据）</summary>
    [Serializable]
    public class QuestData
    {
        public string questId;
        public string title;
        public string description;
        public QuestType questType = QuestType.Main;
        public string prerequisiteId;   // 前置任务 id；为空表示可直接接取
        public bool autoAccept;         // 开局自动接取
        public QuestObjective[] objectives;
        public QuestReward reward;
    }

    /// <summary>
    /// 怪物击杀广播桥：MonsterAI 在玩家击杀时发布，QuestSystem 订阅累计击杀进度。
    /// </summary>
    public static class QuestBridge
    {
        public static event Action<string> MonsterKilledByPlayer;

        public static void PublishKill(string monsterName)
        {
            if (!string.IsNullOrEmpty(monsterName))
                MonsterKilledByPlayer?.Invoke(monsterName);
        }
    }
}
