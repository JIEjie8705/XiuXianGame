using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Character
{
    /// <summary>
    /// Boss 强化组件 —— 叠加在 MonsterAI 之上（同 GameObject，逻辑放 LateUpdate，
    /// 保证在普通 AI 每帧移动之后接管刚体），赋予三种行为：
    /// 蓄力冲锋、半血召唤小妖、残血狂暴。由 DungeonSystem 在 isBoss 时自动挂载。
    /// </summary>
    public class BossAI : MonoBehaviour
    {
        [Header("冲锋")]
        public float dashInterval = 8f;      // 冲锋冷却
        public float windupTime = 0.7f;      // 蓄力时间（金身停顿，给玩家走位窗口）
        public float dashTime = 0.35f;       // 冲刺持续时间
        public float dashSpeed = 16f;        // 冲刺速度
        public float dashDamageMul = 1.5f;   // 冲锋伤害倍率
        public float dashHitRange = 3f;      // 冲刺途中命中判定距离

        [Header("召唤")]
        public string minionName = "小妖";
        public int summonCount = 2;
        public float minionHp = 45f;
        public float minionAtk = 8f;
        public long minionExp = 40;

        [Header("狂暴")]
        public float enrageThreshold = 0.25f; // 血量低于该比例进入狂暴

        enum Phase { Idle, Windup, Dash }
        Phase phase = Phase.Idle;
        float dashTimer = 3f, phaseTimer;
        bool summoned, enraged, dashHitDone;

        CharacterStats myStats;
        Transform playerTf;
        CharacterStats playerStats;
        Rigidbody rb;
        MonsterAI baseAI;
        Renderer rend;
        Color normalColor;
        static readonly Color WindupColor = XiuXian.Core.UITheme.C("pal.fx_damage");
        static readonly Color EnrageColor = XiuXian.Core.UITheme.C("ui.c161");

        void Awake()
        {
            myStats = GetComponent<CharacterStats>();
            rb = GetComponent<Rigidbody>();
            baseAI = GetComponent<MonsterAI>();
            rend = GetComponent<Renderer>();
        }

        void Start()
        {
            if (rend != null) normalColor = rend.material.color;
        }

        void LateUpdate()
        {
            if (myStats == null || myStats.profile == null ||
                myStats.profile.currentHealth <= 0f) return;

            if (playerTf == null)
            {
                var po = GameObject.FindGameObjectWithTag("Player");
                if (po == null) return;
                playerTf = po.transform;
                playerStats = po.GetComponent<CharacterStats>();
            }

            float hpRatio = myStats.profile.currentHealth / Mathf.Max(1f, myStats.FinalMaxHealth);
            if (!summoned && hpRatio <= 0.5f) { summoned = true; SummonMinions(); }
            if (!enraged && hpRatio <= enrageThreshold) { enraged = true; Enrage(); }

            dashTimer -= Time.deltaTime;
            float fastMul = enraged ? 0.6f : 1f;   // 狂暴后技能更频繁

            switch (phase)
            {
                case Phase.Idle:
                    if (dashTimer <= 0f &&
                        Vector3.Distance(transform.position, playerTf.position) <= 18f)
                    {
                        phase = Phase.Windup;
                        phaseTimer = windupTime * fastMul;
                        SetColor(WindupColor);
                        Float("「蓄力冲锋！」", WindupColor);
                    }
                    break;

                case Phase.Windup:
                    phaseTimer -= Time.deltaTime;
                    // 每帧清零水平速度，压制 MonsterAI 的常规移动，形成可预判的蓄力破绽
                    if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                    if (phaseTimer <= 0f)
                    {
                        phase = Phase.Dash;
                        phaseTimer = dashTime;
                        dashHitDone = false;
                    }
                    break;

                case Phase.Dash:
                    phaseTimer -= Time.deltaTime;
                    if (rb != null)
                    {
                        Vector3 dir = playerTf.position - transform.position; dir.y = 0f;
                        if (dir.sqrMagnitude > 0.01f) dir.Normalize();
                        rb.velocity = new Vector3(dir.x * dashSpeed, rb.velocity.y, dir.z * dashSpeed);
                    }
                    if (!dashHitDone && playerStats != null &&
                        Vector3.Distance(transform.position, playerTf.position) <= dashHitRange)
                    {
                        dashHitDone = true;
                        float dmg = (baseAI != null ? baseAI.attackDamage : myStats.FinalAttack) * dashDamageMul;
                        playerStats.TakeDamage(dmg);   // 伤害飘字由受伤方统一处理
                        var cam = UnityEngine.Camera.main != null
                            ? UnityEngine.Camera.main.GetComponent<XiuXian.Camera.CameraController>()
                            : null;
                        if (cam != null) cam.Shake(0.3f, 0.3f);
                    }
                    if (phaseTimer <= 0f)
                    {
                        phase = Phase.Idle;
                        dashTimer = dashInterval * fastMul;
                        SetColor(enraged ? EnrageColor : normalColor);
                    }
                    break;
            }

            // 狂暴期间平时脉冲发红光
            if (enraged && phase == Phase.Idle && rend != null)
                rend.material.color = Color.Lerp(EnrageColor, normalColor,
                    0.5f + 0.5f * Mathf.Sin(Time.time * 8f));
        }

        void Enrage()
        {
            if (baseAI != null)
            {
                baseAI.attackCooldown = Mathf.Max(0.8f, baseAI.attackCooldown * 0.5f);
                baseAI.moveSpeed *= 1.35f;
            }
            Float("「狂暴！」", EnrageColor);
            XiuXian.UI.UIManager.Instance?.ShowNotification(
                myStats.profile.characterName + " 进入狂暴状态，攻速大增！");
        }

        void SummonMinions()
        {
            Transform parent = transform.parent;   // 副本 arena 根节点，撤离时一并清理
            for (int i = 0; i < summonCount; i++)
            {
                float ang = i * 360f / Mathf.Max(1, summonCount) * Mathf.Deg2Rad;
                Vector3 spawnPos = transform.position + new Vector3(Mathf.Cos(ang) * 2f, 0f, Mathf.Sin(ang) * 2f);

                // 走统一工厂：召唤物同样按角色表里的模型/体型生成
                var m = XiuXian.Core.MonsterFactory.Create(
                    minionName, XiuXian.Core.UITheme.C("ui.c162"), spawnPos,
                    1.9f * XiuXian.Core.CharacterTable.GetBodyScale(minionName));
                m.name = minionName;
                m.tag = "Monster";
                if (parent != null) m.transform.SetParent(parent, true);

                var mrb = m.GetComponent<Rigidbody>();
                if (mrb == null) mrb = m.AddComponent<Rigidbody>();
                mrb.mass = 1f;
                var st = m.GetComponent<CharacterStats>();
                if (st == null) st = m.AddComponent<CharacterStats>();
                st.profile = new CharacterProfile
                {
                    characterName = minionName,
                    level = 3,
                    maxHealth = minionHp, currentHealth = minionHp,
                    maxMana = 0f, currentMana = 0f,
                    attack = minionAtk, defense = 2f, speed = 3.5f,
                };
                var mrow = XiuXian.Core.CharacterTable.Get(minionName);
                if (mrow != null) st.element = mrow.element;
                var ai = m.AddComponent<MonsterAI>();
                ai.attackDamage = minionAtk;
                ai.expReward = minionExp;
                ai.spiritStoneReward = minionExp / 4;
                ai.cultivationReward = minionExp / 3;
            }
            Float("「召来小妖！」", WindupColor);
            XiuXian.UI.UIManager.Instance?.ShowNotification(
                myStats.profile.characterName + " 召来了 " + summonCount + " 只 " + minionName + "！");
        }

        void SetColor(Color c) { if (rend != null) rend.material.color = c; }

        void Float(string text, Color color)
        {
            if (Application.isPlaying)
                XiuXian.UI.FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 2.2f, text, color, 24f);
        }
    }
}
