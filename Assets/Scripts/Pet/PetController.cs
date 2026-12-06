using UnityEngine;
using XiuXian.Character;

namespace XiuXian.Pet
{
    /// <summary>
    /// 出战灵兽的行为：跟在主人身后 → 附近有活怪就冲上去咬 → 冷却好了打一下 → 没怪就回到主人身边。
    /// 不挂 Rigidbody，直接位移，避免和玩家/怪物的物理互相挤。
    /// 数值全部读 灵兽表_Pet.csv：移速/攻击间隔/攻击范围/跟随距离/成长。
    /// </summary>
    public class PetController : MonoBehaviour
    {
        public PetManager.PetInstance instance;
        PetTable.Row row;
        float baseScale = 1f;

        Transform owner;
        float attackTimer;
        float scanTimer;
        MonsterAI target;

        public void Bind(PetManager.PetInstance inst, PetTable.Row r)
        {
            instance = inst;
            row = r;
            baseScale = SizeFactor();
            SyncLevel();
        }

        float SizeFactor()
        {
            if (instance == null || row == null) return 1f;
            return row.SizeMul * (0.55f + 0.04f * (instance.level - 1));
        }

        /// <summary>灵兽升级后整体放大一点，看得见成长（均匀缩根节点，不扭形状）。</summary>
        public void SyncLevel()
        {
            if (instance == null) return;
            float f = SizeFactor();
            float k = baseScale > 0.01f ? f / baseScale : 1f;
            transform.localScale = Vector3.one * Mathf.Clamp(k, 0.5f, 3f);
        }

        void Start()
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                owner = player.transform;
            }
        }

        void Update()
        {
            if (row == null || instance == null) return;
            if (XiuXian.UI.UIManager.Instance != null && XiuXian.UI.UIManager.Instance.IsPaused) return;

            if (owner == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player == null) return;
                owner = player.transform;
            }

            attackTimer -= Time.deltaTime;

            // 目标失效（死亡/销毁/跑太远）就重新找
            if (target == null || !IsAlive(target) || TooFarFromOwner(target.transform.position))
                target = null;

            scanTimer -= Time.deltaTime;
            if (scanTimer <= 0f)
            {
                scanTimer = 0.4f;
                if (target == null) target = FindTarget();
            }

            if (target != null)
            {
                Vector3 tp = target.transform.position;
                float dist = Vector3.Distance(transform.position, tp);
                FaceTo(tp);

                if (dist > row.attackRange * 0.9f)
                {
                    MoveTowards(tp, row.moveSpeed);
                }
                else if (attackTimer <= 0f)
                {
                    attackTimer = Mathf.Max(0.3f, row.attackInterval);
                    Bite(target);
                }
                return;
            }

            // 没目标：回到主人身侧跟随位
            Vector3 follow = FollowPoint();
            if (Vector3.Distance(transform.position, follow) > 0.6f)
            {
                FaceTo(follow);
                MoveTowards(follow, row.moveSpeed * 1.15f);
            }
            else if (owner != null)
            {
                FaceTo(owner.position + owner.forward * 3f);
            }
        }

        void MoveTowards(Vector3 dest, float speed)
        {
            Vector3 dir = dest - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();
            Vector3 step = dir * speed * Time.deltaTime;
            transform.position += step;

            // 贴地：用射线兜一下，避免走上坡时悬空
            var hits = Physics.RaycastAll(transform.position + Vector3.up * 2f, Vector3.down, 6f);
            float bestY = transform.position.y;
            bool found = false;
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (h.collider.GetComponentInParent<CharacterStats>() != null) continue;
                if (!found || h.point.y > bestY) { bestY = h.point.y; found = true; }
            }
            if (found) transform.position = new Vector3(transform.position.x, bestY, transform.position.z);
        }

        Vector3 FollowPoint()
        {
            if (owner == null) return transform.position;
            Vector3 p = owner.position - owner.forward * row.followDistance + owner.right * 1.1f;
            p.y = owner.position.y;
            return p;
        }

        void FaceTo(Vector3 p)
        {
            Vector3 dir = p - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
        }

        bool TooFarFromOwner(Vector3 p)
        {
            if (owner == null) return false;
            return Vector3.Distance(p, owner.position) > 18f;
        }

        static bool IsAlive(MonsterAI m)
        {
            if (m == null) return false;
            var st = m.GetComponent<CharacterStats>();
            return st != null && st.profile != null && st.profile.currentHealth > 0f;
        }

        MonsterAI FindTarget()
        {
            MonsterAI best = null;
            float bestDist = 999f;
            foreach (var m in Object.FindObjectsOfType<MonsterAI>())
            {
                if (!IsAlive(m)) continue;
                if (TooFarFromOwner(m.transform.position)) continue;
                if (owner != null && XiuXian.Core.SafeZone.IsProtected(m.transform.position)) continue;
                float d = Vector3.Distance(transform.position, m.transform.position);
                if (d < bestDist) { bestDist = d; best = m; }
            }
            return best;
        }

        void Bite(MonsterAI m)
        {
            var st = m.GetComponent<CharacterStats>();
            if (st == null) return;

            var mgr = PetManager.Instance;
            float atk = mgr != null ? mgr.AttackOf(instance) : row.baseAttack;
            // 暴击按 20% 概率，让灵兽输出有起伏
            bool crit = Random.value < 0.2f;
            float dmg = crit ? atk * 1.6f : atk;
            st.TakeDamage(dmg, crit, row.element);

            XiuXian.UI.FloatingTextManager.Spawn(
                m.transform.position + Vector3.up * 2.2f,
                crit ? $"灵兽暴击 {dmg:F0}" : $"灵兽 {dmg:F0}",
                XiuXian.Core.UITheme.C("pal.gold_light"), 22f);
            XiuXian.Core.AudioSystem.Play("hit");

            // 扑咬动作感：向前小冲一下
            Vector3 dir = (m.transform.position - transform.position);
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.position += dir.normalized * 0.35f;
        }
    }
}
