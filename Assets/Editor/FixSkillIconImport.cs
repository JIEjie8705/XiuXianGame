using UnityEditor;
using UnityEngine;

public class FixSkillIconImport : EditorWindow
{
    [MenuItem("修仙工具/一键修复技能图标导入设置")]
    public static void FixIcons()
    {
        string iconPath = "Assets/Art/Icons";
        string[] files = System.IO.Directory.GetFiles(iconPath, "*.png");
        int count = 0;
        foreach (string file in files)
        {
            string assetPath = file.Replace("\\", "/");
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
                count++;
            }
        }
        Debug.Log($"[修仙工具] 已批量修复 {count} 个技能图标的导入设置，全部改为UI Sprite类型！");
    }
}
