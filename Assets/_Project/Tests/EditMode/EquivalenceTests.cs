using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using XmasNostr.Model.Nostr;
using XmasNostr.ViewModel;

namespace XmasNostr.Tests;

/// <summary>速く書き直した実装が、素直に書いた実装（このファイルの Reference）と同じ結果になることを確かめる。</summary>
public class EquivalenceTests
{
    const int Rounds = 3000;

    static class Reference
    {
        static readonly Regex NostrReference = new(@"nostr:(npub|nprofile|note|nevent|naddr)1([02-9ac-hj-np-z]{6})[02-9ac-hj-np-z]*");
        static readonly Regex BlankLines = new(@"\n{3,}");

        public static string Format(string content)
        {
            var text = content.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            text = NostrReference.Replace(text, m => m.Groups[1].Value is "npub" or "nprofile"
                ? $"@{m.Groups[2].Value}…"
                : $"[引用:{m.Groups[2].Value}…]");
            text = BlankLines.Replace(text, "\n\n");
            if (text.Length > ContentFormatter.MaxLength)
            {
                var end = char.IsHighSurrogate(text[ContentFormatter.MaxLength - 1]) ? ContentFormatter.MaxLength - 1 : ContentFormatter.MaxLength;
                text = text[..end] + "…";
            }
            return text.Length == 0 ? "（本文なし）" : text;
        }

        public static string Npub(string hex)
        {
            const string charset = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";
            uint[] generator = { 0x3b6a57b2, 0x26508e6d, 0x1ea119fa, 0x3d4233dd, 0x2a1462b3 };
            var values = new List<byte>();
            int acc = 0, bits = 0;
            for (var i = 0; i < hex.Length; i += 2)
            {
                acc = (acc << 8 | Convert.ToByte(hex.Substring(i, 2), 16)) & 0xfff;
                bits += 8;
                while (bits >= 5) { bits -= 5; values.Add((byte)(acc >> bits & 31)); }
            }
            if (bits > 0) values.Add((byte)(acc << (5 - bits) & 31));
            var check = new List<byte>();
            foreach (var c in "npub") check.Add((byte)(c >> 5));
            check.Add(0);
            foreach (var c in "npub") check.Add((byte)(c & 31));
            check.AddRange(values);
            check.AddRange(new byte[6]);
            uint chk = 1;
            foreach (var v in check)
            {
                var top = chk >> 25;
                chk = (chk & 0x1ffffff) << 5 ^ v;
                for (var i = 0; i < 5; i++) if ((top >> i & 1) != 0) chk ^= generator[i];
            }
            chk ^= 1;
            var sb = new StringBuilder("npub1");
            foreach (var v in values) sb.Append(charset[v]);
            for (var i = 0; i < 6; i++) sb.Append(charset[(int)(chk >> 5 * (5 - i) & 31)]);
            return sb.ToString();
        }

        public static byte[] ComputeId(NostrEvent ev, bool escapeControlChars)
        {
            var sb = new StringBuilder("[0,");
            Append(sb, ev.PubKey, escapeControlChars);
            sb.Append(',').Append(ev.CreatedAt.ToString(CultureInfo.InvariantCulture));
            sb.Append(',').Append(ev.Kind.ToString(CultureInfo.InvariantCulture)).Append(",[");
            for (var i = 0; i < ev.Tags.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('[');
                for (var j = 0; j < ev.Tags[i].Length; j++)
                {
                    if (j > 0) sb.Append(',');
                    Append(sb, ev.Tags[i][j], escapeControlChars);
                }
                sb.Append(']');
            }
            sb.Append("],");
            Append(sb, ev.Content, escapeControlChars);
            sb.Append(']');
            using var sha = SHA256.Create();
            return sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        static void Append(StringBuilder sb, string value, bool escapeControlChars)
        {
            sb.Append('"');
            foreach (var c in value)
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (escapeControlChars && c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            sb.Append('"');
        }
    }

    // 境目を突きやすい断片だけを組み合わせる
    static readonly string[] Pieces =
    {
        "\r\n", "\n", "\r", "\n\n\n", " ", "　", "\t", "a", "雪", "🎄", "\"", "\\", "\b", "\f", "\u0001", "\u001f", "\u007f", "\u2028", "\ud83c", "\udf84",
        "nostr:", "nostr:npub1", "nostr:npub10elfcs4f", "nostr:nprofile1qqsw3", "nostr:note1abcde", "nostr:note1acdefgh", "nostr:nevent1qqqqqqq", "nostr:naddr1023456b", "npub1", "1", "b", "nnostr:npub1qqqqqq",
        "あいうえおかきくけこさしすせそ", "The quick brown fox",
    };

    static string RandomText(Random random, int maxPieces)
    {
        var sb = new StringBuilder();
        for (var i = random.Next(maxPieces); i > 0; i--) sb.Append(Pieces[random.Next(Pieces.Length)]);
        return sb.ToString();
    }

    [Test]
    public void 本文の整形()
    {
        var random = new Random(1);
        for (var i = 0; i < Rounds; i++)
        {
            var text = RandomText(random, i % 10 == 0 ? 400 : 14);
            Assert.That(ContentFormatter.Format(text), Is.EqualTo(Reference.Format(text)), Uri.EscapeDataString(text.Replace("\ud83c", "H").Replace("\udf84", "L")));
        }
    }

    [Test]
    public void 長さの上限ちょうどの前後([Range(-3, 3)] int offset, [Values("x", "🎄", "\n\n\n", "nostr:note1acdefgh")] string tail)
    {
        var text = new string('a', ContentFormatter.MaxLength + offset) + tail + tail;
        Assert.That(ContentFormatter.Format(text), Is.EqualTo(Reference.Format(text)));
    }

    [Test]
    public void Npubへの変換()
    {
        var random = new Random(2);
        var bytes = new byte[32];
        for (var i = 0; i < Rounds; i++)
        {
            random.NextBytes(bytes);
            var hex = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            Assert.That(Bech32.ToNpub(hex), Is.EqualTo(Reference.Npub(hex)));
        }
        foreach (var bad in new[] { "", "xyz", new string('g', 64), new string('A', 64), new string('a', 63), new string('\u0161', 64) })
            Assert.That(Bech32.ToNpub(bad), Is.EqualTo(bad), "公開鍵でなければそのまま返す");
    }

    [Test]
    public void イベントIDの計算([Values] bool escapeControlChars)
    {
        var random = new Random(3);
        for (var i = 0; i < Rounds; i++)
        {
            var tags = new string[random.Next(4)][];
            for (var t = 0; t < tags.Length; t++)
            {
                tags[t] = new string[random.Next(4)];
                for (var k = 0; k < tags[t].Length; k++) tags[t][k] = RandomText(random, 4);
            }
            var ev = new NostrEvent("", RandomText(random, 3), i % 3 == 0 ? long.MinValue + i : i * 7919L, random.Next(-5, 40000), tags, RandomText(random, i % 50 == 0 ? 2000 : 12), "");
            Assert.That(NostrEventVerifier.ComputeId(ev, escapeControlChars), Is.EqualTo(Reference.ComputeId(ev, escapeControlChars)));
        }
    }

    [TestCase(9.9, "たった今")]
    [TestCase(-100, "たった今")]
    [TestCase(10, "10秒前")]
    [TestCase(59.9, "59秒前")]
    [TestCase(60, "1分前")]
    [TestCase(3599, "59分前")]
    [TestCase(3600, "1時間前")]
    [TestCase(86399, "23時間前")]
    public void 経過時間の表示(double seconds, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        Assert.That(ContentFormatter.RelativeTime(now.AddSeconds(-seconds), now), Is.EqualTo(expected));
    }
}

public class RelayMessageTests
{
    const string Event = "{\"id\":\"i\",\"pubkey\":\"p\",\"created_at\":5,\"kind\":1,\"tags\":[[\"e\",\"x\"],[],[null]],\"content\":\"雪\\n\\ud83c\\udf84\",\"sig\":\"s\"}";

    static bool Read(string json, out RelayMessage message) => RelayMessage.TryRead(Encoding.UTF8.GetBytes(json), out message);

    [Test]
    public void 投稿を読める()
    {
        Assert.That(Read("[\"EVENT\",\"sub\"," + Event + "]", out var m), Is.True);
        Assert.That((m.Type, m.Subscription), Is.EqualTo((RelayMessageType.Event, "sub")));
        var ev = m.Event;
        Assert.That((ev.Id, ev.PubKey, ev.CreatedAt, ev.Kind, ev.Content, ev.Sig), Is.EqualTo(("i", "p", 5L, 1, "雪\n🎄", "s")));
        Assert.That(ev.Tags, Is.EqualTo(new[] { new[] { "e", "x" }, new string[0], new[] { "" } }));
    }

    [Test]
    public void 知らない項目は読み飛ばし_同じ項目は後のものを使う()
    {
        var json = Event.Replace("\"kind\":1", "\"extra\":{\"id\":[1,{\"kind\":9}]},\"kind\":7,\"kind\":1");
        Assert.That(Read(" [ \"EVENT\" , \"sub\" , " + json + " , 1 ] ", out var m), Is.True);
        Assert.That(m.Event.Kind, Is.EqualTo(1));
    }

    [Test]
    public void 投稿以外の通知も読める()
    {
        Assert.That(Read("[\"EOSE\",\"xmas-older\"]", out var m), Is.True);
        Assert.That((m.Type, m.Subscription), Is.EqualTo((RelayMessageType.Eose, "xmas-older")));
        Assert.That(Read("[\"CLOSED\",\"xmas-live\",\"error: x\"]", out m), Is.True);
        Assert.That((m.Type, m.Subscription), Is.EqualTo((RelayMessageType.Closed, "xmas-live")));
        Assert.That(Read("[\"NOTICE\",\"やあ\"]", out m), Is.True);
        Assert.That((m.Type, m.Text), Is.EqualTo((RelayMessageType.Notice, "やあ")));
    }

    [Test]
    public void 壊れた通知は例外を出さずに捨てる()
    {
        var broken = new List<string>
        {
            "", " ", "{}", "1", "null", "[]", "[\"EVENT\"]", "[\"EVENT\",\"s\"]", "[\"EVENT\",\"s\",1]", "[\"EVENT\",\"s\",{}]", "[\"EVENT\",\"s\",[]]", "[\"EOSE\"]", "[\"EOSE\",1]", "[1,2]", "[null,\"s\"]", "[\"OK\",\"x\",true]",
            "[\"EVENT\",\"s\"," + Event, "[\"EVENT\",\"s\"," + Event + "] x",
            "[\"EVENT\",\"s\"," + Event.Replace("\\ud83c\\udf84", "\\ud83c") + "]",
            "[\"EVENT\",\"s\"," + new string('[', 100) + new string(']', 100) + "]",
        };
        foreach (var (from, to) in new[] { ("\"kind\":1", "\"kind\":\"1\""), ("\"kind\":1", "\"kind\":1.5"), ("\"kind\":1", "\"kind\":99999999999"), ("\"created_at\":5", "\"created_at\":null"), ("\"sig\":\"s\"", "\"x\":0"), ("\"content\":", "\"content\":1,\"y\":"), ("[[\"e\",\"x\"],[],[null]]", "[1]"), ("[[\"e\",\"x\"],[],[null]]", "[[1]]"), ("[[\"e\",\"x\"],[],[null]]", "{}") })
            broken.Add("[\"EVENT\",\"s\"," + Event.Replace(from, to) + "]");
        foreach (var json in broken) Assert.That(Read(json, out _), Is.False, json);
        Assert.That(RelayMessage.TryRead(new byte[] { (byte)'[', (byte)'"', 0xff, 0xfe }, out _), Is.False);
    }
}

public class IdleMonitorTests
{
    [Test]
    public void 静かになったら確かめ_返事が無ければ切断する()
    {
        var monitor = new IdleMonitor(0);
        Assert.That(monitor.Check(59), Is.EqualTo(IdleAction.None));
        Assert.That(monitor.Check(60), Is.EqualTo(IdleAction.Ping));
        Assert.That(monitor.Check(79), Is.EqualTo(IdleAction.None), "確認は一度だけ送る");
        Assert.That(monitor.Check(80), Is.EqualTo(IdleAction.Disconnect));
    }

    [Test]
    public void 返事があれば数え直す()
    {
        var monitor = new IdleMonitor(0);
        monitor.Check(60);
        monitor.Received(70);
        Assert.That(monitor.Check(100), Is.EqualTo(IdleAction.None));
        Assert.That(monitor.Check(130), Is.EqualTo(IdleAction.Ping));
    }
}
