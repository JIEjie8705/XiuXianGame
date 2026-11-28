using UnityEngine;

namespace XiuXian.Camera
{
    /// <summary>
    /// 2.5D 固定视角相机控制器 —— 挂在 Main Camera 上
    /// 斜 45 度俯视，跟随玩家，支持鼠标边缘平移和滚轮缩放
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        [Header("跟随目标")]
        public Transform target;

        [Header("视角设置")]
        public float angle = 45f;           // 俯视角（度）
        public float distance = 15f;         // 与玩家的距离
        public float minDistance = 8f;
        public float maxDistance = 25f;
        public float zoomSpeed = 5f;

        [Header("跟随设置")]
        public float followSpeed = 5f;
        public Vector3 offset = new Vector3(0, 0, 0); // 额外偏移

        [Header("边缘平移")]
        public float edgeScrollSpeed = 10f;
        public float edgeThreshold = 20f; // 鼠标距屏幕边缘多少像素开始平移

        [Header("平滑")]
        public float smoothTime = 0.25f;
        private Vector3 velocity;

        /// <summary>境界演出用的临时拉近倍率（1 = 正常，&lt;1 拉近），由演出脚本设置与还原。</summary>
        [System.NonSerialized] public float cinematicZoom = 1f;

        /// <summary>全局相机入口（受击震动等反馈用）</summary>
        public static CameraController Instance { get; private set; }

        // 震动状态
        private float shakeStrength;
        private float shakeTimer;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 触发镜头震动（玩家受击等反馈）
        /// </summary>
        public void Shake(float strength = 0.15f, float duration = 0.2f)
        {
            // 叠加时取更强的一次
            if (strength >= shakeStrength || shakeTimer <= 0f)
            {
                shakeStrength = strength;
                shakeTimer = duration;
            }
        }

        private void Start()
        {
            // 自动找玩家模型作为跟随目标，没有就找玩家胶囊体
            if (target == null)
            {
                var model = GameObject.Find("PlayerModel");
                if (model != null)
                {
                    target = model.transform;
                }
                else
                {
                    var player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null) target = player.transform;
                }
            }
            // 设置初始旋转
            SetCameraRotation();
        }

        private void SetCameraRotation()
        {
            transform.rotation = Quaternion.Euler(angle, 0, 0);
        }

        private void LateUpdate()
        {
            // 每帧检查，如果没找到目标，自动找玩家
            if (target == null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
            }
            if (target == null) return;

            // 滚轮缩放：任一 UI 面板打开时，滚轮交给面板的 ScrollRect 上下滚动，
            // 不缩放相机；只有面板全部关闭后才恢复滚轮缩放视角。
            bool uiPanelOpen = XiuXian.UI.UIManager.Instance != null
                && XiuXian.UI.UIManager.Instance.IsAnyPanelOpen();
            if (!uiPanelOpen)
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                distance -= scroll * zoomSpeed;
                distance = Mathf.Clamp(distance, minDistance, maxDistance);
            }

            // 计算目标位置（演出拉近时按倍率收缩视距）
            float wantDistance = distance * Mathf.Clamp(cinematicZoom, 0.2f, 1.5f);
            Vector3 desiredPosition = target.position
                - transform.forward * wantDistance
                + offset;

            // 平滑跟随
            transform.position = Vector3.SmoothDamp(
                transform.position, desiredPosition,
                ref velocity, smoothTime
            );

            // 鼠标边缘平移
            HandleEdgeScroll();

            // 受击震动：叠加随机偏移并随剩余时间衰减
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                float k = Mathf.Clamp01(shakeTimer) * shakeStrength;
                transform.position += new Vector3(
                    Random.Range(-k, k), Random.Range(-k, k), 0f);
            }
        }

        private void HandleEdgeScroll()
        {
            Vector3 move = Vector3.zero;
            Vector3 mousePos = Input.mousePosition;

            if (mousePos.x <= edgeThreshold)
                move.x -= edgeScrollSpeed * Time.deltaTime;
            if (mousePos.x >= Screen.width - edgeThreshold)
                move.x += edgeScrollSpeed * Time.deltaTime;
            if (mousePos.y <= edgeThreshold)
                move.z -= edgeScrollSpeed * Time.deltaTime;
            if (mousePos.y >= Screen.height - edgeThreshold)
                move.z += edgeScrollSpeed * Time.deltaTime;

            transform.position += transform.right * move.x + transform.forward * move.z;
        }

        /// <summary>
        /// 设置新的跟随目标
        /// </summary>
        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }
    }
}
