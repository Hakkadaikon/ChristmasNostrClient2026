using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using XmasNostr.Model.Nostr;

namespace XmasNostr.Tests;

public class NostrTests
{
    static NostrEvent Parse(string json)
    {
        Assert.That(TryParse(json, out var ev), Is.True);
        return ev;
    }

    static bool TryParse(string json, out NostrEvent ev)
    {
        var ok = RelayMessage.TryRead(Encoding.UTF8.GetBytes($"[\"EVENT\",\"s\",{json}]"), out var message);
        ev = message.Event;
        return ok;
    }

    static string SamplePath => System.IO.Path.Combine(UnityEngine.Application.dataPath, "_Project/Tests/EditMode/sample-events.json");

    [Test]
    public void 実際のリレーから取得したイベントの署名を検証できる()
    {
        var count = 0;
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(SamplePath));
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            var ev = Parse(e.GetRawText());
            Assert.That(NostrEventVerifier.Verify(ev), Is.True, ev.Id);
            Assert.That(NostrEventVerifier.Verify(ev with { Content = ev.Content + "!" }), Is.False, "改ざんを検出できること");
            count++;
        }
        Assert.That(count, Is.GreaterThan(0));
    }

    [Test]
    public void 壊れたイベントは例外を出さずに捨てる()
    {
        foreach (var json in new[] { "{}", "[]", "1", "{\"id\":1,\"tags\":[]}", "{\"id\":\"a\",\"pubkey\":\"b\",\"created_at\":\"x\",\"kind\":1,\"tags\":[],\"content\":\"\",\"sig\":\"\"}" })
            Assert.That(TryParse(json, out _), Is.False, json);
        var bogus = Parse("{\"id\":\"zz\",\"pubkey\":\"b\",\"created_at\":1,\"kind\":1,\"tags\":[],\"content\":\"\",\"sig\":\"\"}");
        Assert.That(NostrEventVerifier.Verify(bogus), Is.False);
    }

    [Test]
    public void Npub変換はNIP19の例と一致する()
    {
        Assert.That(Bech32.ToNpub("7e7e9c42a91bfef19fa929e5fda1b72e0ebc1a4c1141673e2794234d86addf4e"),
            Is.EqualTo("npub10elfcs4fr0l0r8af98jlmgdh9c8tcxjvz9qkw038js35mp4dma8qzvjptg"));
    }

    [Test]
    public void 閲覧注意タグを読める()
    {
        var ev = new NostrEvent("", "", 0, 1, new[] { new[] { "content-warning", "ネタバレ" } }, "", "");
        Assert.That(ev.ContentWarning, Is.EqualTo("ネタバレ"));
    }
}