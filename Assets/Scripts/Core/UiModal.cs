using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 判断当前是否有全屏玩法面板/弹窗打开。给 HUD 上的“按 F 交谈”这类 IMGUI 提示用：
    /// 面板一开就藏起来，避免提示压在面板上面。
    /// 注意：PanelTopCanvas 下面还挂着任务追踪、副本追踪这类常显小挂件，不能“有子物体就算开”，
    /// 只认占屏面积够大的那一类（面板根节点）。
    /// </summary>
    public static class UiModal
    {
        // 不在 PanelTopCanvas 里、但同样是模态的界面
        static readonly string[] OtherModals =
        {
            "GachaPanelUI", "ExchangePanelUI", "ShopTierPanelUI", "VipPanelUI",
            "AchievementPanelUI", "MailPanelUI", "SettingsPanel", "PausePanel",
            "CharPanel", "ItemPopup", "CraftPanelUI"
        };

        public static bool AnyOpen()
        {
            // 1) 玩法面板层（背包 / 装备 / 技能 / 修炼 / 商店 / 邮件 ...）
            var cvGo = GameObject.Find("PanelTopCanvas");
            if (cvGo != null)
            {
                var t = cvGo.transform;
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    if (IsBigPanel(c)) return true;
                }
            }

            // 2) 独立 Canvas 上的抽奖 / 兑换 / 充值 / 成就 / 设置 / 暂停等
            for (int i = 0; i < OtherModals.Length; i++)
            {
                var go = GameObject.Find(OtherModals[i]);
                if (go != null && go.activeInHierarchy) return true;
            }
            return false;
        }

        /// <summary>占屏面积够大（宽 ≥ 半屏且高 ≥ 四成屏）才算模态面板；任务/副本追踪小挂件不算。</summary>
        static bool IsBigPanel(Transform t)
        {
            var rt = t as RectTransform;
            if (rt == null) return true;               // 没有尺寸信息，保守当面板
            var r = rt.rect;
            if (Mathf.Abs(r.width) < 1f || Mathf.Abs(r.height) < 1f) return false; // 空壳挂点
            return r.width >= Screen.width * 0.45f && r.height >= Screen.height * 0.35f;
        }
    }
}
