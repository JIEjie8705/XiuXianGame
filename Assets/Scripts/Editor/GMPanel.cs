using UnityEngine;
using UnityEditor;
using XiuXian.Character;
using XiuXian.Data;
using XiuXian.Inventory;
using XiuXian.Cultivation;
using XiuXian.Quest;
using XiuXian.World;

namespace XiuXian.EditorTools
{
    /// <summary>
    /// GM 后台 —— Unity Editor 窗口。
    /// 菜单：修仙游戏 → GM后台。仅在 Play 模式下生效。
    /// 用途：调试角色/物品/任务/Buff/强化/传送/存档。
    /// </summary>
    public class GMPanel : EditorWindow
    {
        Vector2 scroll;
        long expInput = 5000;
        long stoneInput = 10000;
        long goldInput = 10000;
        CultivationRealm realmSel = CultivationRealm.QiRefining;
        int enhanceSel = 0;
        string questSearch = "";

        // 物品发放区
        Vector2 itemScroll;
        string itemSearch = "";
        int itemTypeFilter = 0;   // 0全部 1消耗品 2装备 3材料/其他
        int selectedItemIdx = -1;
        int sendQty = 1;
        int sendEnhance = 0;
        GUIStyle richLabelStyle;

        void EnsureStyles()
        {
            if (richLabelStyle == null)
            {
                richLabelStyle = new GUIStyle(EditorStyles.label);
                richLabelStyle.richText = true;
                richLabelStyle.wordWrap = false;
            }
        }

        [MenuItem("修仙游戏/GM后台")]
        public static void Open()
        {
            var w = GetWindow<GMPanel>("GM后台");
            w.minSize = new Vector2(420f, 560f);
        }

        void OnGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("进入 Play 模式后才能使用 GM 后台。", MessageType.Info);
                return;
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                EditorGUILayout.HelpBox("找不到 Player 对象。", MessageType.Warning);
                return;
            }
            var stats = player.GetComponent<CharacterStats>();
            var inv = player.GetComponent<InventorySystem>();
            var cult = player.GetComponent<CultivationSystem>();
            var buff = player.GetComponent<Buff.BuffSystem>();

            scroll = EditorGUILayout.BeginScrollView(scroll);

            DrawPlayerSection(stats, inv);
            DrawCombatSection(stats, buff);
            DrawInventorySection(inv, stats);
            DrawCultivationSection(stats, cult);
            DrawQuestSection();
            DrawTeleportSection(player);
            DrawNewSystemsSection(player);
            DrawEnhanceSection(inv);
            DrawSaveSection();

            EditorGUILayout.EndScrollView();
        }

        void DrawPlayerSection(CharacterStats stats, InventorySystem inv)
        {
            GUILayout.Label("【角色】", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField("名字", stats.profile.characterName);
                EditorGUILayout.LabelField("境界", stats.profile.GetRealmName() + "　等级 " + stats.profile.level);
                EditorGUILayout.LabelField("气血", $"{stats.profile.currentHealth:F0} / {stats.FinalMaxHealth:F0}");
                EditorGUILayout.LabelField("法力", $"{stats.profile.currentMana:F0} / {stats.FinalMaxMana:F0}");
                EditorGUILayout.LabelField("攻击", stats.FinalAttack.ToString("F0"));
                EditorGUILayout.LabelField("防御", stats.FinalDefense.ToString("F0"));
                EditorGUILayout.LabelField("灵石", stats.profile.spiritStones.ToString());
                EditorGUILayout.LabelField("金币", stats.profile.gold.ToString());

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("满血满蓝"))
                    {
                        stats.HealPercent(1f);
                        stats.RestoreMana(stats.FinalMaxMana);
                    }
                    if (GUILayout.Button("加灵石"))
                    {
                        stats.profile.spiritStones += stoneInput;
                        stats.OnStatsChanged?.Invoke();
                    }
                    if (GUILayout.Button("加金币"))
                    {
                        stats.profile.gold += goldInput;
                        stats.OnStatsChanged?.Invoke();
                    }
                }
                stoneInput = EditorGUILayout.LongField("灵石增量", stoneInput);
                goldInput = EditorGUILayout.LongField("金币增量", goldInput);
            }
        }

        void DrawCombatSection(CharacterStats stats, Buff.BuffSystem buff)
        {
            GUILayout.Label("【Buff / 战斗】", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                if (buff != null)
                {
                    EditorGUILayout.LabelField("激活中 Buff 数", buff.activeBuffs.Count.ToString());
                    foreach (var b in buff.activeBuffs)
                        EditorGUILayout.LabelField("  " + b.name, $"{b.remaining:F0}s");
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("攻+20/300s"))
                    {
                        buff?.AddBuff("GM·强攻", new AttributeBonus { attack = 20f }, 300f);
                    }
                    if (GUILayout.Button("悟+50%/600s"))
                    {
                        buff?.AddBuff("GM·悟道", new AttributeBonus { cultivationSpeed = 0.5f }, 600f);
                    }
                    if (GUILayout.Button("清空 Buff")) buff?.ClearAll();
                }
            }
        }

        void DrawInventorySection(InventorySystem inv, CharacterStats stats)
        {
            GUILayout.Label("【物品 / 装备发放】（从物品库选，不可乱填）", EditorStyles.boldLabel);
            var db = Core.GameManager.Instance != null ? Core.GameManager.Instance.itemDatabase : null;
            if (db == null || db.Count == 0)
            {
                EditorGUILayout.HelpBox("GameManager.itemDatabase 为空", MessageType.Warning);
                return;
            }

            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    itemSearch = EditorGUILayout.TextField("搜索", itemSearch);
                    itemTypeFilter = GUILayout.SelectionGrid(
                        itemTypeFilter, new[] { "全部", "消耗品", "装备", "材料" }, 4, GUILayout.Width(220));
                }

                // 过滤后的列表
                var filtered = new System.Collections.Generic.List<int>();
                for (int i = 0; i < db.Count; i++)
                {
                    var it = db[i];
                    if (it == null) continue;
                    if (!string.IsNullOrEmpty(itemSearch) &&
                        it.itemName.ToLower().Contains(itemSearch.ToLower()) == false) continue;
                    if (!MatchTypeFilter(it, itemTypeFilter)) continue;
                    filtered.Add(i);
                }

                itemScroll = EditorGUILayout.BeginScrollView(itemScroll, GUILayout.Height(160));
                EnsureStyles();
                for (int k = 0; k < filtered.Count; k++)
                {
                    int idx = filtered[k];
                    var it = db[idx];
                    bool sel = idx == selectedItemIdx;
                    string line = BuildItemLine(it);
                    var st = new GUIStyle(richLabelStyle);
                    if (sel)
                    {
                        st.normal.textColor = XiuXian.Core.UITheme.C("ui.c038");
                        st.fontStyle = FontStyle.Bold;
                    }
                    if (GUILayout.Button(line, st, GUILayout.MinHeight(20)))
                        selectedItemIdx = idx;
                }
                if (filtered.Count == 0) EditorGUILayout.LabelField("（无匹配物品）");
                EditorGUILayout.EndScrollView();

                // 选中项详情 + 数量 + 强化
                if (selectedItemIdx >= 0 && selectedItemIdx < db.Count && db[selectedItemIdx] != null)
                {
                    var sel = db[selectedItemIdx];
                    bool isEquip = sel.itemType == ItemType.Equipment && sel.linkedEquipment != null;

                    EditorGUILayout.LabelField("已选", sel.itemName + (isEquip ? "　[" + RarityName(sel.linkedEquipment.rarity) + "]" : ""));
                    sendQty = EditorGUILayout.IntSlider("数量", sendQty, 1, 99);

                    if (isEquip)
                    {
                        sendEnhance = EditorGUILayout.IntSlider("强化等级(额外属性)", sendEnhance, 0, 10);
                        var eq = sel.linkedEquipment;
                        EditorGUILayout.LabelField(
                            $"槽位:{eq.slot.GetName()} 攻{eq.baseBonus.attack:F0} 防{eq.baseBonus.defense:F0} 血{eq.baseBonus.maxHealth:F0}");
                    }

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("发到背包"))
                        {
                            int left = inv.AddItem(sel, Mathf.Max(1, sendQty));
                            Debug.Log($"[GM] 发放 {sel.itemName} x{sendQty}（背包满 {left}）");
                        }
                        if (isEquip && GUILayout.Button("直接穿戴并强化"))
                        {
                            var eq = sel.linkedEquipment;
                            int slotIdx = (int)eq.slot;
                            inv.equippedItems[slotIdx] = eq;
                            inv.SetEnhanceLevel(eq.slot, sendEnhance);
                            inv.RecalculateEquipmentBonus();
                            Debug.Log($"[GM] 穿戴 {eq.equipmentName} +{sendEnhance}");
                        }
                    }
                }
                else
                {
                    EditorGUILayout.LabelField("（从上方列表选一件物品）");
                }
            }
        }

        static bool MatchTypeFilter(ItemData it, int filter)
        {
            switch (filter)
            {
                case 1: return it.itemType == ItemType.Consumable;
                case 2: return it.itemType == ItemType.Equipment;
                case 3: return it.itemType == ItemType.Material || it.itemType == ItemType.CultivationItem || it.itemType == ItemType.QuestItem;
                default: return true;
            }
        }

        static string RarityName(EquipmentRarity r)
        {
            switch (r)
            {
                case EquipmentRarity.Common: return "凡品";
                case EquipmentRarity.Uncommon: return "良品";
                case EquipmentRarity.Rare: return "精品";
                case EquipmentRarity.Epic: return "极品";
                case EquipmentRarity.Legendary: return "仙品";
                case EquipmentRarity.Mythic: return "神品";
                default: return "?";
            }
        }

        static string RarityColorHex(EquipmentRarity r)
        {
            switch (r)
            {
                case EquipmentRarity.Common: return "#FFFFFF";
                case EquipmentRarity.Uncommon: return "#7FE07F";
                case EquipmentRarity.Rare: return "#6FC6FF";
                case EquipmentRarity.Epic: return "#C68CFF";
                case EquipmentRarity.Legendary: return "#FFD24A";
                case EquipmentRarity.Mythic: return "#FF6A6A";
                default: return "#AAAAAA";
            }
        }

        static string BuildItemLine(ItemData it)
        {
            string typeTag;
            string color = "#CCCCCC";
            string extra = "";
            switch (it.itemType)
            {
                case ItemType.Consumable:
                    typeTag = "丹";
                    if (it.consumableType == ConsumableType.HealthPotion) extra = $"回血{it.restoreAmount:F0}";
                    else if (it.consumableType == ConsumableType.ManaPotion) extra = $"回蓝{it.restoreAmount:F0}";
                    else if (it.consumableType == ConsumableType.CultivationPill) extra = $"+{it.cultivationExpGain}修为";
                    else if (it.consumableType == ConsumableType.BreakthroughPill) extra = "突破丹";
                    else if (it.consumableType == ConsumableType.ExperiencePill) extra = $"+{it.cultivationExpGain}经验";
                    break;
                case ItemType.Equipment:
                    typeTag = "装";
                    if (it.linkedEquipment != null)
                    {
                        var eq = it.linkedEquipment;
                        color = RarityColorHex(eq.rarity);
                        extra = $"{eq.slot.GetName()}·{RarityName(eq.rarity)} 攻{eq.baseBonus.attack:F0}";
                    }
                    break;
                case ItemType.Material: typeTag = "材"; extra = it.itemName == "灵石" ? "货币/强化材料" : ""; break;
                case ItemType.QuestItem: typeTag = "任务"; break;
                default: typeTag = "修"; break;
            }
            return $"<color={color}>[{typeTag}] {it.itemName}</color>  <color=#8A8F98>{extra}</color>";
        }

        void DrawCultivationSection(CharacterStats stats, CultivationSystem cult)
        {
            GUILayout.Label("【修为 / 境界】", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                expInput = EditorGUILayout.LongField("经验增量", expInput);
                if (GUILayout.Button("加经验")) stats.GainExperience(expInput);

                realmSel = (CultivationRealm)EditorGUILayout.EnumPopup("境界", realmSel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("直接设为该境界"))
                    {
                        stats.profile.realm = realmSel;
                        stats.profile.stage = RealmStage.Early;
                        stats.profile.level = 1;
                        stats.OnStatsChanged?.Invoke();
                        cult?.OnRealmChanged?.Invoke();
                    }
                    if (GUILayout.Button("加 10000 修为")) cult?.AddCultivationPoints(10000);
                }
                if (GUILayout.Button("强行突破一次")) cult?.TryBreakthrough();
            }
        }

        void DrawQuestSection()
        {
            GUILayout.Label("【任务】", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                questSearch = EditorGUILayout.TextField("过滤 id/标题", questSearch);
                var qs = QuestSystem.Instance;
                if (qs == null) { EditorGUILayout.HelpBox("QuestSystem 未挂载", MessageType.Info); return; }

                // 通过反射拿私有 Quests 数组
                var t = typeof(QuestSystem);
                var field = t.GetField("Quests", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                if (field == null) { EditorGUILayout.HelpBox("找不到任务表", MessageType.Warning); return; }
                var quests = field.GetValue(null) as QuestData[];
                if (quests == null) return;

                foreach (var q in quests)
                {
                    if (!string.IsNullOrEmpty(questSearch) &&
                        !q.questId.ToLower().Contains(questSearch.ToLower()) &&
                        !q.title.Contains(questSearch)) continue;

                    var st = qs.GetStatus(q.questId);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField($"[{q.questId}] {q.title}", GUILayout.Width(260));
                        EditorGUILayout.LabelField(st.ToString(), GUILayout.Width(80));
                        if (GUILayout.Button("接取", GUILayout.Width(50))) qs.Accept(q.questId);
                        if (GUILayout.Button("交付", GUILayout.Width(50)))
                        {
                            // 强行推进：先设为 InProgress 并把进度拉满，再交付
                            ForceQuestReady(qs, q);
                            qs.Deliver(q.questId);
                        }
                    }
                }
            }
        }

        /// <summary>把任务进度直接拉满并设为 Ready（走反射写私有状态）。</summary>
        void ForceQuestReady(QuestSystem qs, QuestData q)
        {
            var t = typeof(QuestSystem);
            var stateField = t.GetField("state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (stateField == null) return;
            var dict = stateField.GetValue(qs) as System.Collections.IDictionary;
            if (dict == null || !dict.Contains(q.questId)) return;
            var rqObj = dict[q.questId];
            var rqType = rqObj.GetType();
            rqType.GetField("status").SetValue(rqObj, QuestStatus.Ready);
            var prog = rqType.GetField("progress").GetValue(rqObj) as int[];
            if (prog != null && q.objectives != null)
                for (int i = 0; i < prog.Length && i < q.objectives.Length; i++)
                    prog[i] = q.objectives[i].requiredCount;
        }

        void DrawTeleportSection(GameObject player)
        {
            GUILayout.Label("【传送】", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("回村(0,1,3)")) player.transform.position = new Vector3(0f, 1f, 3f);
                if (GUILayout.Button("寒潭冰谷")) player.transform.position = new Vector3(2000f, 1f, -15f);
                if (GUILayout.Button("熔岩地穴")) player.transform.position = new Vector3(2000f, 1f, 385f);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("召来妖潮(Y)"))
                {
                    bool ok = XiuXian.Combat.TideSystem.TriggerNow();
                    if (!ok) EditorUtility.DisplayDialog("妖潮", "没有找到 TideSystem（请先进 Play，或妖潮正在进行中）", "OK");
                }
                if (GUILayout.Button("重载妖潮表"))
                {
                    if (XiuXian.Combat.TideSystem.Instance != null) XiuXian.Combat.TideSystem.Instance.ReloadTables();
                    else XiuXian.Core.TideTable.Reload();
                    EditorUtility.DisplayDialog("妖潮表", $"已重载，共 {XiuXian.Core.TideTable.Waves.Count} 波。", "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("清空本波(测试)") && XiuXian.Combat.TideSystem.Instance != null)
                    XiuXian.Combat.TideSystem.Instance.DebugClearWave();
                if (GUILayout.Button("立刻结束妖潮") && XiuXian.Combat.TideSystem.Instance != null)
                    XiuXian.Combat.TideSystem.Instance.DebugFinishTide();
                if (GUILayout.Button("重置为白天") && XiuXian.Combat.TideSystem.Instance != null)
                    XiuXian.Combat.TideSystem.Instance.DebugFinishTide();
            }
        }

        void DrawNewSystemsSection(GameObject player)
        {
            GUILayout.Label("【天候 / 爬塔 / 离线】", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("切晴天"))
                    XiuXian.World.WeatherSystem.Instance?.ForceWeather("W01");
                if (GUILayout.Button("切雷雨"))
                    XiuXian.World.WeatherSystem.Instance?.ForceWeather("W05");
                if (GUILayout.Button("切灵脉"))
                    XiuXian.World.WeatherSystem.Instance?.ForceWeather("W06");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重载天候表"))
                {
                    XiuXian.Core.WeatherTable.Reload();
                    EditorUtility.DisplayDialog("天候表", $"已重载，共 {XiuXian.Core.WeatherTable.All.Count} 种。", "OK");
                }
                if (GUILayout.Button("重载套装表"))
                {
                    XiuXian.Core.SetTable.Reload();
                    EditorUtility.DisplayDialog("套装表", $"已重载，共 {XiuXian.Core.SetTable.All.Count} 条效果。", "OK");
                }
                if (GUILayout.Button("重载技能升级表"))
                {
                    XiuXian.Core.SkillUpgradeTable.Reload();
                    EditorUtility.DisplayDialog("技能升级表", $"已重载，共 {XiuXian.Core.SkillUpgradeTable.All.Count} 级。", "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("开始爬塔(L)"))
                {
                    if (XiuXian.Combat.TowerSystem.Instance != null) XiuXian.Combat.TowerSystem.Instance.Enter();
                    else EditorUtility.DisplayDialog("爬塔", "没有找到 TowerSystem（请先进 Play）", "OK");
                }
                if (GUILayout.Button("清空本层(测试)"))
                    XiuXian.Combat.TowerSystem.Instance?.DebugClearFloor();
                if (GUILayout.Button("撤退"))
                    XiuXian.Combat.TowerSystem.Instance?.Exit("GM 撤退");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重载爬塔表"))
                {
                    XiuXian.Core.AbyssTable.Reload();
                    EditorUtility.DisplayDialog("爬塔表", $"已重载，共 {XiuXian.Core.AbyssTable.All.Count} 层。", "OK");
                }
                if (GUILayout.Button("结算离线3小时"))
                {
                    var st = player != null ? player.GetComponent<XiuXian.Character.CharacterStats>() : null;
                    float h = XiuXian.Core.OfflineGain.DebugSimulate(3f, st);
                    EditorUtility.DisplayDialog("离线收益", h > 0 ? $"已结算 {h:F1} 小时收益" : "未结算（表没读到）", "OK");
                }
                if (GUILayout.Button("重载离线表"))
                {
                    XiuXian.Core.OfflineTable.Reload();
                    EditorUtility.DisplayDialog("离线表", $"每小时修为 {XiuXian.Core.OfflineTable.CultPerHour} / 灵石 {XiuXian.Core.OfflineTable.StonesPerHour}，封顶 {XiuXian.Core.OfflineTable.CapHours}h", "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                var mer = player != null ? player.GetComponent<XiuXian.Cultivation.MeridianSystem>() : null;
                EditorGUILayout.LabelField("经脉", mer != null ? $"{mer.Count}/{XiuXian.Core.MeridianTable.All.Count}" : "无");
                if (GUILayout.Button("打通全部穴位(测试)") && mer != null) mer.UnlockAllForTest();
                if (GUILayout.Button("重载经脉表"))
                {
                    XiuXian.Core.MeridianTable.Reload();
                    EditorUtility.DisplayDialog("经脉表", $"共 {XiuXian.Core.MeridianTable.All.Count} 个穴位", "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("播境界演出(当前境界)"))
                {
                    var st = player != null ? player.GetComponent<XiuXian.Character.CharacterStats>() : null;
                    int realm = st != null && st.profile != null ? (int)st.profile.realm : 0;
                    XiuXian.Cultivation.CultivationFx.PlayRealmBreakthrough(realm, true);
                }
                if (GUILayout.Button("境界+1(看演出)") && player != null)
                {
                    var cult = player.GetComponent<XiuXian.Cultivation.CultivationSystem>();
                    if (cult == null) Debug.LogWarning("[GM] 玩家身上没有 CultivationSystem");
                    else cult.DebugAdvanceRealm();
                }
                if (GUILayout.Button("重载境界演出表"))
                {
                    XiuXian.Core.RealmFxTable.Reload();
                    EditorUtility.DisplayDialog("境界演出表", $"共 {XiuXian.Core.RealmFxTable.All.Count} 档", "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("按键", $"{XiuXian.Core.KeyBindings.All.Count} 条");
                if (GUILayout.Button("检查按键冲突"))
                {
                    var hard = XiuXian.Core.KeyBindings.CheckConflicts(out var shared);
                    string msg = hard.Count == 0 ? "无硬冲突" : "硬冲突：\n" + string.Join("\n", hard);
                    if (shared.Count > 0) msg += "\n\n共用（按上下文触发，允许）：\n" + string.Join("\n", shared);
                    EditorUtility.DisplayDialog("按键冲突检查", msg, "OK");
                }
                if (GUILayout.Button("重载按键表"))
                {
                    XiuXian.Core.KeyBindings.Reload();
                    XiuXian.Core.KeyBindings.Report();
                    EditorUtility.DisplayDialog("按键表", $"共 {XiuXian.Core.KeyBindings.All.Count} 条绑定（详见 Console）", "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("文案", $"{XiuXian.Core.TextTable.All.Count} 条");
                if (GUILayout.Button("重载文案表"))
                {
                    XiuXian.Core.TextTable.Reload();
                    EditorUtility.DisplayDialog("文案表", $"共 {XiuXian.Core.TextTable.All.Count} 条文案", "OK");
                }
                if (GUILayout.Button("切英文文案"))
                {
                    XiuXian.Core.TextTable.SetLanguage(!XiuXian.Core.TextTable.IsEnglish);
                    EditorUtility.DisplayDialog("文案表", $"当前语言：{(XiuXian.Core.TextTable.IsEnglish ? "英文" : "中文")}", "OK");
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("扣Boss血30%(阶段测试)"))
                {
                    var boss = UnityEngine.Object.FindObjectOfType<XiuXian.Combat.BossPhaseController>();
                    if (boss == null)
                        EditorUtility.DisplayDialog("Boss阶段", "场景里没有分阶段 Boss（去爬塔妖王层或副本 Boss）", "OK");
                    else
                    {
                        boss.DebugDamagePercent(30f);
                        EditorUtility.DisplayDialog("Boss阶段", $"已扣 30% 血：{boss.name}（看 boss_state.log）", "OK");
                    }
                }
                if (GUILayout.Button("Boss血扣到1(测濒死)"))
                {
                    var boss = UnityEngine.Object.FindObjectOfType<XiuXian.Combat.BossPhaseController>();
                    if (boss != null) boss.DebugDamagePercent(100f);
                }
            }
        }

        void DrawEnhanceSection(InventorySystem inv)
        {
            GUILayout.Label("【装备强化】", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope("box"))
            {
                var w = inv != null ? inv.GetEquipped(EquipmentSlot.Weapon) : null;
                EditorGUILayout.LabelField("当前武器", w != null ? $"{w.equipmentName} +{inv.GetEnhanceLevel(EquipmentSlot.Weapon)}" : "未装备");
                if (w != null)
                    EditorGUILayout.LabelField("洗练词条", string.IsNullOrEmpty(w.GetPolishText()) ? "（无）" : w.GetPolishText());
                enhanceSel = EditorGUILayout.IntSlider("设置武器强化等级", enhanceSel, 0, 10);
                if (GUILayout.Button("应用强化等级") && inv != null)
                {
                    inv.SetEnhanceLevel(EquipmentSlot.Weapon, enhanceSel);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("洗练武器(测试)"))
                    {
                        string msg = "没有玩家";
                        if (inv != null) inv.PolishEquip(EquipmentSlot.Weapon, out msg);
                        EditorUtility.DisplayDialog("洗练", msg, "OK");
                    }
                    if (GUILayout.Button("重载洗练表"))
                    {
                        XiuXian.Core.PolishTable.Reload();
                        XiuXian.Core.PolishConfigTable.Reload();
                        EditorUtility.DisplayDialog("洗练表",
                            $"词条 {XiuXian.Core.PolishTable.All.Count} 条 / 配置 {XiuXian.Core.PolishConfigTable.All.Count} 档", "OK");
                    }
                }
            }
        }

        void DrawSaveSection()
        {
            GUILayout.Label("【存档 / 配置】", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重载CSV配置"))
                {
                    int n = XiuXian.Core.CsvDataLoader.LoadAll(Core.GameManager.Instance != null ? Core.GameManager.Instance.itemDatabase : null);
                    XiuXian.Core.DropTableRegistry.Reload();
                    EditorUtility.DisplayDialog("CSV重载", $"已重载装备/物品/掉落表，新增 {n} 条。", "OK");
                }
            }

            GUILayout.Label("存档位（自动存档固定写槽位0）：", EditorStyles.miniBoldLabel);
            var gm = Core.GameManager.Instance;
            for (int slot = 0; slot < 3; slot++)
            {
                string info = gm != null ? gm.SlotSummary(slot) : "(未运行)";
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"槽{slot}: {info}", GUILayout.Width(280));
                    using (new EditorGUI.DisabledScope(gm == null))
                    {
                        if (GUILayout.Button("存档", GUILayout.Width(60))) gm.SaveGameToSlot(slot);
                        if (GUILayout.Button("读档", GUILayout.Width(60)))
                        {
                            if (EditorUtility.DisplayDialog($"读档槽{slot}", $"确定读档覆盖当前进度？\n{info}", "读档", "取消"))
                            {
                                if (gm.GetPlayer() != null) UnityEngine.Object.DestroyImmediate(gm.GetPlayer());
                                gm.LoadGameFromSlot(slot);
                            }
                        }
                    }
                }
            }

            EditorGUILayout.HelpBox(
                "装备/物品/掉落表在 Assets/StreamingAssets/ 下，改完点「重载CSV配置」即可。\n" +
                "升级和换图会自动写到槽位0，F5/F9 也对应槽位0。", MessageType.Info);
        }
    }
}
