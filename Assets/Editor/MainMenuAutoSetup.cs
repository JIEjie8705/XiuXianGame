using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 编辑器自动初始化：主菜单场景不存在时自动补一个，避免手动点菜单。
/// 只在编辑模式下跑一次（EditorPrefs 记标记），不会碰正在编辑的 MainScene。
/// </summary>
[InitializeOnLoad]
public static class MainMenuAutoSetup
{
    const string DoneKey = "XiuXian_MainMenuAutoBuilt";

    static MainMenuAutoSetup()
    {
        EditorApplication.delayCall += TryBuild;
    }

    static void TryBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        if (File.Exists(MainMenuSceneBuilder.MenuScenePath)) { EditorPrefs.SetBool(DoneKey, true); return; }

        // 没有游戏场景时也别乱建，等主场景存在再说
        if (!File.Exists(MainMenuSceneBuilder.GameScenePath)) return;

        EditorPrefs.SetBool(DoneKey, true);
        try
        {
            MainMenuSceneBuilder.BuildAdditive();
            Debug.Log("[主菜单] 自动生成完成，Build Settings 已把 MainMenu 放到第一位");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[主菜单] 自动生成失败，请手动执行菜单“修仙工具/生成主菜单场景”：{e.Message}");
        }
    }
}
