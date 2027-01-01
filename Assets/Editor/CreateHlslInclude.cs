using System.IO;
using UnityEditor;
using UnityEngine;

public static class CreateHlslInclude
{
    [MenuItem("Assets/Create/Shader/HLSL Include File")]
    static void Create()
    {
        string dir = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (string.IsNullOrEmpty(dir)) dir = "Assets";
        else if (!AssetDatabase.IsValidFolder(dir)) dir = Path.GetDirectoryName(dir);

        string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/NewShaderInclude.hlsl");
        File.WriteAllText(path, "// HLSL include\n");
        AssetDatabase.ImportAsset(path);
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(path));
    }
}