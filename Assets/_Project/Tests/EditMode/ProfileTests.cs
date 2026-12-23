using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SkiaSharp;
using XmasNostr.Model.Images;
using XmasNostr.Model.Nostr;

namespace XmasNostr.Tests;

public class ProfileTests
{
    static readonly string Alice = new('a', 64);

    static Profile Parse(string content, int kind = 0) =>
        Profile.TryParse(new NostrEvent("", Alice, 100, kind, [], content, ""), out var p) ? p : null;

    [Test]
    public void 表示名を優先し_無ければ名前を使う()
    {
        Assert.That(Parse("""{"name":"alice","display_name":"アリス🎄"}""").Name, Is.EqualTo("アリス🎄"));
        Assert.That(Parse("""{"name":"alice","displayName":"旧式"}""").Name, Is.EqualTo("旧式"));
        Assert.That(Parse("""{"name":"alice","display_name":"  "}""").Name, Is.EqualTo("alice"));
        Assert.That(Parse("""{"name":"alice","display_name":null}""").Name, Is.EqualTo("alice"));
        Assert.That(Parse("""{"about":"x"}""").Name, Is.Null);
    }

    [Test]
    public void 名前の改行や書字方向の制御文字は取り除き_長すぎる名前は切る()
    {
        Assert.That(Parse("""{"name":"a\nb\u202Ec\u0000"}""").Name, Is.EqualTo("a bc"));
        var name = Parse($$"""{"name":"{{new string('x', Profile.MaxNameLength - 1)}}🎄🎄"}""").Name;
        Assert.That(name.Length, Is.LessThanOrEqualTo(Profile.MaxNameLength));
        Assert.That(char.IsHighSurrogate(name[^1]), Is.False, "絵文字の途中で切らない");
    }

    [Test]
    public void 家族絵文字をつなぐ文字は残す() =>
        Assert.That(Parse("""{"name":"👨\u200D👩"}""").Name, Is.EqualTo("👨\u200D👩"));

    [Test]
    public void 壊れたプロフィールは例外を出さずに捨てる()
    {
        foreach (var json in (ReadOnlySpan<string>)["", "[]", "1", "{", "null"]) Assert.That(Parse(json), Is.Null, json);
        Assert.That(Parse("""{"name":"a"}""", 1), Is.Null, "kind:0 以外");
        var odd = Parse("""{"name":5,"picture":[1]}""");
        Assert.That((odd.Name, odd.PictureUrl), Is.EqualTo(((string)null, (string)null)));
    }

    [Test]
    public void 知らない項目は入れ子ごと読み飛ばし_同じ項目は後のものを使う()
    {
        Assert.That(Parse("""{"x":{"name":["z"]},"name":"a","name":"b","y":[{"name":"z"}]}""").Name, Is.EqualTo("b"));
        Assert.That(Parse("""{"name":"a","name":{"name":"z"}}""").Name, Is.Null, "後のものが文字列でなければ無いのと同じ");
    }

    [TestCase("https://example.com/a.png", true)]
    [TestCase("  https://example.com/a.webp?x=1 ", true)]
    [TestCase("http://example.com/a.png", false)]
    [TestCase("https://localhost/a.png", false)]
    [TestCase("https://192.168.0.1/a.png", false)]
    [TestCase("https://[::1]/a.png", false)]
    [TestCase("https://nas.local/a.png", false)]
    [TestCase("https://router/a.png", false)]
    [TestCase("https://user:pass@example.com/a.png", false)]
    [TestCase("file:///C:/a.png", false)]
    [TestCase("data:image/png;base64,AAAA", false)]
    [TestCase("a.png", false)]
    public void 画像は外部のhttpsだけを使う(string url, bool ok) =>
        Assert.That(Parse($$"""{"picture":{{JsonSerializer.Serialize(url)}}}""").PictureUrl, ok ? Is.EqualTo(url.Trim()) : Is.Null);
}

public class ProfileRequestQueueTests
{
    static readonly DateTimeOffset T0 = DateTimeOffset.FromUnixTimeSeconds(1000);
    ProfileRequestQueue queue;

    [SetUp]
    public void SetUp() => queue = new ProfileRequestQueue();

    [Test]
    public void 同じ人は一度だけ問い合わせる()
    {
        queue.Add("a"); queue.Add("b"); queue.Add("a");
        Assert.That(queue.Take(T0), Is.EqualTo(new[] { "a", "b" }));
        queue.Add("a");
        Assert.That(queue.Take(T0), Is.Empty);
    }

    [Test]
    public void 一度に問い合わせる人数を抑え_残りは次に回す()
    {
        for (var i = 0; i < ProfileRequestQueue.BatchSize + 3; i++) queue.Add("p" + i);
        Assert.That(queue.Take(T0).Count, Is.EqualTo(ProfileRequestQueue.BatchSize));
        Assert.That(queue.Take(T0).Count, Is.EqualTo(3));
    }

    [Test]
    public void 返事が無ければ間を空けて聞き直し_やがて諦める()
    {
        queue.Add("a");
        var asked = 0;
        for (var t = 0; t < 600; t++) asked += queue.Take(T0.AddSeconds(t)).Count;
        Assert.That(asked, Is.EqualTo(ProfileRequestQueue.MaxAttempts));
    }

    [Test]
    public void 返事があれば聞き直さない()
    {
        queue.Add("a");
        queue.Take(T0);
        queue.Answered("a");
        Assert.That(queue.Take(T0.AddHours(1)), Is.Empty);
    }

    [Test]
    public void 問い合わせていない人の返事は受け付けない()
    {
        queue.Add("a");
        Assert.That(queue.IsKnown("a"), Is.True);
        Assert.That(queue.IsKnown("z"), Is.False);
    }

    [Test]
    public void 要求の文面はNIP01どおり()
    {
        using var doc = JsonDocument.Parse(RelayConnection.ProfileRequest("s1", ["aa", "bb"]));
        Assert.That(doc.RootElement[0].GetString(), Is.EqualTo("REQ"));
        Assert.That(doc.RootElement[1].GetString(), Is.EqualTo("s1"));
        Assert.That(doc.RootElement[2].GetRawText(), Is.EqualTo("""{"kinds":[0],"authors":["aa","bb"],"limit":2}"""));
    }
}

public class ImageTests
{
    sealed class FakeWeb : HttpMessageHandler
    {
        public Func<Uri, HttpResponseMessage> Reply;
        public List<string> Asked { get; } = [];
        public string Headers;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri.AbsoluteUri);
            Headers = request.Headers.ToString().Replace(" ", "").Replace("\r", "");
            return Task.FromResult(Reply(request.RequestUri));
        }
    }

    static HttpResponseMessage Ok(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
    static HttpResponseMessage Redirect(string to)
    {
        var r = new HttpResponseMessage(HttpStatusCode.Found) { Content = new ByteArrayContent([]) };
        r.Headers.Location = new Uri(to, UriKind.RelativeOrAbsolute);
        return r;
    }

    static byte[] Fetch(FakeWeb web, string url = "https://example.com/a")
    {
        using var fetcher = new ImageFetcher(web);
        return Task.Run(() => fetcher.FetchAsync(url, CancellationToken.None)).GetAwaiter().GetResult();
    }

    [Test]
    public void 画像を取得できる_転送にも従う()
    {
        var web = new FakeWeb { Reply = u => u.AbsolutePath == "/a" ? Redirect("/b") : Ok([1, 2]) };
        Assert.That(Fetch(web), Is.EqualTo(new byte[] { 1, 2 }));
        Assert.That(web.Asked, Is.EqualTo(new[] { "https://example.com/a", "https://example.com/b" }));
    }

    [Test]
    public void 名乗りと読める形式だけを伝える()
    {
        var web = new FakeWeb { Reply = _ => Ok([1]) };
        Fetch(web);
        Assert.That(web.Headers, Does.Contain("User-Agent:Mozilla/5.0(compatible)\n"));
        Assert.That(web.Headers, Does.Contain("Accept:image/webp,image/png,image/jpeg,image/gif;q=0.9\n"));
    }

    [Test]
    public void 内部への転送には従わない()
    {
        var web = new FakeWeb { Reply = _ => Redirect("http://192.168.0.1/admin") };
        Assert.That(Fetch(web), Is.Null);
        Assert.That(web.Asked.Count, Is.EqualTo(1));
    }

    [Test]
    public void 転送の繰り返しは打ち切る()
    {
        var web = new FakeWeb { Reply = _ => Redirect("https://example.com/a") };
        Assert.That(Fetch(web), Is.Null);
        Assert.That(web.Asked.Count, Is.LessThan(8));
    }

    [Test]
    public void 大きすぎる画像や失敗はnull()
    {
        Assert.That(Fetch(new FakeWeb { Reply = _ => Ok(new byte[ImageFetcher.MaxBytes + 1]) }), Is.Null);
        Assert.That(Fetch(new FakeWeb { Reply = _ => new HttpResponseMessage(HttpStatusCode.NotFound) }), Is.Null);
        Assert.That(Fetch(new FakeWeb { Reply = _ => throw new HttpRequestException("x") }), Is.Null);
    }

    static byte[] Encode(int w, int h, SKEncodedImageFormat format, Action<SKCanvas> draw)
    {
        using var bitmap = new SKBitmap(w, h);
        using (var canvas = new SKCanvas(bitmap)) draw(canvas);
        using var data = bitmap.Encode(format, 100);
        return data.ToArray();
    }

    static (byte r, byte g, byte b, byte a) Pixel(byte[] rgba, int x, int y)
    {
        var i = (y * AvatarDecoder.Size + x) * 4;
        return (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]);
    }

    [TestCase(SKEncodedImageFormat.Png)]
    [TestCase(SKEncodedImageFormat.Jpeg)]
    [TestCase(SKEncodedImageFormat.Webp)]
    public void 横長の画像は中央を正方形に切り抜く(SKEncodedImageFormat format)
    {
        // 左右の端が青、中央の正方形は上が赤・下が緑
        var rgba = AvatarDecoder.Decode(Encode(400, 200, format, c =>
        {
            c.Clear(SKColors.Blue);
            using var paint = new SKPaint { Color = SKColors.Red };
            c.DrawRect(100, 0, 200, 100, paint);
            paint.Color = new SKColor(0, 255, 0);
            c.DrawRect(100, 100, 200, 100, paint);
        }));
        Assert.That(rgba.Length, Is.EqualTo(AvatarDecoder.Size * AvatarDecoder.Size * 4));
        // Unity のテクスチャは下の行から並ぶ
        var bottom = Pixel(rgba, AvatarDecoder.Size / 2, 8);
        var top = Pixel(rgba, 6, AvatarDecoder.Size - 8);
        Assert.That(bottom.g > 200 && bottom.r < 60 && bottom.b < 60, Is.True, $"下 {bottom}");
        Assert.That(top.r > 200 && top.g < 60 && top.b < 60, Is.True, $"上の左端 {top}");
    }

    [Test]
    public void スマートフォンの写真の向きを直す()
    {
        var jpeg = Encode(64, 64, SKEncodedImageFormat.Jpeg, c =>
        {
            c.Clear(new SKColor(0, 255, 0));
            using var paint = new SKPaint { Color = SKColors.Red };
            c.DrawRect(0, 0, 32, 64, paint); // 左が赤
        });
        // 向き=6（時計回りに90度回して表示する）を差し込む。左が上に来る
        byte[] exif = [0xFF, 0xE1, 0, 0x22, 0x45, 0x78, 0x69, 0x66, 0, 0, 0x4D, 0x4D, 0, 0x2A, 0, 0, 0, 8, 0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0, 0, 0, 0, 0];
        var rgba = AvatarDecoder.Decode([.. jpeg[..2], .. exif, .. jpeg[2..]]);
        Assert.That(Pixel(rgba, 20, AvatarDecoder.Size - 20).r, Is.GreaterThan(200), "上が赤");
        Assert.That(Pixel(rgba, 20, 20).g, Is.GreaterThan(200), "下が緑");
    }

    [Test]
    public void 透明な部分は白で埋める()
    {
        var rgba = AvatarDecoder.Decode(Encode(64, 64, SKEncodedImageFormat.Png, c => c.Clear(SKColors.Transparent)));
        Assert.That(Pixel(rgba, 5, 5), Is.EqualTo(((byte)255, (byte)255, (byte)255, (byte)255)));
    }

    [Test]
    public void 画像でないものや途中で切れたものでも例外を出さない()
    {
        Assert.That(AvatarDecoder.Decode(null), Is.Null);
        Assert.That(AvatarDecoder.Decode([]), Is.Null);
        Assert.That(AvatarDecoder.Decode("<html>404</html>"u8.ToArray()), Is.Null);
        var png = Encode(64, 64, SKEncodedImageFormat.Png, c => c.Clear(SKColors.Red));
        Assert.DoesNotThrow(() => AvatarDecoder.Decode(png[..(png.Length / 2)]));
    }

    [Test]
    public void 展開すると巨大になる画像は読まない()
    {
        // 小さなPNGの見出しだけを 60000x60000 に書き換える
        var png = Encode(8, 8, SKEncodedImageFormat.Png, c => c.Clear(SKColors.Red));
        foreach (var at in (ReadOnlySpan<int>)[16, 20]) { png[at] = 0; png[at + 1] = 0; png[at + 2] = 0xEA; png[at + 3] = 0x60; }
        Assert.That(AvatarDecoder.Decode(png), Is.Null);
    }
}