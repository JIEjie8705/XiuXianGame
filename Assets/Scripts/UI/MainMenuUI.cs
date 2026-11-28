using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using XiuXian.Core;

namespace XiuXian.UI
{
    /// <summary>
    /// 主菜单：新游戏 / 继续修行 / 设置 / 退出。全部运行时生成，场景里只需要挂这个脚本。
    /// 存档位三选一，选档面板也在运行时生成。
    /// 场景由 Assets/Editor/MainMenuSceneBuilder.cs 生成。
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        public string gameSceneName = "MainScene";

        const string FreshStartKey = "XiuXian_FreshStart";
        const string NewNameKey = "XiuXian_NewCharName";

        Text saveInfoText;   // 主界面底部存档概览（选档后可刷新）
        GameObject confirmRoot;
        GameObject slotRoot;
        GameObject nameRoot;
        InputField nameInput;

        void Awake()
        {
            EnsureCamera();
            EnsureEventSystem();
            Build();
            // 主菜单氛围乐（切到游戏场景后 GameManager 会换成野外曲）
            AudioSystem.PlayBgm("bgm_menu");
        }

        void Update()
        {
            if (!XiuXian.Core.KeyBindings.Down("Close")) return;
            if (confirmRoot != null) { CloseConfirm(); return; }
            if (slotRoot != null) CloseSlotPanel();
        }

        // ================= UI =================

        void Build()
        {
            var canvas = EnsureCanvas();

            var bg = NewImage(canvas.transform, "BG", XiuXian.Core.UITheme.C("pal.bg_deep"));
            Fill(bg.rectTransform);

            // 顶部装饰光带
            var glow = NewImage(canvas.transform, "Glow", XiuXian.Core.UITheme.C("ui.c060"));
            var grt = glow.rectTransform;
            grt.anchorMin = new Vector2(0f, 1f); grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.sizeDelta = new Vector2(0f, 220f);
            grt.anchoredPosition = Vector2.zero;

            // 标题
            var title = MakeText(canvas.transform, "Title", "修 仙 纪", 72, XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            var trt = title.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.sizeDelta = new Vector2(900f, 120f);
            trt.anchoredPosition = new Vector2(0f, -110f);

            var shadow = MakeText(canvas.transform, "TitleGlow", "修 仙 纪", 74, XiuXian.Core.UITheme.C("ui.c058"), TextAnchor.MiddleCenter);
            var srt = shadow.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.sizeDelta = new Vector2(900f, 120f);
            srt.anchoredPosition = new Vector2(2f, -108f);
            shadow.transform.SetAsFirstSibling();

            var subtitle = MakeText(canvas.transform, "Subtitle", "金木水火土 · 五行相克 · 斩妖问道", 22, XiuXian.Core.UITheme.C("ui.c017"), TextAnchor.MiddleCenter);
            var subrt = subtitle.rectTransform;
            subrt.anchorMin = subrt.anchorMax = new Vector2(0.5f, 1f);
            subrt.pivot = new Vector2(0.5f, 1f);
            subrt.sizeDelta = new Vector2(900f, 40f);
            subrt.anchoredPosition = new Vector2(0f, -228f);

            // 按钮区
            float startY = -330f;

            MakeButton(canvas.transform, "Continue", "继 续 修 行", startY, 340f, 56f, () => ShowSlotPanel(false));
            startY -= 78f;

            MakeButton(canvas.transform, "NewGame", "开 始 新 游 戏", startY, 340f, 56f, () => ShowSlotPanel(true));
            startY -= 78f;

            MakeButton(canvas.transform, "Settings", "设  置", startY, 340f, 56f, SettingsPanel.Show);
            startY -= 78f;

            MakeButton(canvas.transform, "Quit", "退  出", startY, 340f, 56f, QuitGame);

            // 存档概览：三个槽一句话交代清楚
            string info = SlotOverview();
            saveInfoText = MakeText(canvas.transform, "SaveInfo", info, 18, XiuXian.Core.UITheme.C("ui.c057"), TextAnchor.MiddleCenter);
            var sirt = saveInfoText.rectTransform;
            sirt.anchorMin = sirt.anchorMax = new Vector2(0.5f, 0f);
            sirt.pivot = new Vector2(0.5f, 0f);
            sirt.sizeDelta = new Vector2(1000f, 36f);
            sirt.anchoredPosition = new Vector2(0f, 96f);

            // 版本号
            var ver = MakeText(canvas.transform, "Version", $"v0.9  ·  {Screen.width}×{Screen.height}", 14, XiuXian.Core.UITheme.C("ui.c061"), TextAnchor.MiddleRight);
            var vrt = ver.rectTransform;
            vrt.anchorMin = vrt.anchorMax = new Vector2(1f, 0f);
            vrt.pivot = new Vector2(1f, 0f);
            vrt.sizeDelta = new Vector2(400f, 30f);
            vrt.anchoredPosition = new Vector2(-16f, 10f);

            // 游戏标题画一条五行色条
            var colors = new Color[]
            {
                XiuXian.Core.UITheme.C("ui.c035"), XiuXian.Core.UITheme.C("pal.fx_green"),
                XiuXian.Core.UITheme.C("pal.fx_blue"), XiuXian.Core.UITheme.C("ui.c020"), XiuXian.Core.UITheme.C("ui.c036")
            };
            for (int i = 0; i < 5; i++)
            {
                var seg = NewImage(canvas.transform, "Elem_" + i, new Color(colors[i].r, colors[i].g, colors[i].b, 0.75f));
                var srt2 = seg.rectTransform;
                srt2.anchorMin = srt2.anchorMax = new Vector2(0.5f, 1f);
                srt2.pivot = new Vector2(0.5f, 1f);
                srt2.sizeDelta = new Vector2(64f, 4f);
                srt2.anchoredPosition = new Vector2(-136f + i * 68f, -282f);
            }
        }

        // ================= 选档面板 =================

        /// <summary>选档面板：forNew=true 是给"开始新游戏"选槽，false 是"继续修行"选槽</summary>
        void ShowSlotPanel(bool forNew)
        {
            if (slotRoot != null) { Destroy(slotRoot); slotRoot = null; }
            if (confirmRoot != null) { Destroy(confirmRoot); confirmRoot = null; }

            var canvas = EnsureCanvas();
            slotRoot = NewImage(canvas.transform, "SlotOverlay", XiuXian.Core.UITheme.C("ui.c052")).gameObject;
            slotRoot.GetComponent<Image>().raycastTarget = true;
            Fill(slotRoot.GetComponent<RectTransform>());

            int rows = SaveSlots.Count;
            // 槽位多了自动改两列排，保证 10 个存档位都装得进菜单
            bool twoCols = rows > 6;
            int colRows = twoCols ? Mathf.CeilToInt(rows / 2f) : rows;
            float step = twoCols ? 72f : (rows <= 3 ? 100f : (rows <= 4 ? 94f : (rows <= 5 ? 90f : 84f)));
            float boxW = twoCols ? 1200f : 760f;
            float boxH = Mathf.Min(680f, (twoCols ? 150f : 100f) + step * colRows + 66f);
            float rowH = step - 10f;
            float rowW = twoCols ? 548f : 680f;

            var box = NewImage(slotRoot.transform, "Box", XiuXian.Core.UITheme.C("ui.c045"));
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(boxW, boxH), Vector2.zero);

            var title = MakeText(box.transform, "SlotTitle", forNew ? "选择存档位 · 新游戏" : "选择存档位", 30,
                XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(boxW - 40f, 44f), new Vector2(0f, -20f));

            var hint = MakeText(box.transform, "SlotHint",
                forNew ? "只有选中的存档位会被清空，其它存档位不受影响"
                       : "选中一个已有存档进入，空位需要先开新游戏",
                16, XiuXian.Core.UITheme.C("ui.c054"), TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(boxW - 40f, 26f), new Vector2(0f, -64f));

            float topOffset = twoCols ? 110f : 100f;
            for (int i = 0; i < SaveSlots.Count; i++)
            {
                int slot = i;                     // 闭包捕获：必须按值复制
                string desc = SaveSlots.Describe(slot);
                bool used = desc != "空存档" && desc != "存档损坏";

                int col = twoCols ? i / colRows : 0;
                int rowIdx = twoCols ? i % colRows : i;
                float colX = twoCols ? (col == 0 ? -(rowW * 0.5f + 8f) : (rowW * 0.5f + 8f)) : 0f;

                var row = NewImage(box.transform, "SlotRow" + slot, XiuXian.Core.UITheme.C("ui.c056"));
                Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(rowW, rowH), new Vector2(colX, -topOffset - rowIdx * step));

                var nameText = MakeText(row.transform, "SlotName", SaveSlots.SlotName(slot), twoCols ? 18 : 19,
                    used ? XiuXian.Core.UITheme.C("pal.text_title") : XiuXian.Core.UITheme.C("ui.c059"), TextAnchor.UpperLeft);
                Place(nameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(200f, 24f), new Vector2(20f, -6f));

                var descText = MakeText(row.transform, "SlotDesc", desc, twoCols ? 14 : 16,
                    used ? XiuXian.Core.UITheme.C("ui.c034") : XiuXian.Core.UITheme.C("ui.c064"), TextAnchor.LowerLeft);
                Place(descText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(rowW - 200f, 22f), new Vector2(20f, 6f));

                string btnLabel = forNew ? (used ? "覆盖重开" : "在此新建") : (used ? "进 入" : "空 位");
                float btnX = twoCols ? rowW * 0.5f - 88f : 232f;
                MakeButton(row.transform, "Act", btnLabel, 21f, twoCols ? 132f : 150f, twoCols ? 40f : 46f, () =>
                {
                    if (forNew)
                    {
                        if (used) ShowConfirm(slot);
                        else ShowNamePanel(slot);
                    }
                    else
                    {
                        if (used)
                        {
                            SaveSlots.SetCurrent(slot);
                            LoadGameScene();
                        }
                        else
                        {
                            Debug.Log($"[主菜单] {SaveSlots.SlotName(slot)}是空的");
                        }
                    }
                }, anchorBottom: true, x: btnX);
            }

            MakeButton(box.transform, "SlotBack", "返 回", 24f, 150f, 44f, CloseSlotPanel, anchorBottom: true);
        }

        void CloseSlotPanel()
        {
            if (slotRoot != null) { Destroy(slotRoot); slotRoot = null; }
            RefreshSaveInfo();
        }

        /// <summary>重读三个槽的摘要，刷新主界面底部那行字</summary>
        void RefreshSaveInfo()
        {
            if (saveInfoText != null) saveInfoText.text = SlotOverview();
        }

        /// <summary>重开确认（只针对某个槽位）</summary>
        void ShowConfirm(int slot)
        {
            if (confirmRoot != null) { Destroy(confirmRoot); confirmRoot = null; }

            var canvas = EnsureCanvas();
            confirmRoot = NewImage(canvas.transform, "ConfirmOverlay", XiuXian.Core.UITheme.C("ui.c071")).gameObject;
            confirmRoot.GetComponent<Image>().raycastTarget = true;
            Fill(confirmRoot.GetComponent<RectTransform>());

            var box = NewImage(confirmRoot.transform, "Box", XiuXian.Core.UITheme.C("ui.c045"));
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(520f, 240f), Vector2.zero);

            string msg = $"「{SaveSlots.SlotName(slot)}」已有存档：\n{SaveSlots.Describe(slot)}\n重开会清空该存档位的角色、背包、任务、成就图鉴。";
            var msgText = MakeText(box.transform, "Msg", msg, 19, XiuXian.Core.UITheme.C("ui.c070"), TextAnchor.MiddleCenter);
            var mrt = msgText.rectTransform;
            mrt.anchorMin = new Vector2(0f, 1f); mrt.anchorMax = new Vector2(1f, 1f);
            mrt.pivot = new Vector2(0.5f, 1f);
            mrt.offsetMin = new Vector2(24f, -140f); mrt.offsetMax = new Vector2(-24f, -20f);

            MakeButton(box.transform, "ConfirmYes", "确定重开", 74f, 150f, 44f, () =>
            {
                CloseConfirm();
                ShowNamePanel(slot);
            }, anchorBottom: true, x: -90f);
            MakeButton(box.transform, "ConfirmNo", "取消", 74f, 150f, 44f, CloseConfirm, anchorBottom: true, x: 90f);
        }

        /// <summary>创角取名：新游戏/覆盖重开都先起个名字，多个账号才好分</summary>
        void ShowNamePanel(int slot)
        {
            if (nameRoot != null) { Destroy(nameRoot); nameRoot = null; }

            var canvas = EnsureCanvas();
            nameRoot = NewImage(canvas.transform, "NameOverlay", XiuXian.Core.UITheme.C("ui.c071")).gameObject;
            nameRoot.GetComponent<Image>().raycastTarget = true;
            Fill(nameRoot.GetComponent<RectTransform>());

            var box = NewImage(nameRoot.transform, "Box", XiuXian.Core.UITheme.C("ui.c045"));
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(600f, 480f), Vector2.zero);

            var t = MakeText(box.transform, "Title", $"给「{SaveSlots.SlotName(slot)}」的角色起个名字", 24,
                XiuXian.Core.UITheme.C("pal.gold_soft"), TextAnchor.MiddleCenter);
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(560f, 40f), new Vector2(0f, -18f));

            var tip = MakeText(box.transform, "Tip", "最多 12 个字，游戏里发东西、后台批量发放都靠它区分账号", 15,
                XiuXian.Core.UITheme.C("ui.c054"), TextAnchor.MiddleCenter);
            Place(tip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(560f, 24f), new Vector2(0f, -58f));

            // 输入框底
            var bg = NewImage(box.transform, "InputBg", XiuXian.Core.UITheme.C("ui.c056"));
            Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(420f, 54f), new Vector2(0f, -92f));
            bg.raycastTarget = true;

            var text = MakeText(bg.transform, "Text", "", 22, XiuXian.Core.UITheme.C("pal.text_title"), TextAnchor.MiddleCenter);
            Fill(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(14f, 0f);
            text.rectTransform.offsetMax = new Vector2(-14f, 0f);
            text.raycastTarget = true;

            nameInput = bg.gameObject.AddComponent<InputField>();
            nameInput.textComponent = text;
            nameInput.characterLimit = 12;
            nameInput.lineType = InputField.LineType.SingleLine;
            nameInput.text = "无名修士";
            nameInput.ActivateInputField();

            // ---- 职业选择：整块由 职业表_Class.csv 驱动（职业名/描述/初始技能/初始属性/模型都在表里） ----
            var classTitle = MakeText(box.transform, "ClassTitle", "选择职业（不同存档位可以选不同职业）", 17,
                XiuXian.Core.UITheme.C("ui.c054"), TextAnchor.MiddleCenter);
            Place(classTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(560f, 24f), new Vector2(0f, -158f));

            var classRows = XiuXian.Data.ClassTable.Rows();
            int selectedId = PlayerPrefs.GetInt(XiuXian.Data.ClassTable.NewClassKey,
                classRows.Count > 0 ? classRows[0].id : 1);

            var classImgs = new System.Collections.Generic.List<Image>();
            var classLabels = new System.Collections.Generic.List<Text>();
            var classIds = new System.Collections.Generic.List<int>();

            var classDesc = MakeText(box.transform, "ClassDesc", "", 16,
                XiuXian.Core.UITheme.C("pal.text_soft"), TextAnchor.MiddleCenter);
            Place(classDesc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(560f, 46f), new Vector2(0f, -252f));

            System.Action refreshClass = null;
            refreshClass = () =>
            {
                for (int i = 0; i < classIds.Count; i++)
                {
                    bool on = classIds[i] == selectedId;
                    classImgs[i].color = on
                        ? XiuXian.Core.UITheme.C("pal.gold_soft")
                        : XiuXian.Core.UITheme.C("ui.c069");
                    classLabels[i].color = on
                        ? XiuXian.Core.UITheme.C("pal.text_title")
                        : XiuXian.Core.UITheme.C("ui.c082");
                }
                var row = XiuXian.Data.ClassTable.ById(selectedId);
                classDesc.text = row == null ? "" :
                    $"{row.desc}\n血 {row.hp:F0}　法力 {row.mp:F0}　攻 {row.atk:F0}　防 {row.def:F0}　初始技能 {row.initialSkills.Count} 个";
            };

            for (int i = 0; i < classRows.Count; i++)
            {
                var row = classRows[i];
                float bx = (i - (classRows.Count - 1) * 0.5f) * 172f;
                var b = MakeButton(box.transform, "Class_" + row.id, row.className, -192f, 160f, 52f,
                    () =>
                    {
                        selectedId = row.id;
                        PlayerPrefs.SetInt(XiuXian.Data.ClassTable.NewClassKey, row.id);
                        PlayerPrefs.Save();
                        refreshClass();
                    }, x: bx);
                classImgs.Add(b.targetGraphic as Image);
                classLabels.Add(b.GetComponentInChildren<Text>());
                classIds.Add(row.id);
            }
            refreshClass();

            MakeButton(box.transform, "Rand", "随机", 40f, 120f, 42f,
                () => { if (nameInput != null) { nameInput.text = RandomName(); nameInput.ActivateInputField(); } },
                anchorBottom: true, x: -150f);
            MakeButton(box.transform, "Ok", "开始修行", 40f, 170f, 46f, () =>
            {
                string nm = nameInput != null ? (nameInput.text ?? "").Trim() : "";
                if (string.IsNullOrEmpty(nm)) nm = "无名修士";
                if (nm.Length > 12) nm = nm.Substring(0, 12);
                StartFreshGame(slot, nm);
            }, anchorBottom: true, x: 40f);
            MakeButton(box.transform, "Cancel", "取消", 40f, 110f, 42f, CloseNamePanel, anchorBottom: true, x: 210f);
        }

        void CloseNamePanel()
        {
            if (nameRoot != null) { Destroy(nameRoot); nameRoot = null; }
            nameInput = null;
        }

        static readonly string[] NamePrefix =
        {
            "青", "白", "玄", "赤", "墨", "澹台", "云", "风", "洛", "沈", "苏", "谢", "顾", "独孤", "慕容", "上官"
        };
        static readonly string[] NameSuffix =
        {
            "云舟", "霜", "无咎", "清越", "长歌", "若尘", "问天", "听雪", "归尘", "不悔", "斩月", "沉舟", "斩星", "牧之", "青冥", "惊鸿"
        };

        static string RandomName()
        {
            return NamePrefix[UnityEngine.Random.Range(0, NamePrefix.Length)] +
                   NameSuffix[UnityEngine.Random.Range(0, NameSuffix.Length)];
        }

        void CloseConfirm()
        {
            if (confirmRoot != null) { Destroy(confirmRoot); confirmRoot = null; }
        }

        // ================= 存档与切换 =================

        /// <summary>三行存档概览，给主界面底部那行字用</summary>
        static string SlotOverview()
        {
            int used = 0;
            for (int i = 0; i < SaveSlots.Count; i++)
                if (File.Exists(SaveSlots.PathFor("xiuxian_save.json", i))) used++;

            if (used == 0) return $"{SaveSlots.Count} 个存档位都是空的，开始新游戏吧";

            int cur = SaveSlots.Current;
            string curDesc = File.Exists(SaveSlots.PathFor("xiuxian_save.json", cur)) ? SaveSlots.Describe(cur) : "空存档";
            return $"已用 {used}/{SaveSlots.Count} 个存档位　｜　上次游玩：{SaveSlots.SlotName(cur)}　{curDesc}";
        }

        void StartFreshGame(int slot, string charName = null)
        {
            SaveSlots.SetCurrent(slot);
            PlayerPrefs.SetInt(FreshStartKey, 1);
            if (!string.IsNullOrEmpty(charName)) PlayerPrefs.SetString(NewNameKey, charName);
            PlayerPrefs.Save();

            // 只清这一个槽的四份进度文件，其它槽不动
            SaveSlots.DeleteSlot(slot);
            Debug.Log($"[主菜单] 在「{SaveSlots.SlotName(slot)}」开新档，角色名 = {charName ?? "默认"}");

            CloseConfirm();
            CloseNamePanel();
            CloseSlotPanel();
            LoadGameScene();
        }

        static void DeleteIfExists(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (System.Exception e) { Debug.LogWarning($"[主菜单] 删除存档失败 {path}: {e.Message}"); }
        }

        void LoadGameScene()
        {
            Debug.Log($"[主菜单] 进入游戏场景 {gameSceneName}");
            SceneManager.LoadScene(gameSceneName);
        }

        void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ================= 场景基础设施 =================

        void EnsureCamera()
        {
            // 注意：项目里有 XiuXian.Camera 命名空间，Camera 必须写全 UnityEngine.Camera
            var main = UnityEngine.Camera.main;
            if (main != null)
            {
                main.clearFlags = CameraClearFlags.SolidColor;
                main.backgroundColor = XiuXian.Core.UITheme.C("pal.bg_deep");
                return;
            }

            var go = new GameObject("MainCamera", typeof(UnityEngine.Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            var cam = go.GetComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = XiuXian.Core.UITheme.C("pal.bg_deep");
            cam.orthographic = true;
        }

        void EnsureEventSystem()
        {
            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;
            // 只属于主菜单场景：加载游戏场景时不带过去，避免和游戏里的 EventSystem 打架
            new GameObject("EventSystem",
                typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));
        }

        Canvas EnsureCanvas()
        {
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) return c;

            var go = new GameObject("MainMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c2 = go.GetComponent<Canvas>();
            c2.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return c2;
        }

        static Image NewImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static void Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>统一设置锚点/轴心/尺寸/位置，省得每处重复四行</summary>
        static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 size, Vector2 pos)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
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
            return t;
        }

        static Button MakeButton(Transform parent, string name, string label, float fromTop, float w, float h,
            System.Action onClick, bool anchorBottom = false, float x = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            if (anchorBottom)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(x, fromTop);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(x, fromTop);
            }
            rt.sizeDelta = new Vector2(w, h);

            var img = go.AddComponent<Image>();
            img.color = XiuXian.Core.UITheme.C("ui.c069");
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = XiuXian.Core.UITheme.C("ui.c068");
            cb.highlightedColor = XiuXian.Core.UITheme.C("ui.c065");
            cb.pressedColor = XiuXian.Core.UITheme.C("pal.text_soft");
            b.colors = cb;

            var t = MakeText(go.transform, "Label", label, 24, XiuXian.Core.UITheme.C("ui.c082"), TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;

            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }
    }
}
