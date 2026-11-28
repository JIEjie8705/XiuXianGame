using System.Collections.Generic;
using UnityEngine;
using XiuXian.Core;

namespace XiuXian.Character
{
    /// <summary>
    /// 精英怪词缀（挂在怪物根节点）—— 词缀种类与数值全部来自 词缀表_Elite.csv。
    /// 只做"自身向"的效果，不改怪物名（任务击杀计数依赖 CharacterProfile.characterName）。
    /// </summary>
    public class EliteAffix : MonoBehaviour
    {
        [Header("词缀（由 EliteAffix.Attach 从 CSV 抽签写入）")]
        public List<EliteAffixDef> affixes = new List<EliteAffixDef>();

        private CharacterStats stats;
        private bool attached;

        void Awake()
        {
            stats = GetComponent<CharacterStats>();
        }

        // ============ 挂载 ============

        /// <summary>按等级抽 count 条词缀并挂到怪身上；一条都没抽到返回 null。</summary>
        public static EliteAffix Attach(GameObject go, int level, int count = 1)
        {
            if (go == null) return null;
            var defs = EliteAffixTable.Roll(level, count);
            if (defs.Count == 0) return null;

            var ea = go.GetComponent<EliteAffix>();
            if (ea == null) ea = go.AddComponent<EliteAffix>();
            ea.affixes.AddRange(defs);
            ea.BuildVisual();
            Debug.Log($"[精英] {go.name} 获得词缀：{ea.DisplayName}");
            return ea;
        }

        // ============ 查询 ============

        public bool Has(EliteKind k)
        {
            for (int i = 0; i < affixes.Count; i++)
                if (affixes[i] != null && affixes[i].kind == k) return true;
            return false;
        }

        public float Value(EliteKind k)
        {
            for (int i = 0; i < affixes.Count; i++)
                if (affixes[i] != null && affixes[i].kind == k) return affixes[i].value;
            return 0f;
        }

        /// <summary>移速倍率（疾行）</summary>
        public float SpeedMul
        {
            get { return 1f + (Has(EliteKind.Haste) ? Value(EliteKind.Haste) : 0f); }
        }

        /// <summary>攻击倍率（狂暴：残血才生效）</summary>
        public float AttackMul
        {
            get
            {
                if (!Has(EliteKind.Rage) || stats == null || stats.profile == null) return 1f;
                float max = Mathf.Max(1f, stats.FinalMaxHealth);
                float ratio = stats.profile.currentHealth / max;
                if (ratio >= 0.4f) return 1f;
                // 越接近空血加成越高，最高到 1 + value
                float t = Mathf.Clamp01((0.4f - ratio) / 0.4f);
                return 1f + Value(EliteKind.Rage) * (0.5f + 0.5f * t);
            }
        }

        /// <summary>受伤倍率（坚韧）</summary>
        public float DamageTakenMul
        {
            get
            {
                if (!Has(EliteKind.Tough)) return 1f;
                return Mathf.Clamp(1f - Value(EliteKind.Tough), 0.2f, 2f);
            }
        }

        public string DisplayName
        {
            get
            {
                if (affixes.Count == 0) return "精英";
                var sb = new System.Text.StringBuilder("精英·");
                for (int i = 0; i < affixes.Count; i++)
                {
                    if (affixes[i] == null) continue;
                    if (i > 0) sb.Append('·');
                    sb.Append(affixes[i].name);
                }
                return sb.ToString();
            }
        }

        // ============ 战斗回调 ============

        /// <summary>命中玩家后调用：吸血回复自身。</summary>
        public void OnDealDamage(float dealt)
        {
            if (!Has(EliteKind.LifeSteal) || stats == null || stats.profile == null) return;
            float heal = dealt * Value(EliteKind.LifeSteal);
            if (heal <= 0f) return;
            stats.profile.currentHealth = Mathf.Min(stats.FinalMaxHealth, stats.profile.currentHealth + heal);
            if (Application.isPlaying && heal >= 3f)
                XiuXian.UI.FloatingTextManager.Spawn(
                    transform.position + Vector3.up * 2.1f, $"+{heal:F0}",
                    XiuXian.Core.UITheme.C("ui.c164"), 20f);
        }

        /// <summary>死亡时调用：分裂出小妖。</summary>
        public void OnKilled()
        {
            if (!Has(EliteKind.Split)) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(Value(EliteKind.Split)), 1, 4);

            var src = stats != null ? stats.profile : null;
            string nm = (src != null && !string.IsNullOrEmpty(src.characterName)) ? src.characterName : name;
            float hp = src != null ? src.maxHealth : 50f;
            float atk = src != null ? src.attack : 10f;
            Vector3 basePos = transform.position;

            for (int i = 0; i < n; i++)
            {
                float ang = (360f / n) * i + Random.Range(-12f, 12f);
                Vector3 p = basePos + new Vector3(
                    Mathf.Cos(ang * Mathf.Deg2Rad) * 1.5f, 0f, Mathf.Sin(ang * Mathf.Deg2Rad) * 1.5f);

                var child = MonsterFactory.Create(nm, XiuXian.Core.UITheme.C("ui.c165"), p, 1.25f);
                child.name = "Monster_小妖";

                var ai = child.AddComponent<MonsterAI>();
                ai.moveSpeed = 3.4f;
                ai.attackRange = 1.8f;
                ai.detectRange = 9f;
                ai.attackDamage = Mathf.Max(4f, atk * 0.55f);
                ai.expReward = System.Math.Max(5L, (long)(ai.expReward * 0.3f));
                ai.spiritStoneReward = 3;
                ai.cultivationReward = 5;
                ai.respawnDelay = 0f;   // 小妖不重生，死一次就消失

                var cs = child.GetComponent<CharacterStats>();
                if (cs != null)
                {
                    if (cs.profile == null) cs.profile = new XiuXian.Data.CharacterProfile();
                    cs.profile.characterName = nm;
                    cs.profile.level = src != null ? src.level : 1;
                    cs.profile.maxHealth = Mathf.Max(10f, hp * 0.3f);
                    cs.profile.currentHealth = cs.profile.maxHealth;
                    cs.profile.attack = Mathf.Max(4f, atk * 0.55f);
                    cs.profile.defense = src != null ? src.defense * 0.5f : 0f;
                    cs.profile.speed = 3.4f;
                }
            }

            if (Application.isPlaying)
                XiuXian.UI.FloatingTextManager.Spawn(
                    basePos + Vector3.up * 2.4f, $"分裂！{n} 只小妖",
                    XiuXian.Core.UITheme.C("ui.c166"), 22f);
        }

        // ============ 视觉 ============

        void BuildVisual()
        {
            if (attached) return;
            attached = true;

            // 体型略大一圈
            transform.localScale = transform.localScale * 1.15f;

            // 金色染色（只影响这只精英：renderer.material 会生成实例，不污染共享材质）
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!r.enabled) continue;
                var m = r.material;
                if (m == null) continue;
                m.color = new Color(
                    Mathf.Clamp01(m.color.r * 1.15f + 0.12f),
                    Mathf.Clamp01(m.color.g * 1.05f + 0.06f),
                    Mathf.Clamp01(m.color.b * 0.75f));
                // 自发光让精英从怪堆里一眼认出来
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", XiuXian.Core.UITheme.C("ui.c167"));
                }
            }

            // 头顶金色词缀标签
            BuildLabel();

            // 出场金光（复用重生光效）
            if (Application.isPlaying)
                XiuXian.Combat.RespawnEffect.Play(transform.position, XiuXian.Core.UITheme.C("ui.c168"));
        }

        void BuildLabel()
        {
            var go = new GameObject("EliteLabel");
            go.transform.SetParent(transform, false);
            // 贴地时为 0，按渲染高度放到头顶
            float top = 2.6f;
            var rends = GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                if (r == null || !r.enabled || r.transform == go.transform) continue;
                top = Mathf.Max(top, r.bounds.max.y - transform.position.y + 0.25f);
            }
            go.transform.localPosition = new Vector3(0f, top, 0f);

            var tm = go.AddComponent<TextMesh>();
            tm.text = DisplayName;
            tm.fontSize = 32;
            tm.characterSize = 0.075f;
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = XiuXian.Core.UITheme.C("ui.c170");
            var sh = Shader.Find("GUI/Text Shader");
            var tr = tm.GetComponent<MeshRenderer>();
            if (tr != null)
            {
                if (sh != null) tr.sharedMaterial = new Material(sh);
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
            }

            var billboard = go.AddComponent<XiuXian.UI.Billboard>();
            billboard.Init();
        }
    }
}
