using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using XmasNostr.View.Benchmarks;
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

        BenchmarkDriver.MeasurePose(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Generated/Karateka.prefab").GetComponent<KaratekaRig>(), Log);

        Directory.CreateDirectory("TestResults");
        File.WriteAllText("TestResults/benchmark.txt", report.ToString());
        Debug.Log("[Benchmark] done");
    }
}
