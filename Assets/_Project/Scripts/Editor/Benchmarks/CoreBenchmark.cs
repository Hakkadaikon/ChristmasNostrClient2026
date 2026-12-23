using System;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using XmasNostr.Model.Nostr;
using XmasNostr.ViewModel;

namespace XmasNostr.Editor.Benchmarks;

/// <summary>受信から表示までの純C#部分の速さ。Unity なしでも動くよう UnityEngine を使わない。</summary>
public static class CoreBenchmark
{
    public static void Run(string sampleJson, Action<string> log)
    {
        using var samples = JsonDocument.Parse(sampleJson);
        var raw = samples.RootElement[0].GetRawText();
        var note = Encoding.UTF8.GetBytes("[\"EVENT\",\"xmas-live\"," + raw + "]");
        RelayMessage.TryRead(note, out var message);
        var ev = message.Event;
        var tags = new string[8][];
        for (var i = 0; i < tags.Length; i++) tags[i] = ["p", ev.PubKey, "wss://relay.example.com"];
        var body = "メリークリスマス！\r\n\r\n\r\n\r\nnostr:npub10elfcs4fr0l0r8af98jlmgdh9c8tcxjvz9qkw038js35mp4dma8qzvjptg さん、\"雪\" が降ってきました🎄\n" + new string('雪', 200);
        var rich = ev with { Tags = tags, Content = body };
        var profile = ev with { Kind = 0, Content = "{\"name\":\"alice\",\"display_name\":\"アリス🎄\",\"about\":\"" + new string('x', 300) + "\",\"picture\":\"https://example.com/a.png\",\"nip05\":\"a@example.com\",\"lud16\":\"a@example.com\"}" };

        Measure("受信メッセージの解析", log, () => RelayMessage.TryRead(note, out _));
        Measure("イベントIDの計算", log, () => NostrEventVerifier.ComputeId(rich));
        Measure("署名検証（ID計算を含む）", log, () => NostrEventVerifier.Verify(ev));
        Measure("npub への変換", log, () => Bech32.ToNpub(ev.PubKey));
        Measure("本文の整形", log, () => ContentFormatter.Format(body));
        Measure("プロフィールの解析", log, () => Profile.TryParse(profile, out _));
    }

    /// <summary>Unity の Mono は確保量を数えず常に 0 を返すので、その場合は表示しない。</summary>
    static readonly bool CanCountBytes = CountsBytes();

    static bool CountsBytes()
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        GC.KeepAlive(new byte[100_000]);
        return GC.GetAllocatedBytesForCurrentThread() > before;
    }

    /// <summary>慣らしの後、0.3秒ずつ3回測って一番速い回を採る。</summary>
    public static void Measure(string name, Action<string> log, Action action)
    {
        var warm = Stopwatch.StartNew();
        var count = 0;
        while (warm.ElapsedMilliseconds < 200) { action(); count++; }
        var iterations = Math.Max(10, count * 3 / 2);
        var best = double.MaxValue;
        long bytes = 0;
        for (var round = 0; round < 3; round++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < iterations; i++) action();
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds * 1000 / iterations);
            bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;
        }
        log(CanCountBytes ? $"{name}\t{best:F3} us\t{bytes} B" : $"{name}\t{best:F3} us");
    }
}
