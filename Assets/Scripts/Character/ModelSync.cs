using UnityEngine;

namespace XiuXian.Character
{
    /// <summary>
    /// 模型位置同步：每帧强制对齐到玩家，永远不会分开
    /// </summary>
    public class ModelSync : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset;

        void Update()
        {
            SyncPosition();
        }

        void LateUpdate()
        {
            SyncPosition();
        }

        void SyncPosition()
        {
            if (target != null)
            {
                transform.position = target.position + offset;
                transform.rotation = target.rotation;
            }
        }
    }
}
