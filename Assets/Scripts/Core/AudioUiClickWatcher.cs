using UnityEngine;
using UnityEngine.EventSystems;

namespace XiuXian.Core
{
    /// <summary>
    /// 全局 UI 点击音：不逐个按钮去打点，鼠标左键抬起且指针落在 UI 上就响一声。
    /// 由 AudioSystem 在创建音频根节点时自动挂上。
    /// </summary>
    public class AudioUiClickWatcher : MonoBehaviour
    {
        void Update()
        {
            if (!Application.isPlaying) return;
            if (!Input.GetMouseButtonUp(0)) return;

            var es = EventSystem.current;
            if (es != null && es.IsPointerOverGameObject())
                AudioSystem.Play("ui_click");
        }
    }
}
