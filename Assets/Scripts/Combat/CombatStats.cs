using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Combat
{
    /// <summary>
    /// 战斗统计：全局累积玩家本场战斗的伤害/承伤/治疗/连击等数据。
    /// 其它系统只负责往里丢数字，展示交给 CombatStatsPanel。
    /// </summary>
    public class CombatStats : MonoBehaviour
    {
        static CombatStats inst;
        public static CombatStats Instance
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("CombatStats");
                    inst = go.AddComponent<CombatStats>();
                }
                return inst;
            }
        }

        // ---- 累计数据 ----
        public float totalDamage;      // 打出去的总伤害
        public int hits;               // 命中次数
        public int crits;              // 暴击次数
        public float maxHit;           // 最大单次伤害
        public float damageTaken;      // 承受的总伤害
        public float healing;          // 治疗总量
        public int kills;              // 击杀数
        public int bestCombo;          // 最高连击
        public float combatTime;       // 本场累计战斗时长（只在交战中累加）

        int combo;
        float comboTimer;
        float activeTimer;             // 距上次伤害的时间，超过 8 秒算脱离战斗

        readonly Dictionary<string, float> skillDamage = new Dictionary<string, float>();
        readonly List<KeyValuePair<string, float>> skillCache = new List<KeyValuePair<string, float>>();
        readonly List<string> killLog = new List<string>();

        /// <summary>DPS（按交战时长算，至少按 1 秒下限防爆表）</summary>
        public float Dps => totalDamage / Mathf.Max(1f, combatTime);

        public float CritRate => hits <= 0 ? 0f : (float)crits / hits;

        /// <summary>按伤害从高到低排好的技能榜</summary>
        public List<KeyValuePair<string, float>> SkillRank
        {
            get
            {
                skillCache.Clear();
                foreach (var kv in skillDamage) skillCache.Add(kv);
                skillCache.Sort((a, b) => b.Value.CompareTo(a.Value));
                return skillCache;
            }
        }

        public List<string> KillLog => killLog;

        void Update()
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f) combo = 0;

            activeTimer += Time.deltaTime;
            if (activeTimer < 8f) combatTime += Time.deltaTime;
        }

        /// <summary>玩家造成伤害</summary>
        public void AddDamage(float amount, bool crit, string skillName, string targetName)
        {
            if (amount <= 0f) return;
            totalDamage += amount;
            hits++;
            if (crit) crits++;
            if (amount > maxHit) maxHit = amount;

            activeTimer = 0f;

            // 连击：2.5 秒内连续命中算链
            combo++;
            comboTimer = 2.5f;
            if (combo > bestCombo) bestCombo = combo;

            if (!string.IsNullOrEmpty(skillName))
                skillDamage[skillName] = (skillDamage.ContainsKey(skillName) ? skillDamage[skillName] : 0f) + amount;

            // 成就联动：暴击次数 / 单次最高伤害 / 连击
            var ach = XiuXian.Core.AchievementSystem.Instance;
            if (crit) ach.OnCrit();
            ach.OnHit(amount);
            ach.OnCombo(combo);
        }

        /// <summary>玩家承受伤害</summary>
        public void AddTaken(float amount)
        {
            if (amount <= 0f) return;
            damageTaken += amount;
            activeTimer = 0f;
        }

        /// <summary>玩家治疗量</summary>
        public void AddHeal(float amount)
        {
            if (amount <= 0f) return;
            healing += amount;
        }

        /// <summary>击杀一个目标</summary>
        public void AddKill(string targetName, long exp, long stones)
        {
            kills++;
            string line = $"{targetName}  +{exp}修为";
            if (stones > 0) line += $"/+{stones}灵石";
            killLog.Insert(0, line);
            if (killLog.Count > 8) killLog.RemoveAt(killLog.Count - 1);
        }

        /// <summary>清零重开一局</summary>
        public void Reset()
        {
            totalDamage = 0f; hits = 0; crits = 0; maxHit = 0f;
            damageTaken = 0f; healing = 0f; kills = 0; bestCombo = 0;
            combatTime = 0f; combo = 0; comboTimer = 0f; activeTimer = 99f;
            skillDamage.Clear(); killLog.Clear();
        }
    }
}
