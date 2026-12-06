using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>命令行入口：Unity.exe -projectPath ... -executeMethod AutoVerifyLauncher.Run</summary>
public static class AutoVerifyLauncher
{
    public static void Run()
    {
        const string dir = "C:/PlayVerify";
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir))
        {
            var n = Path.GetFileName(f);
            if (n != "run.flag") { try { File.Delete(f); } catch { } }
        }
        File.WriteAllText(dir + "/run.flag", "1");

        EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
        UnityEngine.Debug.Log("[AutoVerify] 已进入 Play");
    }
}