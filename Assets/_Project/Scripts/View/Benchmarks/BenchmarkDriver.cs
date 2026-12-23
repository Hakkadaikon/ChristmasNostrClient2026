using System;
using System.IO;
using System.Text;
using Cysharp.Threading.Tasks;
using UnityEngine;
using XmasNostr.View.Karateka;

namespace XmasNostr.View.Benchmarks;

/// <summary>
/// ビルドした exe の中で速さを測る。Mono と IL2CPP（AOT）の比較用。
/// 起動引数 -benchmark 出力ファイル -benchmark-input sample-events.json を付けたときだけ動き、測り終えたら終了する。
/// </summary>
public static class BenchmarkDriver
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Start()
    {
        if (Argument("-benchmark") is { } output && Argument("-benchmark-input") is { } input) RunAsync(output, input).Forget();
    }

    internal static string Argument(string name)
    {
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    static async UniTaskVoid RunAsync(string output, string input)
    {
        var exitCode = 1;
        var report = new StringBuilder();
        try
        {
            await UniTask.Delay(3000, DelayType.Realtime); // 起動直後の読み込みと重ねない
#if ENABLE_IL2CPP
            report.AppendLine("# IL2CPP");
#else
            report.AppendLine("# Mono");
#endif
            void Log(string line) => report.AppendLine(line);
            CoreBenchmark.Run(File.ReadAllText(input), Log);
            MeasurePose(UnityEngine.Object.FindAnyObjectByType<KaratekaView>().rig, Log);
            report.AppendLine("PASSED");
            exitCode = 0;
        }
        catch (Exception e)
        {
            report.AppendLine($"FAIL {e}");
        }
        File.WriteAllText(output, report.ToString());
        Application.Quit(exitCode);
    }

    /// <summary>元の姿勢を崩さないよう、複製で測る。</summary>
    public static void MeasurePose(KaratekaRig source, Action<string> log)
    {
        var model = UnityEngine.Object.Instantiate(source.gameObject);
        var poser = new KaratekaPoser(model.GetComponent<KaratekaRig>());
        var time = 0f;
        CoreBenchmark.Measure("空手家の姿勢（1フレーム分）", log, () => poser.Apply(0.5f, time += 0.013f, 5, time * 3));
        UnityEngine.Object.DestroyImmediate(model);
    }
}
