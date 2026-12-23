using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XmasNostr.Editor;

public static class ProjectSetup
{
    public const string Title = "クリスマス特化型Nostrクライアント2026";
    public const string ExeName = "ChristmasNostrClient2026";
    public const string Version = "1.0.0";

    public static void Apply()
    {
        PlayerSettings.companyName = "XmasNostr";
        PlayerSettings.productName = Title;
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
        // リフレクションを使うライブラリ（VContainer / MessagePipe）が削られないようにする
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Disabled);
        IncludeShaders("TextMeshPro/Mobile/Distance Field", "TextMeshPro/Distance Field", "TextMeshPro/Mobile/Bitmap", "TextMeshPro/Bitmap", "TextMeshPro/Sprite");
        AssetDatabase.SaveAssets();
    }

    /// <summary>フォントは実行時に作るので、シーンから参照されない TMP のシェーダーを明示的に含める。</summary>
    static void IncludeShaders(params string[] names)
    {
        var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var list = graphics.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in names)
        {
            var shader = Shader.Find(name);
            if (shader == null) { Debug.LogWarning($"[ProjectSetup] shader not found: {name}"); continue; }
            if (Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == shader)) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
        }
        graphics.ApplyModifiedPropertiesWithoutUndo();
    }
}

public static class BuildScript
{
    static string Output => Path.GetFullPath($"Build/{ProjectSetup.ExeName}");

    [MenuItem("Tools/クリスマスNostr/Windows版をビルド")]
    public static void BuildWindows()
    {
        ProjectSetup.Apply();
        if (!File.Exists(SceneBuilder.ScenePath)) SceneBuilder.Build();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { SceneBuilder.ScenePath },
            locationPathName = Path.Combine(Output, ProjectSetup.ExeName + ".exe"),
            target = BuildTarget.StandaloneWindows64,
        });
        Debug.Log($"[BuildScript] {report.summary.result} {report.summary.totalSize / 1024 / 1024}MB {report.summary.totalTime.TotalSeconds:F0}s errors={report.summary.totalErrors}");
        if (report.summary.result == BuildResult.Succeeded)
        {
            File.Copy("THIRD-PARTY-NOTICES.txt", Path.Combine(Output, "THIRD-PARTY-NOTICES.txt"), true);
            Directory.CreateDirectory(Path.Combine(Output, "Licenses"));
            foreach (var file in Directory.GetFiles("Licenses")) File.Copy(file, Path.Combine(Output, "Licenses", Path.GetFileName(file)), true);
        }
        else if (Application.isBatchMode) EditorApplication.Exit(1);
    }

    /// <summary>空手家のモデルとシーンの生成からビルドまでを1回の起動で行う。</summary>
    public static void BuildAll()
    {
        Karateka.KaratekaBuilder.Build(); // 既にあっても作り直し、コードの変更を反映する
        SceneBuilder.Build();
        BuildWindows();
    }
}