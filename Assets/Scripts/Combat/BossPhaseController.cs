using System.Collections.Generic;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.Combat
{
    /// <summary>
    /// Boss 分阶段机制：按 Boss阶段表_BossPhase.csv 的血量阈值依次触发
    /// 震地 / 召唤 / 狂暴 / 回血 / 护盾，全部数值走 CSV。
    /// </summary>
    public class BossPhaseController : MonoBehaviour
    {
        XiuXian.Character.CharacterStats stats;
        XiuXian.Character.MonsterAI ai;
        readonly HashSet<string> fired = new HashSet<string>();
        readonly List<GameObject> minions = new List<GameObject>();

        /// <summary>宿主已自带召唤机制（如副本 BossAI 的半血召唤）时置 true，避免同一血量点重复召唤。</summary>
        public bool suppressSummon;

        float rageTimer;
        float rageAtk;
        float rageSpeed;

        void Start()
        {
            stats = GetComponent<XiuXian.Character.CharacterStats>();
            ai = GetComponent<XiuXian.Character.MonsterAI>();
            Log($"{name} 进入分阶段（共 {BossPhaseTable.All.Count} 个阈值）");
        }

        void Update()
        {
            if (stats == null || stats.profile == null) return;
            if (stats.profile.currentHealth <= 0) return;
            float hpRatio = stats.profile.currentHealth / Mathf.Max(1f, stats.FinalMaxHealth);

            foreach (var p in BossPhaseTable.All)
            {
                if (hpRatio > p.hpPercent / 100f) continue;
                if (fired.Contains(p.id)) continue;
                fired.Add(p.id);
                Trigger(p);
                break;
            }

            if (rageTimer > 0f)
            {
                rageTimer -= Time.deltaTime;
                if (rageTimer <= 0f) EndRage();
            }
        }

        void Trigger(BossPhaseTable.Row p)
        {
            Log($"阶段触发 {p.id} {p.name}（血量 {p.hpPercent}%）：{p.desc}");
            XiuXian.UI.UIManager.Instance?.ShowNotification($"【{stats.profile.characterName}】{p.name}！");
            XiuXian.Core.AudioSystem.Play("tide_horn");
            XiuXian.UI.FloatingTextManager.Spawn(transform.position + Vector3.up * 2.6f, p.name,
                XiuXian.Core.UITheme.C("ui.c159"), 30f);

            switch (p.type)
            {
                case "震地": DoQuake(p); break;
                case "召唤": if (!suppressSummon) DoSummon(p); break;
                case "狂暴": DoRage(p); break;
                case "回血": stats.Heal(stats.FinalMaxHealth * p.val1 / 100f); break;
                case "护盾": stats.Heal(stats.FinalMaxHealth * p.val1 / 100f); break;
            }
        }

        void DoQuake(BossPhaseTable.Row p)
        {
            float radius = p.val2 > 0f ? p.val2 : 8f;
            var player = XiuXian.Core.GameManager.Instance != null ? XiuXian.Core.GameManager.Instance.GetPlayer() : null;
            if (player == null) return;
            float dist = Vector3.Distance(transform.position, player.transform.position);
            XiuXian.Combat.RespawnEffect.Play(transform.position, XiuXian.Core.UITheme.C("ui.c158"));
            if (dist <= radius)
            {
                var ps = player.GetComponent<XiuXian.Character.CharacterStats>();
                if (ps != null) ps.TakeDamage(p.val1, false, stats.element);
                if (XiuXian.Camera.CameraController.Instance != null)
                    XiuXian.Camera.CameraController.Instance.Shake(0.25f, 0.35f);
            }
        }

        void DoSummon(BossPhaseTable.Row p)
        {
            var row = XiuXian.Core.CharacterTable.Get(p.monster, XiuXian.Core.GameManager.HomeRegion);
            if (row == null) row = XiuXian.Core.CharacterTable.Get(p.monster);
            if (row == null) { Log($"召唤失败：角色表没有 {p.monster}"); return; }

            int n = Mathf.Max(1, p.count);
            for (int i = 0; i < n; i++)
            {
                float ang = (360f / n) * i + Random.Range(-15f, 15f);
                Vector3 pos = transform.position + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, Mathf.Sin(ang * Mathf.Deg2Rad)) * 3.5f;
                pos.y = transform.position.y;
                var go = XiuXian.Core.MonsterFactory.Create(row.name, XiuXian.Core.UITheme.C("ui.c157"), pos);
                go.name = $"Minion_{row.name}";
                var mai = go.AddComponent<XiuXian.Character.MonsterAI>();
                mai.moveSpeed = row.moveSpeed;
                mai.detectRange = 25f;
                mai.attackRange = 2f;
                mai.attackDamage = row.atk * Mathf.Max(0.2f, p.val1);
                mai.expReward = row.exp;
                mai.respawnDelay = 0f;
                var ms = go.GetComponent<XiuXian.Character.CharacterStats>();
                if (ms != null)
                {
                    if (ms.profile == null) ms.profile = new XiuXian.Data.CharacterProfile();
                    ms.profile.characterName = row.name;
                    ms.profile.level = row.level;
                    ms.profile.maxHealth = Mathf.Max(10f, row.hp * Mathf.Max(0.2f, p.val1));
                    ms.profile.currentHealth = ms.profile.maxHealth;
                    ms.profile.attack = row.atk * Mathf.Max(0.2f, p.val1);
                    ms.element = row.element;
                }
                minions.Add(go);
            }
        }

        void DoRage(BossPhaseTable.Row p)
        {
            if (ai == null) return;
            if (rageTimer <= 0f)
            {
                rageAtk = ai.attackDamage;
                rageSpeed = ai.moveSpeed;
            }
            ai.attackDamage = rageAtk * Mathf.Max(1f, p.val1);
            ai.moveSpeed = rageSpeed * Mathf.Max(1f, p.val1);
            rageTimer = p.val2 > 0f ? p.val2 : 15f;
            Log($"狂暴：攻击×{p.val1} 持续 {rageTimer:F0}s");
        }

        void EndRage()
        {
            if (ai == null) return;
            ai.attackDamage = rageAtk;
            ai.moveSpeed = rageSpeed;
            Log("狂暴结束");
        }

        void OnDestroy()
        {
            foreach (var m in minions) if (m != null) Destroy(m);
        }

        /// <summary>GM/测试用：直接扣掉最大血量的百分比，用来验证阶段阈值；不会直接打死（保底 1 血）。</summary>
        public void DebugDamagePercent(float pct)
        {
            if (stats == null || stats.profile == null) return;
            float dmg = stats.FinalMaxHealth * Mathf.Clamp(pct, 0f, 100f) / 100f;
            float before = stats.profile.currentHealth;
            stats.profile.currentHealth = Mathf.Max(1f, before - dmg);
            stats.OnStatsChanged?.Invoke();
            Log($"调试扣血 {pct:F0}%（{before:F0} → {stats.profile.currentHealth:F0} / {stats.FinalMaxHealth:F0}）");
        }

        void Log(string msg)
        {
            try
            {
                string p = System.IO.Path.Combine(Application.persistentDataPath, "boss_state.log");
                System.IO.File.AppendAllText(p, $"{System.DateTime.Now:HH:mm:ss} [Boss] {msg}\n");
            }
            catch { }
        }
    }
}
