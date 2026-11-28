using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Core
{
    /// <summary>新手引导的一步（新手引导表_Tutorial.csv 的一行）</summary>
    public class TutorialStep
    {
        public string id;
        public int order;
        public string title;
        public string tip;
        public string kind;      // 移动距离 / 按键 / 技能释放
        public string arg;
        public string doneTip;
        public string desc;
    }

    /// <summary>
    /// 新手引导：三步（移动 → 放技能 → 开背包），步骤内容全部来自
    /// StreamingAssets/新手引导表_Tutorial.csv，改表重启即生效。
    /// 完成状态按存档槽记在 PlayerPrefs（xx_tutorial_done_s{槽}），
    /// 同一槽只在第一次进游戏时出现，之后不再打扰。
    /// </summary>
    public class TutorialSystem : MonoBehaviour
    {
        public const string TableFile = "新手引导表_Tutorial.csv";
        const string DoneKeyPrefix = "xx_tutorial_done_s";

        static TutorialSystem instance;

        readonly List<TutorialStep> steps = new List<TutorialStep>();
        int index;
        Transform player;
        float movedMeters;
        float lastSkillTime = -10f;
        float stepStartTime;

        GameObject uiRoot;
        Text progressText;
        Text titleText;
        Text tipText;

        // ================= 生命周期 =================

        static bool IsDone(int slot) => PlayerPrefs.GetInt(DoneKeyPrefix + slot, 0) == 1;

        /// <summary>GameManager 开局调用：没走过引导才挂上去</summary>
        public static void AutoStart()
        {
            if (instance != null) return;
            if (IsDone(SaveSlots.Current)) return;
            if (!File.Exists(Path.Combine(Application.streamingAssetsPath, TableFile)))
            {
                Debug.LogWarning($"[引导] 找不到 {TableFile}，跳过新手引导");
                return;
            }

            var go = new GameObject("TutorialSystem");
            go.AddComponent<TutorialSystem>();
        }

        /// <summary>技能真正放出来时由 SkillManager 通知一下</summary>
        public static void NotifySkillCast()
        {
            if (instance != null) instance.lastSkillTime = Time.time;
        }

        /// <summary>GM/调试用：清掉当前槽的引导完成标记</summary>
        public static void ResetCurrentSlot()
        {
            PlayerPrefs.SetInt(DoneKeyPrefix + SaveSlots.Current, 0);
            PlayerPrefs.Save();
            Debug.Log("[引导] 已重置当前槽的引导状态");
        }

        // ================= CSV =================

        static List<TutorialStep> LoadStaticRows()
        {
            var list = new List<TutorialStep>();
            string path = Path.Combine(Application.streamingAssetsPath, TableFile);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[引导] 找不到 {path}");
                return list;
            }
            try
            {
                var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++)
                {
                    var c = lines[i].TrimStart('\uFEFF').Split(',');
                    if (c.Length < 6) continue;
                    var s = new TutorialStep
                    {
                        id = c[0].Trim(),
                        order = int.TryParse(c[1].Trim(), out int o) ? o : i,
                        title = c[2].Trim(),
                        tip = c[3].Trim(),
                        kind = c[4].Trim(),
                        arg = c.Length > 5 ? c[5].Trim() : "",
                        doneTip = c.Length > 6 ? c[6].Trim() : "",
                        desc = c.Length > 7 ? c[7].Trim() : "",
                    };
                    if (string.IsNullOrEmpty(s.title)) continue;
                    list.Add(s);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[引导] 读表失败：{e.Message}");
            }
            return list;
        }

        // ================= 启动 =================

        void Awake()
        {
            instance = this;
            steps.AddRange(LoadStaticRows());
            steps.Sort((a, b) => a.order.CompareTo(b.order));
            if (steps.Count == 0) { Destroy(gameObject); return; }

            BuildUI();
            ShowStep();
            Debug.Log($"[引导] 载入 {steps.Count} 步新手引导（当前槽 {SaveSlots.Current}）");
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (uiRoot != null) Destroy(uiRoot);
        }

        // ================= UI =================

        void BuildUI()
        {
            var canvasGO = new GameObject("TutorialCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 面板：顶部偏右，避开左上角任务追踪框
            var panel = new GameObject("TutorialPanel", typeof(RectTransform));
            panel.transform.SetParent(canvasGO.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.sizeDelta = new Vector2(600f, 104f);
            prt.anchoredPosition = new Vector2(180f, -150f);
            var bg = panel.AddComponent<Image>();
            bg.color = XiuXian.Core.UITheme.C("ui.c209");
            bg.raycastTarget = false;

            progressText = MakeText(panel.transform, "Progress", "", 15, XiuXian.Core.UITheme.C("ui.c017"), TextAnchor.UpperLeft);
            SetRect(progressText.rectTransform, new Vector2(18f, -8f), new Vector2(240f, 22f));
            titleText = MakeText(panel.transform, "Title", "", 21, XiuXian.Core.UITheme.C("pal.gold"), TextAnchor.UpperLeft);
            SetRect(titleText.rectTransform, new Vector2(18f, -28f), new Vector2(380f, 28f));
            tipText = MakeText(panel.transform, "Tip", "", 16, XiuXian.Core.UITheme.C("ui.c210"), TextAnchor.LowerLeft);
            var trt = tipText.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.sizeDelta = new Vector2(430f, 44f);
            trt.anchoredPosition = new Vector2(18f, 12f);

            // 跳过按钮
            var skipGO = new GameObject("Skip", typeof(RectTransform));
            skipGO.transform.SetParent(panel.transform, false);
            var srt = skipGO.GetComponent<RectTransform>();
            srt.anchorMin = srt.anchorMax = new Vector2(1f, 0.5f);
            srt.pivot = new Vector2(1f, 0.5f);
            srt.sizeDelta = new Vector2(96f, 36f);
            srt.anchoredPosition = new Vector2(-16f, 0f);
            var simg = skipGO.AddComponent<Image>();
            simg.color = XiuXian.Core.UITheme.C("pal.btn_bg");
            var sbtn = skipGO.AddComponent<Button>();
            sbtn.targetGraphic = simg;
            var st = MakeText(skipGO.transform, "Label", "跳 过", 16, XiuXian.Core.UITheme.C("ui.c034"), TextAnchor.MiddleCenter);
            Fill(st.rectTransform);
            sbtn.onClick.AddListener(Skip);

            uiRoot = canvasGO;
        }

        static Text MakeText(Transform parent, string name, string content, int size, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static void SetRect(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        static void Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // ================= 步骤推进 =================

        void ShowStep()
        {
            if (index >= steps.Count) { Finish(); return; }
            var s = steps[index];
            progressText.text = $"新手引导　{index + 1}/{steps.Count}";
            titleText.text = s.title;
            tipText.text = s.tip;
            stepStartTime = Time.time;
            movedMeters = 0f;
            Debug.Log($"[引导] 第{index + 1}步：{s.title}（{s.kind} {s.arg}）");
        }

        void Next()
        {
            var s = steps[index];
            index++;
            ShowStep();
            if (XiuXian.UI.UIManager.Instance != null)
                XiuXian.UI.UIManager.Instance.ShowNotification($"　{(s.doneTip.Length > 0 ? s.doneTip : s.title)} ✔");
        }

        void Update()
        {
            if (index >= steps.Count || steps.Count == 0) return;

            if (player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) player = p.transform;
            }

            var step = steps[index];
            switch (step.kind)
            {
                case "移动距离":
                {
                    if (player == null) return;
                    float need = float.TryParse(step.arg, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float n) ? n : 5f;
                    // 只在没有按住 UI 时统计位移，避免摇镜头被算成走路
                    if (playerPosValid) movedMeters += Vector3.Distance(
                        new Vector3(lastPlayerPos.x, 0f, lastPlayerPos.z),
                        new Vector3(player.position.x, 0f, player.position.z));
                    lastPlayerPos = player.position;
                    playerPosValid = true;
                    if (movedMeters >= need) { playerPosValid = false; Next(); }
                    break;
                }
                case "技能释放":
                {
                    if (lastSkillTime >= stepStartTime) Next();
                    break;
                }
                case "按键":
                {
                    KeyCode key = ParseKey(step.arg);
                    if (key != KeyCode.None && Input.GetKeyDown(key)) Next();
                    break;
                }
                default:
                {
                    // 未知检测方式：看提示里的按键能不能过，别把玩家卡死
                    if (Input.anyKeyDown && Time.time - stepStartTime > 8f) Next();
                    break;
                }
            }
        }

        Vector3 lastPlayerPos;
        bool playerPosValid;

        static KeyCode ParseKey(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return KeyCode.None;
            raw = raw.Trim();
            if (raw.StartsWith("KeyCode.")) raw = raw.Substring("KeyCode.".Length);
            try { return (KeyCode)Enum.Parse(typeof(KeyCode), raw, true); }
            catch { return KeyCode.None; }
        }

        // ================= 结束 =================

        void Skip()
        {
            Debug.Log("[引导] 玩家选择跳过");
            Finish(silent: true);
        }

        void Finish(bool silent = false)
        {
            PlayerPrefs.SetInt(DoneKeyPrefix + SaveSlots.Current, 1);
            PlayerPrefs.Save();
            index = steps.Count;
            if (uiRoot != null) { Destroy(uiRoot); uiRoot = null; }
            if (!silent && XiuXian.UI.UIManager.Instance != null)
                XiuXian.UI.UIManager.Instance.ShowNotification(XiuXian.Core.TextTable.Get("TUT_Complete", "新手引导完成，祝道友早日飞升"));
            Destroy(gameObject);
        }
    }
}
