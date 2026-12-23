using System;
using System.Collections.Generic;
using System.Threading;
using MessagePipe;
using ObservableCollections;
using R3;
using XmasNostr.Model.Nostr;

namespace XmasNostr.ViewModel;

/// <summary>タイムライン。Posts は新しい順。メインスレッドからのみ触る。</summary>
public sealed class TimelineViewModel : IDisposable
{
    public const int MaxPosts = 400;

    readonly INostrTimelineService service;
    readonly IPublisher<PostBlownAway> blownPublisher;
    readonly TimeProvider clock;
    readonly CompositeDisposable disposables = new();
    readonly Dictionary<string, PostViewModel> byId = [];
    readonly List<PostViewModel> blown = [];
    readonly Dictionary<string, Profile> profiles = [];
    readonly ReactiveProperty<int> blownCount = new(0);
    readonly ReactiveProperty<int> postCount = new(0);
    long lastOlderRequest = long.MaxValue;

    public TimelineViewModel(INostrTimelineService service, IPublisher<PostBlownAway> blownPublisher, TimeProvider clock)
    {
        this.service = service;
        this.blownPublisher = blownPublisher;
        this.clock = clock;

        var notes = SynchronizationContext.Current is { } context ? service.Notes.ObserveOn(context) : service.Notes;
        notes.Subscribe(Receive).AddTo(disposables);
        var profileUpdates = SynchronizationContext.Current is { } ui ? service.Profiles.ObserveOn(ui) : service.Profiles;
        profileUpdates.Subscribe(ReceiveProfile).AddTo(disposables);

        RestoreCommand = blownCount.Select(x => x > 0).ToReactiveCommand<Unit>();
        RestoreCommand.Subscribe(this, static (_, self) => self.RestoreAll()).AddTo(disposables);
        RestoreCommand.AddTo(disposables);
    }

    public ObservableList<PostViewModel> Posts { get; } = new();
    public ReadOnlyReactiveProperty<int> BlownCount => blownCount;
    public ReadOnlyReactiveProperty<int> PostCount => postCount;

    /// <summary>View が一番上を表示しているか。過去を読んでいる間は古い投稿を切り捨てない。</summary>
    public ReactiveProperty<bool> IsAtTop { get; } = new(true);

    public ReactiveCommand<Unit> RestoreCommand { get; }

    public void Receive(ReceivedNote note)
    {
        if (byId.TryGetValue(note.Event.Id, out var existing))
        {
            existing.AddRelay(note.RelayHost);
            return;
        }
        if (note.IsDuplicate) return; // 既に切り捨てた古い投稿

        var post = new PostViewModel(note.Event, note.RelayHost, clock.GetUtcNow());
        if (profiles.TryGetValue(post.PubKey, out var profile)) post.Apply(profile);
        byId.Add(post.Id, post);
        Insert(post);
        if (IsAtTop.Value) TrimOldest();
        postCount.Value = Posts.Count;
    }

    public void ReceiveProfile(Profile profile)
    {
        if (profiles.TryGetValue(profile.PubKey, out var current) && current.CreatedAt >= profile.CreatedAt) return;
        profiles[profile.PubKey] = profile;
        foreach (var post in byId.Values)
            if (post.PubKey == profile.PubKey) post.Apply(profile);
    }

    /// <summary>雪玉が命中した投稿をタイムラインから消す。</summary>
    public bool BlowAway(string postId)
    {
        if (!byId.TryGetValue(postId, out var post) || !Posts.Remove(post)) return false;
        blown.Add(post);
        blownCount.Value = blown.Count;
        postCount.Value = Posts.Count;
        blownPublisher.Publish(new PostBlownAway(postId, blown.Count));
        return true;
    }

    public void RestoreAll()
    {
        foreach (var post in blown) Insert(post);
        blown.Clear();
        blownCount.Value = 0;
        postCount.Value = Posts.Count;
    }

    /// <summary>一番下まで来たら過去の投稿を要求する（同じ位置では1度だけ）。</summary>
    public void RequestOlder()
    {
        if (Posts.Count == 0 || Posts.Count >= MaxPosts) return;
        var oldest = Posts[^1].CreatedAtUnix;
        if (oldest >= lastOlderRequest) return;
        lastOlderRequest = oldest;
        _ = service.RequestOlderAsync(oldest);
    }

    public void RefreshTimes()
    {
        var now = clock.GetUtcNow();
        foreach (var post in Posts) post.RefreshTime(now);
    }

    void Insert(PostViewModel post)
    {
        int lo = 0, hi = Posts.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (Compare(Posts[mid], post) < 0) lo = mid + 1;
            else hi = mid;
        }
        Posts.Insert(lo, post);
    }

    // 新しい順、同時刻はID順（NIP-01）
    static int Compare(PostViewModel a, PostViewModel b)
    {
        var c = b.CreatedAtUnix.CompareTo(a.CreatedAtUnix);
        return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
    }

    void TrimOldest()
    {
        while (Posts.Count > MaxPosts)
        {
            byId.Remove(Posts[^1].Id);
            Posts.RemoveAt(Posts.Count - 1);
        }
    }

    public void Dispose() => disposables.Dispose();
}