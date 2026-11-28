using System;
using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Dungeon
{
    /// <summary>
    /// 一组怪物生成参数：副本按波次生成。
    /// isBoss 的波次清空后副本才胜利。
    /// </summary>
    [Serializable]
    public class SpawnGroup
    {
        public string monsterName = "妖兵";
        public int count = 4;
        public int level = 3;
        public float hp = 60f;
        public float attack = 12f;
        public float defense = 4f;
        public float moveSpeed = 3.5f;
        public float scale = 0.9f;
        public long expReward = 80;
        public long spiritStoneReward = 40;
        public Color color = XiuXian.Core.UITheme.C("pal.danger_soft");
        public bool isBoss;

        // Boss 战扩展：击杀掉落表 + 半血召唤的小妖参数（仅 isBoss 生效）
        public XiuXian.Character.MonsterAI.DropEntry[] drops;
        public string minionName = "小妖";
        public int summonCount = 2;
        public float minionHp = 45f;
        public float minionAtk = 8f;
        public long minionExp = 40;
    }

    /// <summary>副本通关奖励。</summary>
    [Serializable]
    public class DungeonReward
    {
        public long gold;
        public long spiritStones;
        public long exp;

        public string Describe()
        {
            var parts = new List<string>();
            if (gold > 0) parts.Add(gold + "金币");
            if (spiritStones > 0) parts.Add(spiritStones + "灵石");
            if (exp > 0) parts.Add(exp + "经验");
            return parts.Count > 0 ? string.Join(" ", parts) : "无";
        }
    }

    /// <summary>一个副本的定义（代码内置表，见 DungeonSystem.Dungeons）。</summary>
    [Serializable]
    public class DungeonData
    {
        public string dungeonId;
        public string title;
        public string description;
        public SpawnGroup[] waves;
        public DungeonReward reward;
        public DungeonReward firstClearBonus;  // 首通额外奖励
    }
}
