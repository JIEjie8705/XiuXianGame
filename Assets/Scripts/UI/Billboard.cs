using UnityEngine;

namespace XiuXian.UI
{
    /// <summary>
    /// 让头顶文字/标记始终正对摄像机（2.5D 斜视角下也能看清精英词缀）。
    /// </summary>
    public class Billboard : MonoBehaviour
    {
        private Transform cam;

        public void Init()
        {
            var c = UnityEngine.Camera.main;
            cam = c != null ? c.transform : null;
        }

        private void LateUpdate()
        {
            if (cam == null)
            {
                var c = UnityEngine.Camera.main;
                if (c == null) return;
                cam = c.transform;
            }
            // 直接跟随相机朝向：文字平面与视平面平行，不会出现镜像
            transform.rotation = cam.rotation;
        }
    }
}
