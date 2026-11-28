using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.UI
{
    /// <summary>
    /// 当前目标血条 —— 显示在技能栏正上方一行
    /// 显示：怪物名字 + 血条 + 剩余血量/总血量
    /// 不依赖场景里已有的 Canvas，自己建一个专属 Overlay Canvas，保证一定可见
    /// </summary>
    public class TargetHpBarUI : MonoBehaviour
    {
        public static TargetHpBarUI Instance { get; private set; }

        [Header("UI元素")]
        public Text monsterNameText;
        public Image hpFill;
        public Text hpText;

        // 血条填充的满宽（像素），用于按比例缩放填充条
        public float fillFullWidth = 440f;
        public float fillHeight = 22f;

        private Character.CharacterStats currentTarget;

        void Awake()
        {
            Instance = this;
        }

        /// <summary>设置当前目标并显示血条。传空或传已死目标会自动切到下一只最近的怪</summary>
        public void SetTarget(Character.CharacterStats target)
        {
            // 目标为空或已经死了：立刻找下一只最近的活怪，找不到才隐藏
            if (target == null || target.profile == null || target.profile.currentHealth <= 0)
            {
                target = FindNextMonster();
            }

            if (target == null)
            {
                Hide();
                return;
            }

            currentTarget = target;
            gameObject.SetActive(true);
            // 确保永远排在同级最后一层，压在其他 UI 上面
            transform.SetAsLastSibling();
            UpdateHpBar();
            var rt = (RectTransform)transform;
            Debug.Log($"[目标血条] 显示 {target.profile.characterName} | Canvas={rt.parent?.name} 位置={rt.anchoredPosition} 大小={rt.sizeDelta} active={gameObject.activeInHierarchy}");
        }

        /// <summary>隐藏血条</summary>
        public void Hide()
        {
            currentTarget = null;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (currentTarget == null) return;

            // 目标死了：立刻切到下一个最近的活怪，没有就隐藏
            if (currentTarget.profile == null || currentTarget.IsDead())
            {
                var next = FindNextMonster();
                if (next != null) SetTarget(next);
                else Hide();
                return;
            }

            UpdateHpBar();
        }

        void UpdateHpBar()
        {
            if (currentTarget == null || currentTarget.profile == null) return;

            int max = Mathf.FloorToInt(currentTarget.FinalMaxHealth);
            int cur = Mathf.FloorToInt(currentTarget.profile.currentHealth);
            float ratio = max > 0 ? Mathf.Clamp01((float)cur / max) : 0f;

            // 用宽度控制填充比例（不依赖 sprite，所以 fillAmount 无效，必须改尺寸）
            if (hpFill != null)
            {
                var frt = (RectTransform)hpFill.transform;
                frt.sizeDelta = new Vector2(Mathf.Max(0f, fillFullWidth * ratio), fillHeight);
            }
            if (hpText != null) hpText.text = $"{cur}/{max}";
            if (monsterNameText != null) monsterNameText.text = currentTarget.profile.characterName;
        }

        /// <summary>找下一个最近的活怪（只认带 MonsterAI 的真怪物）</summary>
        Character.CharacterStats FindNextMonster()
        {
            var all = FindObjectsOfType<Character.CharacterStats>();
            Character.CharacterStats nearest = null;
            float minDist = float.MaxValue;
            Vector3 myPos = transform.position;
            var player = GameObject.FindWithTag("Player");
            if (player != null) myPos = player.transform.position;

            foreach (var e in all)
            {
                if (e == null || e.profile == null) continue;
                if (e.GetComponent<Character.MonsterAI>() == null) continue;
                if (e.IsDead()) continue;
                float d = Vector3.Distance(myPos, e.transform.position);
                if (d < minDist) { minDist = d; nearest = e; }
            }
            return nearest;
        }

        /// <summary>创建目标血条（专属 Overlay Canvas，不依赖场景里已有的 Canvas）</summary>
        public static TargetHpBarUI CreateDefault()
        {
            // 已经存在就直接返回，避免重复创建
            if (Instance != null) return Instance;
            var existed = GameObject.Find("TargetHpBarCanvas");
            if (existed != null)
            {
                var old = existed.GetComponentInChildren<TargetHpBarUI>(true);
                if (old != null) { Instance = old; return old; }
            }

            // ---- 1. 专属 Overlay Canvas ----
            var canvasGo = new GameObject("TargetHpBarCanvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;          // 压在所有普通 UI 上面
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Debug.Log("[目标血条] 已创建专属 Overlay Canvas (sortingOrder=100)");

            // ---- 2. 血条根节点：屏幕底部中间，技能栏上方 ----
            var go = new GameObject("TargetHpBar", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 210f);   // 技能栏上方一行
            rt.sizeDelta = new Vector2(480f, 52f);

            // 底色（深色底板）
            var bg = go.AddComponent<Image>();
            bg.color = XiuXian.Core.UITheme.C("ui.c079");
            bg.raycastTarget = false;

            // 怪物名字
            var nameGO = new GameObject("Name", typeof(RectTransform));
            nameGO.transform.SetParent(go.transform, false);
            var nrt = (RectTransform)nameGO.transform;
            nrt.anchorMin = new Vector2(0f, 1f); nrt.anchorMax = new Vector2(1f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -3f);
            nrt.sizeDelta = new Vector2(-20f, 22f);
            var nameText = nameGO.AddComponent<Text>();
            nameText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nameText.fontSize = 15;
            nameText.fontStyle = FontStyle.Bold;
            nameText.alignment = TextAnchor.MiddleCenter;
            nameText.color = XiuXian.Core.UITheme.C("ui.c063");
            nameText.raycastTarget = false;
            nameText.text = "怪物";

            // 血条槽（暗红）
            var slotGO = new GameObject("Slot", typeof(RectTransform));
            slotGO.transform.SetParent(go.transform, false);
            var srt = (RectTransform)slotGO.transform;
            srt.anchorMin = new Vector2(0f, 0f); srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = new Vector2(0f, 6f);
            srt.sizeDelta = new Vector2(-40f, 22f);
            var slot = slotGO.AddComponent<Image>();
            slot.color = XiuXian.Core.UITheme.C("ui.c072");
            slot.raycastTarget = false;

            // 血条填充（左对齐，靠改宽度表现血量比例）
            var fillGO = new GameObject("Fill", typeof(RectTransform));
            fillGO.transform.SetParent(slotGO.transform, false);
            var frt = (RectTransform)fillGO.transform;
            frt.anchorMin = new Vector2(0f, 0.5f); frt.anchorMax = new Vector2(0f, 0.5f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.anchoredPosition = new Vector2(2f, 0f);
            frt.sizeDelta = new Vector2(440f, 18f);
            var fill = fillGO.AddComponent<Image>();
            fill.color = XiuXian.Core.UITheme.C("ui.c062");
            fill.raycastTarget = false;

            // 血量数字（压在血条中间）
            var hpGO = new GameObject("HpText", typeof(RectTransform));
            hpGO.transform.SetParent(slotGO.transform, false);
            var hrt = (RectTransform)hpGO.transform;
            hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
            hrt.offsetMin = Vector2.zero; hrt.offsetMax = Vector2.zero;
            var hpText = hpGO.AddComponent<Text>();
            hpText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hpText.fontSize = 14;
            hpText.fontStyle = FontStyle.Bold;
            hpText.alignment = TextAnchor.MiddleCenter;
            hpText.color = Color.white;
            hpText.raycastTarget = false;
            hpText.text = "0/0";

            // ---- 3. 挂脚本并绑定 ----
            var bar = go.AddComponent<TargetHpBarUI>();
            bar.monsterNameText = nameText;
            bar.hpFill = fill;
            bar.hpText = hpText;
            bar.fillFullWidth = 440f;
            bar.fillHeight = 18f;
            Instance = bar;
            go.SetActive(false);   // 等锁定到怪物再显示

            Debug.Log("[目标血条] 创建完成：TargetHpBarCanvas / TargetHpBar，位置(0,210) 大小480x52");
            return bar;
        }
    }
}
