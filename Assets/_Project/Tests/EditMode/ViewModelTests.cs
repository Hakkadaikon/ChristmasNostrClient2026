using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MessagePipe;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using R3;
using XmasNostr.Model.Nostr;
using XmasNostr.Model.Settings;
using XmasNostr.ViewModel;

namespace XmasNostr.Tests;

public class ViewModelTests
{
    sealed class FakeService : INostrTimelineService
    {
        public Subject<ReceivedNote> Subject { get; } = new();
        public List<long> OlderRequests { get; } = [];
        public IReadOnlyList<RelayConnection> Relays => [];
        public Observable<ReceivedNote> Notes => Subject;
        public Observable<Profile> Profiles => Observable.Empty<Profile>();
        public void Start() { }
        public Task RequestOlderAsync(long until) { OlderRequests.Add(until); return Task.CompletedTask; }
        public void Dispose() { }
    }

    sealed class FakeStore : ISettingsStore
    {
        public AppSettings Saved = new();
        public AppSettings Load() => Saved;
        public void Save(AppSettings settings) => Saved = settings;
    }

    sealed class Bus<T> : IPublisher<T>
    {
        public List<T> Sent { get; } = [];
        public void Publish(T message) => Sent.Add(message);
    }

    static ReceivedNote Note(string id, long at, string relay = "yabu.me", bool dup = false) =>
        new(new NostrEvent(id, new string('a', 64), at, 1, [], "本文" + id, ""), relay, dup);

    FakeService service;
    Bus<PostBlownAway> bus;
    TimelineViewModel timeline;

    [SetUp]
    public void SetUp()
    {
        service = new FakeService();
        bus = new Bus<PostBlownAway>();
        timeline = new TimelineViewModel(service, bus, TimeProvider.System);
    }

    [TearDown]
    public void TearDown() => timeline.Dispose();

    string Order()
    {
        List<string> ids = [];
        foreach (var p in timeline.Posts) ids.Add(p.Id);
        return string.Join(",", ids);
    }

    [Test]
    public void 新しい順に並び_重複はリレー名だけ追記する()
    {
        timeline.Receive(Note("a", 100));
        timeline.Receive(Note("c", 300));
        timeline.Receive(Note("b", 200));
        timeline.Receive(Note("b", 200, "relay-jp.nostr.wirednet.jp", true));
        Assert.That(Order(), Is.EqualTo("c,b,a"));
        Assert.That(timeline.Posts[1].Relays.CurrentValue, Is.EqualTo("yabu.me + wirednet"));
    }

    [Test]
    public void 吹き飛ばした投稿は再受信しても戻らず_復元で元の位置に戻る()
    {
        foreach (var (id, at) in (ReadOnlySpan<(string, long)>)[("a", 100), ("b", 200), ("c", 300)]) timeline.Receive(Note(id, at));
        Assert.That(timeline.BlowAway("b"), Is.True);
        Assert.That(timeline.BlowAway("b"), Is.False, "同じ投稿は二度吹き飛ばせない");
        timeline.Receive(Note("b", 200, "yabu.me", true));
        Assert.That(Order(), Is.EqualTo("c,a"));
        Assert.That(bus.Sent.Count, Is.EqualTo(1));

        timeline.RestoreCommand.Execute(Unit.Default);
        Assert.That(Order(), Is.EqualTo("c,b,a"));
        Assert.That(timeline.BlownCount.CurrentValue, Is.EqualTo(0));
    }

    [Test]
    public void 上限を超えたら古い投稿から消える_ただし過去を読んでいる間は消さない()
    {
        for (var i = 0; i < TimelineViewModel.MaxPosts + 5; i++) timeline.Receive(Note("n" + i, i));
        Assert.That(timeline.Posts.Count, Is.EqualTo(TimelineViewModel.MaxPosts));
        timeline.IsAtTop.Value = false;
        timeline.Receive(Note("new", 9999));
        Assert.That(timeline.Posts.Count, Is.EqualTo(TimelineViewModel.MaxPosts + 1));
    }

    [Test]
    public void 過去の取得は同じ位置で1度だけ()
    {
        timeline.Receive(Note("a", 100));
        timeline.RequestOlder();
        timeline.RequestOlder();
        Assert.That(service.OlderRequests, Is.EqualTo(new[] { 100L }));
    }

    static readonly string Alice = new('a', 64);

    [Test]
    public void プロフィールが届くまではnpubを出し_届いたら名前とアイコンに変わる()
    {
        timeline.Receive(Note("a", 100));
        timeline.Receive(Note("b", 200));
        Assert.That(timeline.Posts[0].AuthorName.CurrentValue, Does.StartWith("npub1"));
        Assert.That(timeline.Posts[0].PictureUrl.CurrentValue, Is.Null);
        timeline.ReceiveProfile(new Profile(Alice, 10, "アリス", "https://example.com/a.png"));
        foreach (var post in timeline.Posts)
        {
            Assert.That(post.AuthorName.CurrentValue, Is.EqualTo("アリス"));
            Assert.That(post.PictureUrl.CurrentValue, Is.EqualTo("https://example.com/a.png"));
        }
    }

    [Test]
    public void 後から届いた投稿にも_取得済みのプロフィールを使う()
    {
        timeline.ReceiveProfile(new Profile(Alice, 10, "アリス", null));
        timeline.Receive(Note("a", 100));
        Assert.That(timeline.Posts[0].AuthorName.CurrentValue, Is.EqualTo("アリス"));
    }

    [Test]
    public void 古いプロフィールで上書きしない()
    {
        timeline.Receive(Note("a", 100));
        timeline.ReceiveProfile(new Profile(Alice, 20, "新", null));
        timeline.ReceiveProfile(new Profile(Alice, 10, "旧", null));
        Assert.That(timeline.Posts[0].AuthorName.CurrentValue, Is.EqualTo("新"));
    }

    [Test]
    public void 名前の無いプロフィールではnpubのまま()
    {
        timeline.Receive(Note("a", 100));
        timeline.ReceiveProfile(new Profile(Alice, 10, null, "https://example.com/a.png"));
        Assert.That(timeline.Posts[0].AuthorName.CurrentValue, Does.StartWith("npub1"));
        Assert.That(timeline.Posts[0].PictureUrl.CurrentValue, Is.Not.Null);
    }

    [Test]
    public void 新しいプロフィールで名前が消えたらnpubに戻す()
    {
        timeline.Receive(Note("a", 100));
        timeline.ReceiveProfile(new Profile(Alice, 10, "アリス", null));
        timeline.ReceiveProfile(new Profile(Alice, 20, null, null));
        Assert.That(timeline.Posts[0].AuthorName.CurrentValue, Does.StartWith("npub1"));
    }

    [Test]
    public void 吹き飛ばした投稿も_戻したときには名前が付いている()
    {
        timeline.Receive(Note("a", 100));
        timeline.BlowAway("a");
        timeline.ReceiveProfile(new Profile(Alice, 10, "アリス", null));
        timeline.RestoreAll();
        Assert.That(timeline.Posts[0].AuthorName.CurrentValue, Is.EqualTo("アリス"));
    }

    [Test]
    public void 正拳突きを数え_100本ごとに通知し_終了時に保存する()
    {
        var store = new FakeStore { Saved = new AppSettings { TotalPunches = 98 } };
        var settings = new SettingsViewModel(store);
        var milestones = new Bus<PunchMilestone>();
        var karate = new KaratekaViewModel(settings, milestones);
        karate.RegisterPunch();
        Assert.That(milestones.Sent, Is.Empty);
        karate.RegisterPunch();
        Assert.That(milestones.Sent, Is.EqualTo(new[] { new PunchMilestone(100) }));
        settings.Dispose();
        Assert.That(store.Saved.TotalPunches, Is.EqualTo(100));
    }

    [Test]
    public void 突きの本数を0に戻せる()
    {
        using var settings = new SettingsViewModel(new FakeStore { Saved = new AppSettings { TotalPunches = 98 } });
        using var karate = new KaratekaViewModel(settings, new Bus<PunchMilestone>());
        karate.ResetCommand.Execute(Unit.Default);
        Assert.That(karate.PunchCount.CurrentValue, Is.EqualTo(0));
        karate.RegisterPunch();
        Assert.That(karate.PunchCount.CurrentValue, Is.EqualTo(1));
    }

    [TestCase(float.NaN, 0f)]
    [TestCase(-1f, 0f)]
    [TestCase(5f, 5f)]
    [TestCase(99f, 9f)]
    [TestCase(float.PositiveInfinity, 9f)]
    public void 範囲外の保存値は読み込み時に収める(float saved, float expected)
    {
        using var settings = new SettingsViewModel(new FakeStore { Saved = new AppSettings { RunSpeed = saved, TotalPunches = -3 } });
        Assert.That(settings.RunSpeed.Value, Is.EqualTo(expected));
        Assert.That((settings.RunSpeed.Min, settings.RunSpeed.Max), Is.EqualTo((0f, 9f)));
        Assert.That(settings.TotalPunches.Value, Is.EqualTo(0));
    }

    [Test]
    public void 設定はファイルに往復保存でき_壊れたファイルは初期値になる()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = System.IO.Path.Combine(dir, "settings.bin");
        try
        {
            var store = new SettingsStore(path, NullLogger<SettingsStore>.Instance);
            store.Save(new AppSettings { PunchesPerSecond = 7.5f, TotalPunches = 12345 });
            store.Save(new AppSettings { PunchesPerSecond = 8.5f, TotalPunches = 12346 });
            Assert.That(store.Load().PunchesPerSecond, Is.EqualTo(8.5f));
            Assert.That(store.Load().TotalPunches, Is.EqualTo(12346));
            System.IO.File.WriteAllBytes(path, [200, 1, 2]);
            Assert.That(store.Load().PunchesPerSecond, Is.EqualTo(new AppSettings().PunchesPerSecond));
        }
        finally
        {
            System.IO.Directory.Delete(dir, true);
        }
    }

    [Test]
    public void 本文の整形()
    {
        Assert.That(ContentFormatter.Format("  a\r\n\r\n\r\n\r\nb "), Is.EqualTo("a\n\nb"));
        Assert.That(ContentFormatter.Format("やあ nostr:npub10elfcs4fr0l0r8af98jlmgdh9c8tcxjvz9qkw038js35mp4dma8qzvjptg !"), Is.EqualTo("やあ @0elfcs… !"));
        Assert.That(ContentFormatter.Format(new string('x', ContentFormatter.MaxLength - 1) + "🎄🎄").Length, Is.EqualTo(ContentFormatter.MaxLength));
    }
}