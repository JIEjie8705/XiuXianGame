using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using XiuXian.UI;

/// <summary>
/// 一键生成主菜单场景并把它排到 Build Settings 第一位。
/// 菜单：修仙工具 / 生成主菜单场景
/// 命令行：-executeMethod MainMenuSceneBuilder.BuildFromCommandLine
/// </summary>
public static class MainMenuSceneBuilder
{
    public const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    public const string GameScenePath = "Assets/Scenes/MainScene.unity";

    [MenuItem("修仙工具/生成主菜单场景")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 菜单逻辑全在脚本里，场景里只放一个挂 MainMenuUI 的空物体，方便改参数
        var go = new GameObject("MainMenu");
        var ui = go.AddComponent<MainMenuUI>();
        ui.gameSceneName = "MainScene";

        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            AssetDatabase.CreateFolder("Assets", "Scenes");

        EditorSceneManager.SaveScene(scene, MenuScenePath);
        ApplyBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    /// <summary>
    /// 附加场景方式生成：不会替换掉当前正在编辑的 MainScene（给自动初始化用）。
    /// </summary>
    public static void BuildAdditive()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            AssetDatabase.CreateFolder("Assets", "Scenes");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var go = new GameObject("MainMenu");
        var ui = go.AddComponent<MainMenuUI>();
        ui.gameSceneName = "MainScene";
        EditorSceneManager.MoveGameObjectToScene(go, scene);
        EditorSceneManager.SaveScene(scene, MenuScenePath);
        EditorSceneManager.CloseScene(scene, true);
        ApplyBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static void ApplyBuildSettings()
    {
        // Build Settings：主菜单在前，游戏场景在后
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(MenuScenePath, true));
        if (System.IO.File.Exists(GameScenePath))
            list.Add(new EditorBuildSettingsScene(GameScenePath, true));
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.path == MenuScenePath || s.path == GameScenePath) continue;
            list.Add(s);
        }
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log($"[主菜单] 已生成 {MenuScenePath}，并设为启动场景（构建列表共 {list.Count} 个场景）");
    }

    public static void BuildFromCommandLine()
    {
        Build();
        EditorApplication.Exit(0);
    }
}
