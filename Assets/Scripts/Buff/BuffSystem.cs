using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;
using XiuXian.Data;

namespace XiuXian.Buff
{
    /// <summary>
    /// 一个激活中的 Buff。
    /// </summary>
    public class ActiveBuff
    {
        public string name;
        public AttributeBonus bonus = AttributeBonus.Zero;
        public float duration;
        public float remaining;

        public float ratio => duration > 0f ? Mathf.Clamp01(remaining / duration) : 0f;
    }

    /// <summary>
    /// Buff 系统 —— 挂在玩家身上。
    /// 负责：限时属性 Buff 的增删、倒计时、汇总写入 CharacterStats.buffBonus，
    /// 以及屏幕左下角的 Buff 角标 HUD（名称 + 剩余秒数）。
    /// </summary>
    public class BuffSystem : MonoBehaviour
    {
        public static BuffSystem Instance { get; private set; }

        public readonly List<ActiveBuff> activeBuffs = new List<ActiveBuff>();

        CharacterStats stats;
        Font uiFont;

        // HUD
        Transform hudRoot;
        readonly List<Text> hudRows = new List<Text>();
        GameObject hudBg;

        public System.Action OnBuffChanged;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            stats = GetComponent<CharacterStats>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            BuildHud();
        }

        /// <summary>
        /// 添加一个限时 Buff。同名 Buff 会刷新时间并取属性叠加（不叠层）。
        /// </summary>
        public void AddBuff(string name, AttributeBonus bonus, float duration)
        {
            if (string.IsNullOrEmpty(name) || duration <= 0f) return;

            var existing = activeBuffs.Find(b => b.name == name);
            if (existing != null)
            {
                // 同名刷新：重置时间，属性取两者较大值（避免重复吃药互相稀释）
                existing.remaining = duration;
                existing.duration = duration;
                existing.bonus = CombineMax(existing.bonus, bonus);
            }
            else
            {
                activeBuffs.Add(new ActiveBuff
                {
                    name = name,
                    bonus = bonus,
                    duration = duration,
                    remaining = duration,
                });
            }

            Recalc();
            RefreshHud();
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("BUFF_Taken", "服下「{0}」，效果持续 {1} 秒", name, duration.ToString("F0")));
            Debug.Log($"[Buff] 激活 {name}，剩余 {duration:F0}s");
        }

        /// <summary>立刻移除某 Buff（GM 测试用）。</summary>
        public void RemoveBuff(string name)
        {
            activeBuffs.RemoveAll(b => b.name == name);
            Recalc();
            RefreshHud();
        }

        /// <summary>清空所有 Buff（读档/死亡用）。</summary>
        public void ClearAll()
        {
            activeBuffs.Clear();
            Recalc();
            RefreshHud();
        }

        static AttributeBonus CombineMax(AttributeBonus a, AttributeBonus b)
        {
            return new AttributeBonus
            {
                maxHealth = Mathf.Max(a.maxHealth, b.maxHealth),
                maxMana = Mathf.Max(a.maxMana, b.maxMana),
                attack = Mathf.Max(a.attack, b.attack),
                defense = Mathf.Max(a.defense, b.defense),
                speed = Mathf.Max(a.speed, b.speed),
                critRate = Mathf.Max(a.critRate, b.critRate),
                critDamage = Mathf.Max(a.critDamage, b.critDamage),
                cultivationSpeed = Mathf.Max(a.cultivationSpeed, b.cultivationSpeed),
            };
        }

        void Update()
        {
            if (activeBuffs.Count == 0) return;

            bool expired = false;
            for (int i = activeBuffs.Count - 1; i >= 0; i--)
            {
                activeBuffs[i].remaining -= Time.deltaTime;
                if (activeBuffs[i].remaining <= 0f)
                {
                    Debug.Log($"[Buff] 消散：{activeBuffs[i].name}");
                    activeBuffs.RemoveAt(i);
                    expired = true;
                }
            }

            if (expired)
            {
                Recalc();
                RefreshHud();
            }
            else
            {
                TickHudClock();
            }
        }

        /// <summary>把所有激活 Buff 的属性汇总写入 CharacterStats.buffBonus。</summary>
        void Recalc()
        {
            if (stats == null) return;
            AttributeBonus total = AttributeBonus.Zero;
            foreach (var b in activeBuffs) total = total + b.bonus;
            stats.buffBonus = total;
            stats.OnStatsChanged?.Invoke();
            OnBuffChanged?.Invoke();
        }

        // ================= HUD（屏幕左下角，纯文字） =================

        void BuildHud()
        {
            Canvas canvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
            {
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) { canvas = c; break; }
            }
            if (canvas == null) canvas = FindObjectOfType<Canvas>();
            if (canvas == null) return;
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var bgGO = new GameObject("BuffHudBg", typeof(RectTransform));
            bgGO.transform.SetParent(canvas.transform, false);
            var brt = (RectTransform)bgGO.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 0f);
            brt.pivot = new Vector2(0f, 0f);
            brt.anchoredPosition = new Vector2(12f, 12f);
            brt.sizeDelta = new Vector2(220f, 40f);
            var bimg = bgGO.AddComponent<Image>();
            bimg.color = XiuXian.Core.UITheme.C("ui.c037");
            bimg.raycastTarget = false;
            hudBg = bgGO;

            hudRoot = bgGO.transform;
            hudBg.SetActive(false);
        }

        void RefreshHud()
        {
            if (hudRoot == null) return;
            for (int i = hudRows.Count - 1; i >= 0; i--)
                if (hudRows[i] != null) Destroy(hudRows[i].gameObject);
            hudRows.Clear();

            foreach (var b in activeBuffs)
            {
                var go = new GameObject("BuffRow_" + b.name, typeof(RectTransform));
                go.transform.SetParent(hudRoot, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(10f, -6f - hudRows.Count * 22f);
                rt.sizeDelta = new Vector2(200f, 20f);
                var t = go.AddComponent<Text>();
                t.font = uiFont;
                t.fontSize = 14;
                t.alignment = TextAnchor.MiddleLeft;
                t.raycastTarget = false;
                t.color = XiuXian.Core.UITheme.C("ui.c160");
                t.text = FormatRow(b);
                hudRows.Add(t);
            }

            if (hudBg != null)
            {
                hudBg.SetActive(activeBuffs.Count > 0);
                var brt = (RectTransform)hudBg.transform;
                brt.sizeDelta = new Vector2(220f, 14f + activeBuffs.Count * 22f);
            }
        }

        /// <summary>只刷新倒计时数字，不重建行。</summary>
        void TickHudClock()
        {
            for (int i = 0; i < activeBuffs.Count && i < hudRows.Count; i++)
            {
                if (hudRows[i] == null) continue;
                hudRows[i].text = FormatRow(activeBuffs[i]);
            }
        }

        static string FormatRow(ActiveBuff b)
        {
            int sec = Mathf.CeilToInt(b.remaining);
            int mm = sec / 60;
            int ss = sec % 60;
            string attr = DescribeBonus(b.bonus);
            return $"{b.name}  {mm:00}:{ss:00}  <color=#9FE8FF>{attr}</color>";
        }

        static string DescribeBonus(AttributeBonus b)
        {
            var sb = new StringBuilder();
            if (b.attack > 0) sb.Append($"攻+{b.attack:F0} ");
            if (b.defense > 0) sb.Append($"防+{b.defense:F0} ");
            if (b.maxHealth > 0) sb.Append($"血+{b.maxHealth:F0} ");
            if (b.cultivationSpeed > 0) sb.Append($"悟速+{b.cultivationSpeed * 100:F0}% ");
            return sb.ToString().Trim();
        }
    }
}
