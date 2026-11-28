using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Character;
using XiuXian.Cultivation;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Quest
{
    /// <summary>
    /// 任务运行时系统 —— 挂在场景独立 GameObject 上。
    /// 任务表代码内置；进度写入独立存档 quest_save.json（不触碰主存档结构）；
    /// UI 在运行时用纯色+文字动态生成，不依赖其它面板。快捷键 J。
    /// </summary>
    public class QuestSystem : MonoBehaviour
    {
        public static QuestSystem Instance { get; private set; }

        // ---------- 内置任务表 ----------
        static readonly QuestData[] Quests =
        {            new QuestData
            {
                questId = "q_main_1",
                title = "初入修真",
                description = "长老见你根骨尚可，命你先击败山中妖兽，证明实力。",
                questType = QuestType.Main,
                prerequisiteId = null,
                autoAccept = true,
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "妖兽", requiredCount = 3 },
                },
                reward = new QuestReward { gold = 500, spiritStones = 100, exp = 120 },
            },
            new QuestData
            {
                questId = "q_main_2",
                title = "立足炼气",
                description = "积累修为，突破至炼气期，正式踏入修行之门。",
                questType = QuestType.Main,
                prerequisiteId = "q_main_1",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.ReachRealm, targetRealm = CultivationRealm.QiRefining, requiredCount = 1 },
                },
                reward = new QuestReward { gold = 1000, spiritStones = 300, exp = 300 },
            },
            new QuestData
            {
                questId = "q_side_herb",
                title = "采集丹药",
                description = "药童急需回血丹救急，从背包上交给他。",
                questType = QuestType.Side,
                prerequisiteId = null,
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.CollectItem, targetName = "回血丹", requiredCount = 3 },
                },
                reward = new QuestReward { gold = 300, spiritStones = 50 },
            },
            new QuestData
            {
                questId = "q_main_3",
                title = "小有所成",
                description = "修行先至 5 级，再击败妖兽证明道心稳固。",
                questType = QuestType.Main,
                prerequisiteId = "q_main_2",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.ReachLevel, requiredCount = 5 },
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "妖兽", requiredCount = 5 },
                },
                reward = new QuestReward { gold = 2000, spiritStones = 800, exp = 800 },
            },
            // ---------- 野外历练线（云游长老处接取/交付，Q 键交互） ----------
            new QuestData
            {
                questId = "q_side_wolf",
                title = "妖狼作乱",
                description = "村西幽暗森林妖狼成群，伤了不少樵夫。长老命你前往清剿。",
                questType = QuestType.Side,
                prerequisiteId = "q_main_1",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "妖狼", requiredCount = 6 },
                },
                reward = new QuestReward { gold = 1500, spiritStones = 300, exp = 400 },
            },
            new QuestData
            {
                questId = "q_side_golem",
                title = "矿道异变",
                description = "村东赤炎矿洞的矿石傀儡突然暴起伤人，疑有异宝出世，需探个究竟。",
                questType = QuestType.Side,
                prerequisiteId = "q_main_2",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "岩傀", requiredCount = 5 },
                },
                reward = new QuestReward { gold = 3000, spiritStones = 600, exp = 700, itemName = "聚灵丹", itemCount = 2 },
            },
            new QuestData
            {
                questId = "q_main_4",
                title = "名动一方",
                description = "历练既久，当有姓名。修行至 10 级，再镇压矿洞岩傀八尊，长老赠你护身法宝。",
                questType = QuestType.Main,
                prerequisiteId = "q_main_3",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.ReachLevel, requiredCount = 10 },
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "岩傀", requiredCount = 8 },
                },
                reward = new QuestReward { gold = 8000, spiritStones = 1500, exp = 2000, itemName = "青铜盔", itemCount = 1 },
            },
            // ---------- 寒潭冰谷线（冰原长老处接取/交付） ----------
            new QuestData
            {
                questId = "q_side_ice_wolf",
                title = "寒潭妖患",
                description = "寒潭冰谷冰魄狼成群，冻毙了采药人。冰原长老命你前往清剿六只，镇一镇妖氛。",
                questType = QuestType.Side,
                prerequisiteId = "q_main_2",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "冰魄狼", requiredCount = 6 },
                },
                reward = new QuestReward { gold = 1500, spiritStones = 400, exp = 500, itemName = "聚灵丹", itemCount = 2 },
            },
            new QuestData
            {
                questId = "q_boss_ice",
                title = "冰熊之王",
                description = "冰魄狼背后是一头冰熊王，盘踞冰谷深处，浑身坚冰如甲。斩杀它，寒潭才算太平。",
                questType = QuestType.Main,
                prerequisiteId = "q_side_ice_wolf",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "冰熊王", requiredCount = 1 },
                },
                reward = new QuestReward { gold = 3000, spiritStones = 1000, exp = 1200, itemName = "青锋剑", itemCount = 1 },
            },
            // ---------- 熔岩地穴线（火地使者处接取/交付） ----------
            new QuestData
            {
                questId = "q_side_lava_fire",
                title = "地穴火患",
                description = "熔岩地穴炎魔乱窜，烧了矿道。火地使者请你剿灭六只，莫让火势蔓延到村里。",
                questType = QuestType.Side,
                prerequisiteId = "q_main_3",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "炎魔", requiredCount = 6 },
                },
                reward = new QuestReward { gold = 2500, spiritStones = 600, exp = 900, itemName = "悟道丹", itemCount = 1 },
            },
            new QuestData
            {
                questId = "q_boss_lava",
                title = "熔岩魔君",
                description = "地穴深处熔岩魔君苏醒，足下焦土十里。除掉它，火患才算根除。",
                questType = QuestType.Main,
                prerequisiteId = "q_side_lava_fire",
                objectives = new[]
                {
                    new QuestObjective { type = ObjectiveType.KillMonster, targetName = "熔岩魔君", requiredCount = 1 },
                },
                reward = new QuestReward { gold = 5000, spiritStones = 1500, exp = 2000, itemName = "灵玉坠", itemCount = 1 },
            },
        };

        // CSV 外部任务（StreamingAssets/任务表_Quests.csv）
        public static readonly List<QuestData> CsvQuests = new List<QuestData>();
        public static IEnumerable<QuestData> AllQuests
        {
            get { foreach (var q in Quests) yield return q; foreach (var q in CsvQuests) yield return q; }
        }

        class RuntimeQuest
        {
            public QuestData data;
            public QuestStatus status = QuestStatus.NotAccepted;
            public int[] progress;
        }

        readonly Dictionary<string, RuntimeQuest> state = new Dictionary<string, RuntimeQuest>();
        CharacterStats stats;
        InventorySystem inventory;
        CultivationSystem cultivation;

        // ---------- UI ----------
        Font uiFont;
        GameObject panel;
        Transform panelContent;
        Text trackerText;
        GameObject trackerBg;          // 追踪条半透明衬底
        Image trackerBgImage;
        Text detailText;
        Button deliverButton;
        Text deliverLabel;
        string selectedId;
        readonly List<GameObject> panelRows = new List<GameObject>();

        static readonly Color PanelBg = XiuXian.Core.UITheme.C("pal.panel_bg");
        static readonly Color RowBg = XiuXian.Core.UITheme.C("pal.row_bg");
        static readonly Color RowSel = XiuXian.Core.UITheme.C("ui.c198");
        static readonly Color Gold = XiuXian.Core.UITheme.C("pal.gold");
        static readonly Color TextMain = XiuXian.Core.UITheme.C("pal.text_main");
        static readonly Color CReady = XiuXian.Core.UITheme.C("ui.c041");
        static readonly Color CDone = XiuXian.Core.UITheme.C("pal.text_dim");
        static readonly Color CProgress = XiuXian.Core.UITheme.C("pal.gold_light");
        static readonly Color CLocked = XiuXian.Core.UITheme.C("ui.c199");

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Start()
        {
            // 先加载 CSV 任务，再初始化 state
            XiuXian.Core.CsvDataLoader.LoadQuests();

            foreach (var q in AllQuests)
                state[q.questId] = new RuntimeQuest
                {
                    data = q,
                    status = QuestStatus.NotAccepted,
                    progress = new int[q.objectives != null ? q.objectives.Length : 0],
                };

            BindPlayer();
            Load();

            QuestBridge.MonsterKilledByPlayer += OnMonsterKilled;
            if (cultivation != null)
            {
                cultivation.OnRealmChanged += OnRecompute;
                cultivation.OnStageChanged += OnRecompute;
            }
            if (inventory != null) inventory.OnInventoryChanged += OnRecompute;

            ApplyAutoAccept();
            RecomputeDerived();
            AdvanceStatuses();
            Save();
            BuildUI();
            RefreshUI();
        }

        void OnDestroy()
        {
            QuestBridge.MonsterKilledByPlayer -= OnMonsterKilled;
            if (cultivation != null)
            {
                cultivation.OnRealmChanged -= OnRecompute;
                cultivation.OnStageChanged -= OnRecompute;
            }
            if (inventory != null) inventory.OnInventoryChanged -= OnRecompute;
            if (Instance == this) Instance = null;
        }

        /// <summary>读档重建玩家后旧引用失效（Unity 假 null），惰性重新绑定。</summary>
        void EnsurePlayer()
        {
            if (stats != null && inventory != null) return;
            BindPlayer();
            if (cultivation != null)
            {
                cultivation.OnRealmChanged -= OnRecompute;
                cultivation.OnRealmChanged += OnRecompute;
                cultivation.OnStageChanged -= OnRecompute;
                cultivation.OnStageChanged += OnRecompute;
            }
            if (inventory != null)
            {
                inventory.OnInventoryChanged -= OnRecompute;
                inventory.OnInventoryChanged += OnRecompute;
            }
        }

        /// <summary>外部事件（升级等）驱动的公开刷新入口。</summary>
        public void Refresh() { EnsurePlayer(); OnRecompute(); }

        /// <summary>任务面板是否打开（供相机判断滚轮归属）。</summary>
        public bool IsPanelOpen => panel != null && panel.activeSelf;

        // ---------- NPC 对话查询接口 ----------
        public QuestStatus GetStatus(string questId) =>
            state.TryGetValue(questId, out var rq) ? rq.status : QuestStatus.NotAccepted;

        public bool IsPrerequisiteDone(string questId) =>
            state.TryGetValue(questId, out var rq) && PrereqDone(rq.data);

        public string GetTitle(string questId) =>
            state.TryGetValue(questId, out var rq) ? rq.data.title : questId;

        float pollTimer;

        void Update()
        {
            if (XiuXian.Core.KeyBindings.Down("PanelQuest") && panel != null)
            {
                panel.SetActive(!panel.activeSelf);
                RefreshUI();
            }

            // 低频轮询：等级/境界/持有这类派生进度靠玩家数据实时判定，
            // 同时兜底快速读档后玩家引用失效的情况
            pollTimer += Time.deltaTime;
            if (pollTimer >= 0.5f)
            {
                pollTimer = 0f;
                EnsurePlayer();
                int readyBefore = CountReady();
                OnRecompute();
                // 「可交付」是状态跃迁且只在交付时检查前置，这里补一次自动接取，
                // 否则交付完任务后链式下一环永远停在未接取。
                ApplyAutoAccept();
                if (CountReady() > readyBefore)
                    XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("QUEST_Deliver", "有任务可交付（按 {0} 查看）", XiuXian.Core.KeyBindings.Label("PanelQuest", "J")));
            }
        }

        int CountReady()
        {
            int n = 0;
            foreach (var rq in state.Values)
                if (rq.status == QuestStatus.Ready) n++;
            return n;
        }

        void BindPlayer()
        {
            var po = GameObject.FindGameObjectWithTag("Player");
            if (po != null)
            {
                stats = po.GetComponent<CharacterStats>();
                inventory = po.GetComponent<InventorySystem>();
                cultivation = po.GetComponent<CultivationSystem>();
            }
        }

        // ================= 进度与状态机 =================
        void OnMonsterKilled(string monsterName)
        {
            bool changed = false;
            foreach (var rq in state.Values)
            {
                if (rq.status != QuestStatus.InProgress || rq.data.objectives == null) continue;
                for (int i = 0; i < rq.data.objectives.Length; i++)
                {
                    var o = rq.data.objectives[i];
                    if (o.type == ObjectiveType.KillMonster && o.targetName == monsterName)
                    {
                        rq.progress[i] = Mathf.Min(rq.progress[i] + 1, o.requiredCount);
                        changed = true;
                    }
                }
            }
            if (changed)
            {
                AdvanceStatuses();
                Save();
                RefreshUI();
                XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("QUEST_Progress", "任务进度更新（按 {0} 查看）", XiuXian.Core.KeyBindings.Label("PanelQuest", "J")));
            }
        }

        /// <summary>派生型目标（境界/等级/持有）按玩家当前数据实时计算。</summary>
        void RecomputeDerived()
        {
            if (stats == null) return;
            foreach (var rq in state.Values)
            {
                if (rq.status != QuestStatus.InProgress || rq.data.objectives == null) continue;
                for (int i = 0; i < rq.data.objectives.Length; i++)
                {
                    var o = rq.data.objectives[i];
                    switch (o.type)
                    {
                        case ObjectiveType.ReachRealm:
                            rq.progress[i] = (int)stats.profile.realm >= (int)o.targetRealm ? 1 : 0;
                            break;
                        case ObjectiveType.ReachLevel:
                            rq.progress[i] = Mathf.Min(stats.profile.level, o.requiredCount);
                            break;
                        case ObjectiveType.CollectItem:
                            var it = FindItem(o.targetName);
                            rq.progress[i] = (inventory != null && it != null) ? inventory.CountItem(it) : 0;
                            break;
                    }
                }
            }
        }

        void AdvanceStatuses()
        {
            bool changed = false;
            foreach (var rq in state.Values)
                if (rq.status == QuestStatus.InProgress && AllComplete(rq)) { rq.status = QuestStatus.Ready; changed = true; }
            if (changed) Save();
        }

        /// <summary>事件驱动的完整刷新：派生进度 + 状态机 + UI。</summary>
        void OnRecompute()
        {
            RecomputeDerived();
            AdvanceStatuses();
            RefreshUI();
        }

        bool AllComplete(RuntimeQuest rq)
        {
            if (rq.data.objectives == null || rq.data.objectives.Length == 0) return true;
            for (int i = 0; i < rq.data.objectives.Length; i++)
                if (rq.progress[i] < rq.data.objectives[i].requiredCount) return false;
            return true;
        }

        void ApplyAutoAccept()
        {
            foreach (var rq in state.Values)
                if (rq.data.autoAccept && rq.status == QuestStatus.NotAccepted)
                    rq.status = QuestStatus.InProgress;
        }

        bool PrereqDone(QuestData d) =>
            string.IsNullOrEmpty(d.prerequisiteId) ||
            (state.TryGetValue(d.prerequisiteId, out var pre) && pre.status == QuestStatus.Done);

        // ================= 交互 API =================
        public void Accept(string questId)
        {
            if (!state.TryGetValue(questId, out var rq)) return;
            if (rq.status != QuestStatus.NotAccepted || !PrereqDone(rq.data)) return;
            rq.status = QuestStatus.InProgress;
            RecomputeDerived();
            AdvanceStatuses();
            Save();
            RefreshUI();
        }

        public void Deliver(string questId)
        {
            if (!state.TryGetValue(questId, out var rq)) return;
            if (rq.status != QuestStatus.Ready) return;

            // 上交类目标先扣物品
            if (inventory != null && rq.data.objectives != null)
                foreach (var o in rq.data.objectives)
                    if (o.type == ObjectiveType.CollectItem)
                    {
                        var it = FindItem(o.targetName);
                        if (it != null) inventory.RemoveItem(it, o.requiredCount);
                    }

            var rw = rq.data.reward;
            if (rw != null && stats != null)
            {
                stats.profile.gold += rw.gold;
                stats.profile.spiritStones += rw.spiritStones;
                if (rw.exp > 0) stats.GainExperience(rw.exp);
                if (!string.IsNullOrEmpty(rw.itemName) && rw.itemCount > 0)
                {
                    var gift = FindItem(rw.itemName);
                    if (gift != null) inventory?.AddItem(gift, rw.itemCount);
                }
                stats.OnStatsChanged?.Invoke();
            }

            rq.status = QuestStatus.Done;

            // 交任务给缘签/灵玉（数量与每日上限在 抽奖产出_GachaIncome.csv）
            XiuXian.Gacha.GachaIncome.Award("quest_done", questId);

            XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("QUEST_Done", "任务完成：{0}　奖励 {1}", rq.data.title, rw != null ? rw.Describe() : "无"));
            foreach (var rq2 in state.Values)
                if (rq2.data.prerequisiteId == questId && rq2.status == QuestStatus.NotAccepted)
                    XiuXian.UI.UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("QUEST_New", "解锁新任务：{0}", rq2.data.title));

            RecomputeDerived();
            AdvanceStatuses();
            Save();
            RefreshUI();
        }

        ItemData FindItem(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return null;
            var gm = Core.GameManager.Instance;
            if (gm != null && gm.itemDatabase != null)
                foreach (var it in gm.itemDatabase)
                    if (it != null && it.itemName == itemName) return it;
            return null;
        }

        // ================= 存档（独立文件）=================
        [System.Serializable]
        class QuestSaveEntry { public string questId; public int status; public int[] progress; }
        [System.Serializable]
        class QuestSaveData { public int version = 1; public List<QuestSaveEntry> quests = new List<QuestSaveEntry>(); }

        string SavePath => XiuXian.Core.SaveSlots.PathFor("quest_save.json");

        void Save()
        {
            try
            {
                var data = new QuestSaveData();
                foreach (var rq in state.Values)
                    data.quests.Add(new QuestSaveEntry
                    {
                        questId = rq.data.questId,
                        status = (int)rq.status,
                        progress = (int[])rq.progress.Clone(),
                    });
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            }
            catch (System.Exception e) { Debug.LogWarning("[任务] 存档失败: " + e.Message); }
        }

        void Load()
        {
            try
            {
                if (!File.Exists(SavePath)) return;
                var data = JsonUtility.FromJson<QuestSaveData>(File.ReadAllText(SavePath));
                if (data == null || data.quests == null) return;
                foreach (var e in data.quests)
                {
                    if (!state.TryGetValue(e.questId, out var rq)) continue;
                    rq.status = (QuestStatus)e.status;
                    if (e.progress != null && e.progress.Length == rq.progress.Length)
                        rq.progress = (int[])e.progress.Clone();
                }
                Debug.Log("[任务] 已读取任务存档");
            }
            catch (System.Exception ex) { Debug.LogWarning("[任务] 读档失败: " + ex.Message); }
        }

        // ================= UI（纯色 + 文字，简洁风）=================
        Text MakeText(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }

        GameObject MakeButton(Transform parent, string name, string label,
            Vector2 anchor, Vector2 size, Vector2 pos, System.Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            img.color = RowBg;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            c.highlightedColor = XiuXian.Core.UITheme.C("pal.btn_highlight_strong");
            c.pressedColor = XiuXian.Core.UITheme.C("pal.btn_highlight");
            b.colors = c;
            var t = MakeText(go.transform, "Label", label, 15, TextMain);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return go;
        }

        void BuildUI()
        {
            // 必须挂到屏幕画布：怪物头顶血条/飘字会运行时创建 WorldSpace Canvas，
            // FindObjectOfType<Canvas> 可能抓到那种小画布，面板就会"开了但看不见"。
            Canvas canvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
            {
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) { canvas = c; break; }
            }
            if (canvas == null) canvas = FindObjectOfType<Canvas>();
            if (canvas == null) return;
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            panel = new GameObject("QuestPanel", typeof(RectTransform));
            panel.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(820f, 560f);
            panel.AddComponent<Image>().color = PanelBg;

            var title = MakeText(panel.transform, "Title", "任务日志（J 开关）", 22, Gold);
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -42f);
            trt.offsetMax = new Vector2(0f, -8f);

            MakeButton(panel.transform, "Close", "关闭", new Vector2(1f, 1f), new Vector2(84f, 34f),
                new Vector2(-14f, -14f), () => panel.SetActive(false));

            var listGO = new GameObject("List", typeof(RectTransform));
            listGO.transform.SetParent(panel.transform, false);
            var lr = (RectTransform)listGO.transform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(0.42f, 1f);
            lr.offsetMin = new Vector2(16f, 16f);
            lr.offsetMax = new Vector2(0f, -52f);
            panelContent = listGO.transform;

            var detailGO = new GameObject("Detail", typeof(RectTransform));
            detailGO.transform.SetParent(panel.transform, false);
            var dr = (RectTransform)detailGO.transform;
            dr.anchorMin = new Vector2(0.42f, 0f);
            dr.anchorMax = new Vector2(1f, 1f);
            dr.offsetMin = new Vector2(0f, 16f);
            dr.offsetMax = new Vector2(-16f, -52f);
            detailGO.AddComponent<Image>().color = RowBg;

            detailText = MakeText(detailGO.transform, "DetailText", "选择左侧任务查看详情", 15, TextMain);
            var dtr = detailText.rectTransform;
            dtr.anchorMin = new Vector2(0f, 0.28f);
            dtr.anchorMax = new Vector2(1f, 1f);
            dtr.offsetMin = new Vector2(18f, 0f);
            dtr.offsetMax = new Vector2(-18f, -14f);
            detailText.alignment = TextAnchor.UpperLeft;

            var deliverGO = MakeButton(detailGO.transform, "Deliver", "接取 / 交付",
                new Vector2(0.5f, 0f), new Vector2(180f, 40f), new Vector2(0f, 16f), null);
            deliverButton = deliverGO.GetComponent<Button>();
            deliverLabel = deliverGO.GetComponentInChildren<Text>();
            deliverButton.onClick.AddListener(() =>
            {
                if (string.IsNullOrEmpty(selectedId) || !state.TryGetValue(selectedId, out var rq)) return;
                if (rq.status == QuestStatus.NotAccepted && PrereqDone(rq.data)) Accept(selectedId);
                else if (rq.status == QuestStatus.Ready) Deliver(selectedId);
            });

            trackerText = MakeText(canvas.transform, "QuestTracker", "", 15, TextMain);
            var trkr = trackerText.rectTransform;
            trkr.anchorMin = trkr.anchorMax = new Vector2(0f, 1f);
            trkr.pivot = new Vector2(0f, 1f);
            trkr.anchoredPosition = new Vector2(16f, -140f);
            trkr.sizeDelta = new Vector2(360f, 300f);
            trackerText.alignment = TextAnchor.UpperLeft;

            // 追踪条背景衬底：贴屏幕左上角，半透明深底保证文字在场景上可读
            var bgGO = new GameObject("QuestTrackerBg", typeof(RectTransform));
            bgGO.transform.SetParent(canvas.transform, false);
            bgGO.transform.SetAsFirstSibling();
            var brt = (RectTransform)bgGO.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0f, 1f);
            brt.anchoredPosition = new Vector2(8f, -134f);
            brt.sizeDelta = new Vector2(376f, 40f);
            var bimg = bgGO.AddComponent<Image>();
            bimg.color = XiuXian.Core.UITheme.C("ui.c037");
            bimg.raycastTarget = false;
            trackerBg = bgGO;
            trackerBgImage = bimg;

            panel.SetActive(false);
            BuildList();
        }

        void BuildList()
        {
            for (int i = panelRows.Count - 1; i >= 0; i--)
                if (panelRows[i] != null) Destroy(panelRows[i]);
            panelRows.Clear();

            foreach (var q in AllQuests)
            {
                var rowGO = new GameObject("Row_" + q.questId, typeof(RectTransform));
                rowGO.transform.SetParent(panelContent, false);
                var rt = (RectTransform)rowGO.transform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(0f, 44f);
                rt.anchoredPosition = new Vector2(0f, -48f * panelRows.Count);
                var img = rowGO.AddComponent<Image>();
                img.color = RowBg;

                var lbl = MakeText(rowGO.transform, "Label", q.title, 16, TextMain);
                var lrt = lbl.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(12f, 0f);
                lrt.offsetMax = new Vector2(-12f, 0f);
                lbl.alignment = TextAnchor.MiddleLeft;

                string id = q.questId;
                var btn = rowGO.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() => { selectedId = id; RefreshUI(); });

                panelRows.Add(rowGO);
            }
        }

        Color StatusColor(RuntimeQuest rq)
        {
            switch (rq.status)
            {
                case QuestStatus.NotAccepted: return PrereqDone(rq.data) ? CProgress : CLocked;
                case QuestStatus.InProgress: return CProgress;
                case QuestStatus.Ready: return CReady;
                case QuestStatus.Done: return CDone;
            }
            return TextMain;
        }

        void RefreshUI()
        {
            if (panel == null) return;

            foreach (var rowGO in panelRows)
            {
                if (rowGO == null) continue;
                string id = rowGO.name.Substring(4);
                if (!state.TryGetValue(id, out var rq)) continue;
                var lbl = rowGO.GetComponentInChildren<Text>();
                if (lbl != null)
                {
                    lbl.color = StatusColor(rq);
                    string mark = rq.status == QuestStatus.Ready ? "（可交付）" :
                                  rq.status == QuestStatus.Done ? "（已完成）" :
                                  rq.status == QuestStatus.NotAccepted && !PrereqDone(rq.data) ? "（未解锁）" : "";
                    lbl.text = rq.data.title + mark;
                }
                var img = rowGO.GetComponent<Image>();
                if (img != null) img.color = id == selectedId ? RowSel : RowBg;
            }

            if (detailText != null && !string.IsNullOrEmpty(selectedId) && state.TryGetValue(selectedId, out var sel))
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("<b>" + sel.data.title + "</b>　" + (sel.data.questType == QuestType.Main ? "主线" : "支线"));
                sb.AppendLine();
                sb.AppendLine(sel.data.description);
                sb.AppendLine();
                sb.AppendLine("【目标】");
                if (sel.data.objectives != null)
                    for (int i = 0; i < sel.data.objectives.Length; i++)
                        sb.AppendLine(" · " + sel.data.objectives[i].Describe(sel.progress[i]));
                if (sel.data.reward != null)
                {
                    sb.AppendLine();
                    sb.AppendLine("【奖励】" + sel.data.reward.Describe());
                }
                detailText.text = sb.ToString();

                if (deliverButton != null)
                {
                    deliverButton.interactable =
                        (sel.status == QuestStatus.NotAccepted && PrereqDone(sel.data)) ||
                        sel.status == QuestStatus.Ready;
                    if (deliverLabel != null)
                        deliverLabel.text = sel.status == QuestStatus.NotAccepted ? "接取任务" :
                                            sel.status == QuestStatus.Ready ? "交付领奖" :
                                            sel.status == QuestStatus.Done ? "已完成" : "进行中";
                }
            }

            if (trackerText != null)
            {
                string tracker = BuildTracker();
                trackerText.text = tracker;
                // 衬底高度随内容行数自适应；面板打开时也显示追踪条
                if (trackerBg != null)
                {
                    bool showTracker = !string.IsNullOrEmpty(tracker);
                    trackerBg.SetActive(showTracker);
                    trackerText.gameObject.SetActive(showTracker);
                    int lines = 1;
                    if (!string.IsNullOrEmpty(tracker))
                        for (int i = 0; i < tracker.Length; i++) if (tracker[i] == '\n') lines++;
                    float h = Mathf.Max(34f, lines * 22f + 12f);
                    var brt = (RectTransform)trackerBg.transform;
                    brt.sizeDelta = new Vector2(376f, h);
                }
            }
        }

        string BuildTracker()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<color=#FFDF9A>—— 任务 ——</color>\n");
            int shown = 0;
            foreach (var q in AllQuests)
            {
                // state 尚未初始化完成时（Start 之前被 UI 触发）安全跳过，避免 KeyNotFoundException
                if (!state.TryGetValue(q.questId, out var rq) || rq == null) continue;
                if (rq.status != QuestStatus.InProgress && rq.status != QuestStatus.Ready) continue;
                string obj = rq.data.objectives != null && rq.data.objectives.Length > 0
                    ? rq.data.objectives[0].Describe(rq.progress[0]) : "";
                string tag = rq.data.questType == QuestType.Main
                    ? "<color=#FFD24A>[主线]</color> " : "<color=#8FD9FF>[支线]</color> ";
                string done = rq.status == QuestStatus.Ready ? " <color=#7FE57F>(可交付)</color>" : "";
                sb.Append(tag + q.title + "：" + obj + done + "\n");
                if (++shown >= 6) break;
            }
            if (shown == 0) sb.Append("<color=#8A8F98>暂无进行中任务</color>");
            return sb.ToString();
        }
    }
}
