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
        public float moveSpeed = 5f;
        public float rotationSpeed = 10f;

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
        }

        private void Update()
        {
            // ESC 暂停时冻结一切输入与移动：timeScale=0 下 deltaTime 已为 0，
            // 提前 return 是防止暂停中仍会排队点击寻路目标、把移动状态写乱。
            if (XiuXian.UI.UIManager.Instance != null && XiuXian.UI.UIManager.Instance.IsPaused) return;

            HandleInput();
            HandleMovement();
            UpdateAnimator();
            CheckOutOfBounds();
        }

        // 防掉出兜底：跌出地面（走出边缘/穿模）后自动传送回原点
        private void CheckOutOfBounds()
        {
            if (transform.position.y > -15f) return;

            transform.position = new Vector3(0f, 1f, 0f);
            rb.velocity = Vector3.zero;
            moveTarget = transform.position;
            isMoving = false;
            isTargetMove = false;
            Debug.Log("[移动] 掉出世界边界，已传送回原点");
            if (XiuXian.UI.UIManager.Instance != null)
                XiuXian.UI.UIManager.Instance.ShowNotification("掉出了边界，已回到原点");
        }

        // ============= 输入处理 =============

        // WASD 直控状态（按住走、松开停），由 HandleInput 更新、HandleMovement 消费
        private Vector3 axisInput;
        private bool usingAxis;

        private void HandleInput()
        {
            // WASD 键盘移动（优先级高于点击移动）：按住期间持续前进，松开立即停止
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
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

            float actualSpeed = moveSpeed + stats.FinalSpeed * 0.1f;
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
