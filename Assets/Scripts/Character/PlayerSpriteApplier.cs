using UnityEngine;

namespace XiuXian.Character
{
    /// <summary>
    /// 玩家精灵图应用器：带行走动画，定时切换帧
    /// </summary>
    public class PlayerSpriteApplier : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Texture2D tex;
        private int frameW;
        private int frameH;
        private int currentFrame;
        private float timer;
        public float frameRate = 0.15f;

        void Start()
        {
            // 暂时关闭玩家2D贴图，先不加载
            enabled = false;
            return;
            // 下面是原来的贴图代码，先注释掉
            /*
            tex = Resources.Load<Texture2D>("Art/Characters/player_sprite");
            if (tex == null)
            {
                Debug.LogWarning("[玩家精灵] 找不到 player_sprite");
                return;
            }
            frameW = tex.width / 6;
            frameH = tex.height / 8;
            var spriteObj = new GameObject("PlayerSprite");
            spriteObj.transform.SetParent(transform);
            spriteObj.transform.localPosition = Vector3.zero;
            sr = spriteObj.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            spriteObj.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
            spriteObj.transform.localRotation = Quaternion.Euler(0, 0, 0);
            var rend = GetComponent<Renderer>();
            if (rend != null) rend.enabled = false;
            UpdateFrame();
            Debug.Log("[玩家精灵] 应用成功，开始行走动画");
            */
        }

        void Update()
        {
            if (sr == null || tex == null) return;
            timer += Time.deltaTime;
            if (timer >= frameRate)
            {
                timer = 0f;
                currentFrame++;
                if (currentFrame >= 6) currentFrame = 0;
                UpdateFrame();
            }
        }

        void UpdateFrame()
        {
            int col = currentFrame % 6;
            float x = col * frameW;
            float y = tex.height - frameH;
            var sprite = Sprite.Create(tex, new Rect(x, y, frameW, frameH), new Vector2(0.5f, 0.5f));
            sr.sprite = sprite;
        }
    }
}
