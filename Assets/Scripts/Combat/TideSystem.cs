using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.Combat
{
    /// <summary>
    /// 妖潮夜袭：入夜后分波次从玩家四周刷妖，全部击退后发奖励并放晴。
    /// 波次/数值/节奏/奖励全部来自 StreamingAssets 的 妖潮表_Tide.csv + 妖潮周期_TideCycle.csv。
    /// 触发方式：按 Y 手动召来妖潮（测试/主动挑战），或由配置里的 autoFirstDelay 自动入夜。
    /// </summary>
    public class TideSystem : MonoBehaviour
    {
        public static TideSystem Instance { get; private set; }

        /// <summary>是否处于夜晚压暗阶段（天候系统据此避让光照控制）</summary>
        public bool NightActive => nightAlphaTarget > 0.01f;

        public enum Phase { Day, Warn, Wave, Gap, Rest }

        XiuXian.Core.TideConfig cfg;
        Phase phase = Phase.Day;
        float timer;               // 当前阶段倒计时
        float waveElapsed;
        int waveIndex = -1;

        float nightAlphaCur;       // 当前压暗
        float nightAlphaTarget;

        readonly List<GameObject> spawned = new List<GameObject>();

        // 夜晚光照
        Light sunLight;
        float sunBaseIntensity = 1f;
        Color sunBaseColor = Color.white;

        // HUD
        Canvas canvas;
        Image dimImage;
        Image bannerBg;
        Text bannerText;
        Text subText;

        float hudTimer;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            cfg = TideTable.Config;
            BuildHud();
            CacheSun();
            if (cfg.manualOnly)
                timer = 0f;
            else
                timer = Mathf.Max(1f, cfg.autoFirstDelay);
            LogState($"就绪：manualOnly={cfg.manualOnly} autoFirstDelay={cfg.autoFirstDelay} 波数={TideTable.Waves.Count}");
        }

        void OnDestroy()
        {
            if (sunLight != null) sunLight.intensity = sunBaseIntensity;
            if (Instance == this) Instance = null;
        }

        /// <summary>GM/热重载：重读两张妖潮表（运行中也能生效）</summary>
        public void ReloadTables()
        {
            XiuXian.Core.TideTable.Reload();
            cfg = XiuXian.Core.TideTable.Config;
            LogState($"配置重载：共 {XiuXian.Core.TideTable.Waves.Count} 波，预警 {cfg.warnSeconds}s");
        }

        // ================= 外部入口 =================

        /// <summary>立即召来一波妖潮（白天/休整期可用；正在妖潮中则忽略）</summary>
        public static bool TriggerNow()
        {
            if (Instance == null) return false;
            if (Instance.phase == Phase.Wave || Instance.phase == Phase.Warn || Instance.phase == Phase.Gap) return false;
            Instance.BeginNight();
            return true;
        }

        /// <summary>GM 调试：清掉当前这一波，直接推进到结算</summary>
        public void DebugClearWave()
        {
            if (phase != Phase.Wave) return;
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] != null) Destroy(spawned[i]);
            spawned.Clear();
            OnWaveCleared();
        }

        /// <summary>GM 调试：立刻结束整场妖潮（清怪 + 发通关奖励 + 天亮）</summary>
        public void DebugFinishTide()
        {
            if (phase == Phase.Day || phase == Phase.Rest) return;
            FinishTide();
        }

        // ================= 主循环 =================

        void Update()
        {
            if (cfg == null) cfg = TideTable.Config;

            // 暂停/面板打开：节奏冻结，但不关灯
            bool paused = XiuXian.UI.UIManager.Instance != null && XiuXian.UI.UIManager.Instance.IsPaused;

            if (!paused)
            {
                if (XiuXian.Core.KeyBindings.Down("Tide")) TriggerNow();

                float dt = Time.deltaTime;
                switch (phase)
                {
                    case Phase.Day:
                        if (!cfg.manualOnly)
                        {
                            timer -= dt;
                            if (timer <= 0f) BeginNight();
                        }
                        break;

                    case Phase.Warn:
                        timer -= dt;
                        if (timer <= 0f) StartWave(0);
                        break;

                    case Phase.Wave:
                        waveElapsed += dt;
                        if (RemainingAlive() <= 0) OnWaveCleared();
                        else if (waveElapsed >= cfg.waveTimeout) OnWaveTimeout();
                        break;

                    case Phase.Gap:
                        timer -= dt;
                        if (timer <= 0f) StartWave(waveIndex + 1);
                        break;

                    case Phase.Rest:
                        timer -= dt;
                        if (timer <= 0f) SetDay();
                        break;
                }
            }

            // 夜晚压暗过渡（用不受暂停影响的方式收尾）
            float fade = Mathf.Max(0.05f, cfg.nightFade);
            nightAlphaCur = Mathf.MoveTowards(nightAlphaCur, nightAlphaTarget, Time.unscaledDeltaTime / fade);
            if (dimImage != null)
            {
                var c = dimImage.color;
                c.a = nightAlphaCur;
                dimImage.color = c;
            }
            ApplySunlight();

            hudTimer -= Time.unscaledDeltaTime;
            if (hudTimer <= 0f)
            {
                hudTimer = 0.15f;
                RefreshHud();
            }
        }

        // ================= 阶段切换 =================

        void SetDay()
        {
            phase = Phase.Day;
            timer = cfg.manualOnly ? 0f : Mathf.Max(1f, cfg.daySeconds);
            nightAlphaTarget = 0f;
            ClearRemainingSpawned();
            LogState("白天：妖潮已退，村里恢复平静");
        }

        void BeginNight()
        {
            if (TideTable.Waves.Count == 0)
            {
                XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("TIDE_TableEmpty", "妖潮表为空，无法召来妖潮"));
                return;
            }
            phase = Phase.Warn;
            timer = Mathf.Max(1f, cfg.warnSeconds);
            nightAlphaTarget = cfg.nightAlpha;
            XiuXian.Core.AudioSystem.Play("tide_horn");
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("TIDE_Coming", "夜风骤起，妖潮将至！{0} 秒后第一波袭来", Mathf.CeilToInt(timer)));
            LogState($"预警：{timer:F0} 秒后开打，共 {TideTable.Waves.Count} 波");
        }

        void StartWave(int index)
        {
            if (index < 0 || index >= TideTable.Waves.Count) { FinishTide(); return; }

            waveIndex = index;
            waveElapsed = 0f;
            phase = Phase.Wave;
            ClearRemainingSpawned();

            var w = TideTable.Waves[index];
            var player = PlayerTransform();
            if (player == null)
            {
                XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("TIDE_NoPlayer", "找不到玩家，妖潮暂缓"));
                phase = Phase.Warn;
                timer = 5f;
                return;
            }

            var row = XiuXian.Core.CharacterTable.Get(w.monster, XiuXian.Core.GameManager.HomeRegion);
            if (row == null) row = XiuXian.Core.CharacterTable.Get(w.monster);
            if (row == null)
            {
                Debug.LogWarning($"[妖潮] 角色表里没有怪物「{w.monster}」，跳过第 {w.wave} 波");
                OnWaveCleared();
                return;
            }

            int total = Mathf.Max(1, w.count + XiuXian.World.WeatherSystem.TideWaveBonus);
            for (int i = 0; i < total; i++)
            {
                float ang = (360f / total) * i + Random.Range(-18f, 18f);
                float rad = w.radius + Random.Range(0f, 2f);
                Vector3 pos = player.position
                    + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), 0f, Mathf.Sin(ang * Mathf.Deg2Rad)) * rad;
                pos.y = player.position.y;

                var go = XiuXian.Core.MonsterFactory.Create(row.name, XiuXian.Core.UITheme.C("ui.c146"), pos);
                go.name = $"Tide_{row.name}";

                var ai = go.AddComponent<XiuXian.Character.MonsterAI>();
                ai.moveSpeed = row.moveSpeed;
                ai.detectRange = 20f;
                ai.attackRange = 2f;
                ai.attackCooldown = w.isBoss ? 2.6f : 2f;
                ai.attackDamage = row.atk * w.atkMul;
                ai.expReward = row.exp;
                ai.respawnDelay = 0f;          // 妖潮怪死了就清场，不重生

                var st = go.GetComponent<XiuXian.Character.CharacterStats>();
                if (st != null)
                {
                    if (st.profile == null) st.profile = new XiuXian.Data.CharacterProfile();
                    st.profile.characterName = row.name;
                    st.profile.level = row.level + w.levelBonus;
                    st.profile.maxHealth = Mathf.Max(10f, row.hp * w.hpMul);
                    st.profile.currentHealth = st.profile.maxHealth;
                    st.profile.attack = row.atk * w.atkMul;
                    st.profile.defense = row.def;
                    st.profile.speed = row.moveSpeed;
                    st.element = row.element;
                }

                // 精英 / BOSS 词缀（种类与数值来自 词缀表_Elite.csv）
                if (w.isBoss)
                {
                    XiuXian.Character.EliteAffix.Attach(go, row.level + w.levelBonus, 2);
                    go.AddComponent<XiuXian.Combat.BossPhaseController>();
                    go.name = $"Tide_首领_{row.name}";
                }
                else if (XiuXian.Core.EliteAffixTable.All.Count > 0 && Random.value < w.eliteChance)
                {
                    XiuXian.Character.EliteAffix.Attach(go, row.level + w.levelBonus, 1);
                }

                XiuXian.Combat.RespawnEffect.Play(go.transform.position, XiuXian.Core.UITheme.C("ui.c147"));
                spawned.Add(go);
            }

            XiuXian.Core.AudioSystem.Play("tide_wave");
            XiuXian.UI.UIManager.Instance?.ShowNotification(
                $"第 {w.wave}/{TideTable.Waves.Count} 波：{w.desc}（{total} 只）");
            LogState($"开波 {w.wave}/{TideTable.Waves.Count} {row.name}x{total} hpMul={w.hpMul} atkMul={w.atkMul} boss={w.isBoss}");
        }

        void OnWaveCleared()
        {
            var w = TideTable.Waves[waveIndex];
            spawned.Clear();

            var player = PlayerTransform();
            if (player != null && w.rewardStones > 0)
            {
                var st = player.GetComponent<XiuXian.Character.CharacterStats>();
                if (st != null && st.profile != null)
                {
                    st.profile.spiritStones += w.rewardStones;
                    XiuXian.UI.FloatingTextManager.Spawn(
                        player.position + Vector3.up * 2.6f,
                        $"第 {w.wave} 波击退！灵石 +{w.rewardStones}",
                        XiuXian.Core.UITheme.C("pal.fx_damage"), 22f);
                }
            }
            XiuXian.Core.AudioSystem.Play("tide_clear");

            if (waveIndex + 1 >= TideTable.Waves.Count) { FinishTide(); return; }

            phase = Phase.Gap;
            timer = Mathf.Max(0.5f, Mathf.Max(cfg.waveGap, w.gap));
            LogState($"第 {w.wave} 波清空，{timer:F1} 秒后下一波");
        }

        void OnWaveTimeout()
        {
            Debug.LogWarning("[妖潮] 单波超时，按击退处理");
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("TIDE_Retreat", "妖潮久攻不下，暂且退去……"));
            FinishTide();
        }

        void FinishTide()
        {
            phase = Phase.Rest;
            timer = Mathf.Max(5f, cfg.clearCooldown);
            nightAlphaTarget = 0f;
            ClearRemainingSpawned();

            var player = PlayerTransform();
            if (player != null)
            {
                var st = player.GetComponent<XiuXian.Character.CharacterStats>();
                if (st != null && st.profile != null)
                {
                    st.profile.spiritStones += cfg.rewardStones;
                    GiveRewardItem(player.gameObject, cfg.rewardItem, cfg.rewardItemCount);
                    XiuXian.UI.FloatingTextManager.Spawn(
                        player.position + Vector3.up * 3f,
                        $"妖潮退去！灵石 +{cfg.rewardStones}",
                        XiuXian.Core.UITheme.C("ui.c148"), 26f);
                }
            }

            XiuXian.Core.AudioSystem.Play("achieve");
            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Get("TIDE_Hold", "妖潮退去，你守住了青石村。天边泛白……"));
            LogState($"妖潮结束：{TideTable.Waves.Count} 波全部击退，奖励灵石 {cfg.rewardStones} 物品 {cfg.rewardItem}x{cfg.rewardItemCount}");
        }

        void GiveRewardItem(GameObject player, string itemName, int count)
        {
            if (string.IsNullOrEmpty(itemName) || count <= 0) return;
            var gm = XiuXian.Core.GameManager.Instance;
            var inv = player.GetComponent<XiuXian.Inventory.InventorySystem>();
            if (gm == null || inv == null) return;

            XiuXian.Data.ItemData found = null;
            foreach (var it in gm.itemDatabase)
                if (it != null && it.itemName == itemName) { found = it; break; }
            if (found == null)
            {
                Debug.LogWarning($"[妖潮] 物品库里没有奖励物品「{itemName}」");
                return;
            }
            inv.AddItem(found, count);
        }

        void ClearRemainingSpawned()
        {
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] != null) Destroy(spawned[i]);
            spawned.Clear();
        }

        int RemainingAlive()
        {
            int n = 0;
            for (int i = 0; i < spawned.Count; i++)
            {
                var go = spawned[i];
                if (go == null) continue;
                var st = go.GetComponent<XiuXian.Character.CharacterStats>();
                if (st == null || st.profile == null) continue;
                if (st.profile.currentHealth > 0f) n++;
            }
            return n;
        }

        Transform PlayerTransform()
        {
            var go = GameObject.FindWithTag("Player");
            if (go == null)
            {
                var gm = XiuXian.Core.GameManager.Instance;
                if (gm != null) go = gm.GetPlayer();
            }
            return go != null ? go.transform : null;
        }

        // ================= 夜晚光照 =================

        void CacheSun()
        {
            foreach (var l in FindObjectsOfType<Light>())
            {
                if (l != null && l.type == LightType.Directional)
                {
                    sunLight = l;
                    sunBaseIntensity = l.intensity;
                    sunBaseColor = l.color;
                    break;
                }
            }
        }

        void ApplySunlight()
        {
            if (sunLight == null) return;
            float k = cfg.nightAlpha > 0.001f ? Mathf.Clamp01(nightAlphaCur / cfg.nightAlpha) : 0f;
            sunLight.intensity = Mathf.Lerp(sunBaseIntensity, sunBaseIntensity * 0.35f, k);
            sunLight.color = Color.Lerp(sunBaseColor, XiuXian.Core.UITheme.C("ui.c149"), k);
        }

        // ================= HUD =================

        void BuildHud()
        {
            var go = new GameObject("TideHudCanvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 372;

            dimImage = MakeImage(go.transform, XiuXian.Core.UITheme.C("ui.c150"), "TideNight", true);

            var bannerRoot = new GameObject("TideBanner");
            bannerRoot.transform.SetParent(go.transform, false);
            var brt = bannerRoot.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -132f);
            brt.sizeDelta = new Vector2(620f, 96f);

            bannerBg = bannerRoot.AddComponent<Image>();
            bannerBg.color = XiuXian.Core.UITheme.C("ui.c151");
            bannerBg.raycastTarget = false;

            bannerText = MakeText(bannerRoot.transform, "TideTitle", 26, XiuXian.Core.UITheme.C("ui.c152"), TextAnchor.MiddleCenter);
            var trt = bannerText.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.42f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            subText = MakeText(bannerRoot.transform, "TideSub", 20, XiuXian.Core.UITheme.C("ui.c153"), TextAnchor.MiddleCenter);
            var srt = subText.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.42f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            bannerRoot.SetActive(false);
        }

        Image MakeImage(Transform parent, Color color, string nm, bool fullscreen)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (fullscreen)
            {
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            return img;
        }

        Text MakeText(Transform parent, string nm, int size, Color color, TextAnchor align)
        {
            var go = new GameObject(nm);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        void RefreshHud()
        {
            if (bannerBg == null || bannerText == null) return;
            bool show = phase == Phase.Warn || phase == Phase.Wave || phase == Phase.Gap;
            if (bannerBg.gameObject.activeSelf != show) bannerBg.gameObject.SetActive(show);
            if (!show) return;

            if (phase == Phase.Warn)
            {
                bannerText.text = "妖潮夜袭 · 将至";
                subText.text = $"{Mathf.CeilToInt(Mathf.Max(0f, timer))} 秒后第一波 · 共 {TideTable.Waves.Count} 波（按 {XiuXian.Core.KeyBindings.Label("Tide", "Y")} 提前/再次召来）";
            }
            else if (phase == Phase.Wave)
            {
                var w = TideTable.Waves[Mathf.Clamp(waveIndex, 0, TideTable.Waves.Count - 1)];
                bannerText.text = $"妖潮夜袭 · 第 {w.wave}/{TideTable.Waves.Count} 波";
                subText.text = $"{w.desc} · 剩余 {RemainingAlive()} 只";
            }
            else
            {
                bannerText.text = "妖潮夜袭 · 波次间歇";
                subText.text = $"{Mathf.CeilToInt(Mathf.Max(0f, timer))} 秒后下一波来袭";
            }
            var c = bannerBg.color;
            c.a = show ? 0.62f : 0f;
            bannerBg.color = c;
        }

        // ================= 落盘诊断（一条状态一行，可随时删） =================

        void LogState(string msg)
        {
            Debug.Log("[妖潮] " + msg);
            try
            {
                string p = System.IO.Path.Combine(Application.persistentDataPath, "tide_state.log");
                System.IO.File.AppendAllText(p,
                    $"{System.DateTime.Now:HH:mm:ss} [{phase}] {msg}{System.Environment.NewLine}");
            }
            catch { }
        }
    }
}
