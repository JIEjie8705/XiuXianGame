using UnityEngine;
using XiuXian.Data;
using XiuXian.Quest;

namespace XiuXian.Npc
{
    /// <summary>
    /// 任务NPC（云游长老）—— 挂在NPC GameObject 上。
    /// 玩家靠近显示头顶对话，按 Q：有可接任务则接取，有可交付任务则交付领奖。
    /// 任务定义通过 QuestSystem.RegisterQuest 注册，本脚本只负责交互与对话文案。
    /// </summary>
    public class ElderNPC : MonoBehaviour
    {
        [Header("交互设置")]
        public float interactRange = XiuXian.Core.InteractTable.Dist("interact_elder", 6f);
        public string[] questIds;          // 该NPC负责的任务（按接取顺序）
        public string npcDisplayName = "云游长老";   // 头顶显示名

        private Transform player;
        private TextMesh prompt;
        private string lastText;

        private void Start()
        {
            var po = GameObject.FindGameObjectWithTag("Player");
            if (po != null) player = po.transform;

            var promptGO = new GameObject("ElderPrompt");
            promptGO.transform.SetParent(transform, false);
            promptGO.transform.localPosition = new Vector3(0f, 2.6f, 0f);
            promptGO.transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            prompt = promptGO.AddComponent<TextMesh>();
            prompt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            prompt.fontSize = 44;
            prompt.characterSize = 0.08f;
            prompt.anchor = TextAnchor.MiddleCenter;
            prompt.alignment = TextAlignment.Center;
            prompt.color = XiuXian.Core.UITheme.C("pal.text_title");
        }

        private void Update()
        {
            if (player == null)
            {
                var po = GameObject.FindGameObjectWithTag("Player");
                if (po != null) player = po.transform;
                return;
            }

            bool near = Vector3.Distance(transform.position, player.position) <= interactRange;
            if (prompt != null) prompt.gameObject.SetActive(near);
            if (!near) return;

            var qs = QuestSystem.Instance;
            if (qs == null || questIds == null) return;

            // 找当前该做的事：第一个「可交付」优先，其次第一个「可接取」
            string readyId = null, acceptId = null;
            foreach (var id in questIds)
            {
                var st = qs.GetStatus(id);
                if (st == QuestStatus.Ready && readyId == null) readyId = id;
                if (st == QuestStatus.NotAccepted && acceptId == null && qs.IsPrerequisiteDone(id)) acceptId = id;
            }

            string text;
            if (readyId != null)
                text = npcDisplayName + "\n" + qs.GetTitle(readyId) + "·已达成\n[Q] 交付领奖";
            else if (acceptId != null)
                text = npcDisplayName + "\n新差事：「" + qs.GetTitle(acceptId) + "」\n[Q] 接取任务";
            else if (qs.GetStatus(questIds[questIds.Length - 1]) == QuestStatus.Done)
                text = npcDisplayName + "\n「老朽这边暂无他事，历练去吧。」";
            else
                text = npcDisplayName + "\n「时机未到，先去历练历练。」";

            if (prompt != null && text != lastText) { prompt.text = text; lastText = text; }

            if (XiuXian.Core.KeyBindings.Down("PanelElder"))
            {
                if (readyId != null) qs.Deliver(readyId);
                else if (acceptId != null) qs.Accept(acceptId);
            }
        }
    }
}
