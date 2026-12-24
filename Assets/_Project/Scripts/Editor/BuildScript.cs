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
    public const string Version = "1.3.0";

    public static void Apply(ScriptingImplementation backend = ScriptingImplementation.Mono2x)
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
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, backend);
        // 既定では GameAssembly.dll に、ビルドした PC のフォルダ名（PDB の場所）が入ってしまう
        PlayerSettings.SetAdditionalIl2CppArgs("--linker-flags=/PDBALTPATH:GameAssembly.pdb");
        PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);
        // リフレクションを使うライブラリ（VContainer / MessagePipe）が削られないようにする
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, backend == ScriptingImplementation.IL2CPP ? ManagedStrippingLevel.Minimal : ManagedStrippingLevel.Disabled); // IL2CPP は無効にできない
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
    [MenuItem("Tools/クリスマスNostr/Windows版をビルド")]
    public static void BuildWindows() => Build(ScriptingImplementation.Mono2x, ProjectSetup.ExeName);

    /// <summary>C# を C++ に変換してネイティブにする AOT 版。Unity の Windows Build Support (IL2CPP) と C++ コンパイラが要る。</summary>
    [MenuItem("Tools/クリスマスNostr/Windows版をビルド（IL2CPP）")]
    public static void BuildIl2Cpp()
    {
        try { Build(ScriptingImplementation.IL2CPP, ProjectSetup.ExeName + "-IL2CPP"); }
        finally { ProjectSetup.Apply(); } // 普段の設定は Mono のままにする
    }

    static void Build(ScriptingImplementation backend, string folder)
    {
        var output = Path.GetFullPath($"Build/{folder}");
        ProjectSetup.Apply(backend);
        if (!File.Exists(SceneBuilder.ScenePath)) SceneBuilder.Build();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = [SceneBuilder.ScenePath],
            locationPathName = Path.Combine(output, ProjectSetup.ExeName + ".exe"),
            target = BuildTarget.StandaloneWindows64,
        });
        Debug.Log($"[BuildScript] {report.summary.result} {backend} {report.summary.totalSize / 1024 / 1024}MB {report.summary.totalTime.TotalSeconds:F0}s errors={report.summary.totalErrors}");
        if (report.summary.result == BuildResult.Succeeded)
        {
            File.Copy("THIRD-PARTY-NOTICES.txt", Path.Combine(output, "THIRD-PARTY-NOTICES.txt"), true);
            Directory.CreateDirectory(Path.Combine(output, "Licenses"));
            foreach (var file in Directory.GetFiles("Licenses")) File.Copy(file, Path.Combine(output, "Licenses", Path.GetFileName(file)), true);
        }
        else throw new BuildFailedException($"{backend} のビルドに失敗しました"); // 例外なら設定を戻してから終わり、バッチ実行では終了コードが 1 になる
    }

    /// <summary>人物のモデルとシーンの生成からビルドまでを1回の起動で行う。</summary>
    public static void BuildAll()
    {
        Karateka.KaratekaBuilder.Build(); // 既にあっても作り直し、コードの変更を反映する
        Drunkard.DrunkardBuilder.Build();
        SceneBuilder.Build();
        BuildWindows();
    }
}