using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Character
{
    /// <summary>
    /// 2.5D 角色移动控制器 —— 挂在主角 GameObject 上
    /// 支持：点击移动（鼠标点地面移动）、WASD键盘移动
    /// </summary>
    [RequireComponent(typeof(CharacterStats))]
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerController : MonoBehaviour
    {
        [Header("移动设置")]
        // 默认值来自 战斗表_Combat.csv（场景里若序列化过会覆盖，改表后新建玩家才用新值）
        public float moveSpeed = XiuXian.Core.CombatTable.Value("player_move_speed", 5f);
        public float rotationSpeed = XiuXian.Core.CombatTable.Value("player_rotation_speed", 10f);

        [Header("地面检测")]
        public LayerMask groundLayer;

        private CharacterStats stats;
        private Rigidbody rb;
        private Animator animator;
        private Vector3 moveTarget;
        private bool isMoving = false;
        private bool isTargetMove = false; // true=点击寻路模式；false=WASD直控模式

        // 动画参数名（需要在 Animator 中设置对应参数）
        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimIsMoving = Animator.StringToHash("IsMoving");

        private void Awake()
        {
            stats = GetComponent<CharacterStats>();
            rb = GetComponent<Rigidbody>();
            animator = GetComponent<Animator>();

            // 2.5D 视角下锁定刚体旋转
            rb.freezeRotation = true;
            rb.useGravity = true;

            moveTarget = transform.position;

            // 移速/转身速度以 战斗表_Combat.csv 为唯一来源，预制体里序列化的旧值不再生效
            moveSpeed = XiuXian.Core.CombatTable.Value("player_move_speed", moveSpeed);
            rotationSpeed = XiuXian.Core.CombatTable.Value("player_rotation_speed", rotationSpeed);
        }

        private void Update()
        {
            // ESC 暂停时冻结一切输入与移动：timeScale=0 下 deltaTime 已为 0，
            // 提前 return 是防止暂停中仍会排队点击寻路目标、把移动状态写乱。
            if (XiuXian.UI.UIManager.Instance != null && XiuXian.UI.UIManager.Instance.IsPaused) return;

            TickDodgeTimers();
            HandleInput();
            HandleMovement();
            ApplyStanceLock();
            UpdateAnimator();
            CheckOutOfBounds();
        }

        // 待机/打坐时把水平位移锁死：否则怪物（同为动态刚体）走近时会把你顶得往后滑
        private bool stanceLocked;

        private void ApplyStanceLock()
        {
            var cult = GetComponent<XiuXian.Cultivation.CultivationSystem>();
            bool hold = !isMoving || (cult != null && cult.isMeditating);
            if (hold == stanceLocked) return;
            stanceLocked = hold;
            if (hold)
            {
                rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ
                                 | RigidbodyConstraints.FreezeRotation;
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);   // 顺手清掉残余的推挤速度
            }
            else
            {
                rb.constraints = RigidbodyConstraints.FreezeRotation;
            }
        }

        private void OnDisable()
        {
            if (rb != null) rb.constraints = RigidbodyConstraints.FreezeRotation;   // 别把锁留给下次启用
        }

        // 防掉出兜底：跌出地面（走出边缘/穿模）后自动传送回原点
        private void CheckOutOfBounds()
        {
            if (transform.position.y > -15f) return;

            rb.constraints = RigidbodyConstraints.FreezeRotation;   // 解锁水平，否则传送可能被刚体约束挡住
            stanceLocked = false;
            transform.position = new Vector3(0f, 1f, 0f);
            rb.velocity = Vector3.zero;
            moveTarget = transform.position;
            isMoving = false;
            isTargetMove = false;
            Debug.Log("[移动] 掉出世界边界，已传送回原点");
            if (XiuXian.UI.UIManager.Instance != null)
                XiuXian.UI.UIManager.Instance.ShowNotification(XiuXian.Core.TextTable.Get("SYS_OutOfBounds", "掉出了边界，已回到原点"));
        }

        // ============= 输入处理 =============

        // WASD 直控状态（按住走、松开停），由 HandleInput 更新、HandleMovement 消费
        private Vector3 axisInput;
        private bool usingAxis;

        // ============= 闪避（Shift 冲刺 + 无敌帧）=============
        // 全部数值来自 战斗表_Combat.csv，改表重进 Play 生效
        private float dodgeTimer;          // 冲刺剩余时间
        private float dodgeCooldownTimer;  // 冷却剩余时间
        private Vector3 dodgeDir;          // 冲刺方向

        private void TickDodgeTimers()
        {
            if (dodgeTimer > 0f) dodgeTimer -= Time.deltaTime;
            if (dodgeCooldownTimer > 0f) dodgeCooldownTimer -= Time.deltaTime;
        }

        /// <summary>触发闪避：朝当前移动方向（没按键时朝面朝方向）短距冲刺，并给一段无敌帧。</summary>
        private void TryDodge()
        {
            if (dodgeTimer > 0f || dodgeCooldownTimer > 0f) return;

            // 打坐入定时不能闪避（否则等于免费脱离）
            var cult = GetComponent<XiuXian.Cultivation.CultivationSystem>();
            if (cult != null && cult.isMeditating) return;

            Vector3 dir = usingAxis ? axisInput : transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dodgeDir = dir.normalized;

            dodgeTimer = XiuXian.Core.CombatTable.Value("dodge_time", 0.22f);
            dodgeCooldownTimer = XiuXian.Core.CombatTable.Value("dodge_cooldown", 0.9f);
            stats.SetInvulnerable(XiuXian.Core.CombatTable.Value("dodge_invuln", 0.30f));

            isMoving = true;
            isTargetMove = false;   // 冲刺中中断点击寻路，结束由下一次输入决定
            XiuXian.Core.AudioSystem.Play("dash");
            XiuXian.UI.FloatingTextManager.Spawn(transform.position + Vector3.up * 2.0f, "闪避！",
                XiuXian.Core.UITheme.C("pal.gold_light"), 24f);
        }

        private void HandleInput()
        {
            // WASD 键盘移动（优先级高于点击移动）：按住期间持续前进，松开立即停止
            // 按键来自 按键表_KeyBindings.csv 的 MoveUp/MoveDown/MoveLeft/MoveRight
            float h = (XiuXian.Core.KeyBindings.Held("MoveRight") ? 1f : 0f) - (XiuXian.Core.KeyBindings.Held("MoveLeft") ? 1f : 0f);
            float v = (XiuXian.Core.KeyBindings.Held("MoveUp") ? 1f : 0f) - (XiuXian.Core.KeyBindings.Held("MoveDown") ? 1f : 0f);
            usingAxis = h != 0 || v != 0;
            axisInput = usingAxis ? new Vector3(h, 0, v).normalized : Vector3.zero;
            if (usingAxis)
            {
                isMoving = true;
                isTargetMove = false; // 键盘介入时中断点击寻路
            }
            else if (isMoving && !isTargetMove)
            {
                StopMoving(); // 键盘松开且不是点击寻路状态：立即停
            }

            // 闪避（默认 Left Shift，按键表 Dodge）：冲刺 + 无敌帧
            if (XiuXian.Core.KeyBindings.Down("Dodge"))
            {
                TryDodge();
            }

            // 鼠标点击移动（键盘无输入、且指针不在 UI 上时才生效，
            // 避免背包/商城等面板里点击物品时角色跟着走）
            if (!usingAxis && Input.GetMouseButtonDown(0) && !IsPointerOverUI())
            {
                Ray ray = UnityEngine.Camera.main.ScreenPointToRay(Input.mousePosition);
                RaycastHit hit;
                if (Physics.Raycast(ray, out hit, 1000f, groundLayer))
                {
                    moveTarget = hit.point;
                    isTargetMove = true;
                    isMoving = true;
                }
            }

            // 按空格停止
            if (Input.GetKeyDown(KeyCode.Space))
            {
                StopMoving();
            }
        }

        /// <summary>
        /// 指针是否悬停在可交互 UI 上：RaycastAll 判 EventSystem；
        /// 并兜底判断 Canvas 下是否有激活的面板（部分运行时生成的标签未关闭射线检测）。
        /// </summary>
        private bool IsPointerOverUI()
        {
            if (UnityEngine.EventSystems.EventSystem.current == null) return false;
            if (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return true;

            var canvas = XiuXian.UI.UIManager.Instance != null
                ? XiuXian.UI.UIManager.Instance.GetComponent<Canvas>() : null;
            if (canvas == null) return false;
            for (int i = 0; i < canvas.transform.childCount; i++)
            {
                var child = canvas.transform.GetChild(i);
                if (child != null && child.gameObject.activeInHierarchy &&
                    child.name.EndsWith("Panel", System.StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        // ============= 移动逻辑 =============

        private void HandleMovement()
        {
            if (!isMoving) return;

            // 闪避冲刺优先：无视输入直接沿 dodgeDir 高速位移，期间无敌帧由 CharacterStats 挡伤害
            if (dodgeTimer > 0f)
            {
                float dashSpeed = XiuXian.Core.CombatTable.Value("dodge_speed", 11f);
                rb.velocity = new Vector3(dodgeDir.x * dashSpeed, rb.velocity.y, dodgeDir.z * dashSpeed);
                return;
            }

            // 打坐入定时不能走动（否则"边跑边涨修为"，打坐就没有代价了）
            var cult = GetComponent<XiuXian.Cultivation.CultivationSystem>();
            if (cult != null && cult.isMeditating)
            {
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                return;
            }

            // 属性速度 → 移速的换算系数来自 战斗表_Combat.csv
            float actualSpeed = moveSpeed + stats.FinalSpeed * XiuXian.Core.CombatTable.Value("stat_speed_to_move", 0.1f);
            Vector3 direction;

            if (usingAxis)
            {
                // WASD 直控：沿按键方向前进，松手由 HandleInput 调用 StopMoving
                direction = axisInput;
            }
            else
            {
                // 点击寻路：走向目标点，到达即停
                direction = moveTarget - transform.position;
                direction.y = 0; // 保持水平移动

                if (direction.magnitude < 0.3f)
                {
                    StopMoving();
                    return;
                }
                direction.Normalize();
            }

            // 平滑旋转朝向移动方向
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, targetRotation, rotationSpeed * Time.deltaTime
            );

            // 移动
            Vector3 velocity = direction * actualSpeed;
            rb.velocity = new Vector3(velocity.x, rb.velocity.y, velocity.z);
        }

        // ============= 动画更新 =============

        private void UpdateAnimator()
        {
            if (animator == null) return;

            float speed = new Vector3(rb.velocity.x, 0, rb.velocity.z).magnitude;
            animator.SetFloat(AnimSpeed, speed);
            animator.SetBool(AnimIsMoving, speed > 0.1f);
        }

        // ============= 公共接口 =============

        /// <summary>
        /// 强制角色移动到指定世界坐标（任务/传送用）
        /// </summary>
        public void MoveTo(Vector3 worldPosition)
        {
            moveTarget = worldPosition;
            isTargetMove = true;
            isMoving = true;
        }

        /// <summary>
        /// 立即停止移动
        /// </summary>
        public void StopMoving()
        {
            isMoving = false;
            isTargetMove = false;
            moveTarget = transform.position;
            rb.velocity = Vector3.zero;
        }
    }
}
