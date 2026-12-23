using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using XmasNostr.View.Karateka;

namespace XmasNostr.Editor.Benchmarks;

/// <summary>Unity（Mono）上での速さを測り、TestResults/benchmark.txt に書く。</summary>
public static class UnityBenchmark
{
    [MenuItem("Tools/クリスマスNostr/速さを測る")]
    public static void Run()
    {
        var report = new StringBuilder();
        void Log(string line) => report.AppendLine(line);
        Log($"# Unity {Application.unityVersion} / {CompilationPipeline.codeOptimization}");
        CoreBenchmark.Run(File.ReadAllText("Assets/_Project/Tests/EditMode/sample-events.json"), Log);

        var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Generated/Karateka.prefab"));
        var poser = new KaratekaPoser(model.GetComponent<KaratekaRig>());
        var time = 0f;
        CoreBenchmark.Measure("空手家の姿勢（1フレーム分）", Log, () => poser.Apply(0.5f, time += 0.013f, 5, time * 3));
        Object.DestroyImmediate(model);

        Directory.CreateDirectory("TestResults");
        File.WriteAllText("TestResults/benchmark.txt", report.ToString());
        Debug.Log("[Benchmark] done");
    }
}
