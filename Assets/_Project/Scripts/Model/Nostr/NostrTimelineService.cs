using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using R3;
using ZLinq;
using ZLogger;

namespace XmasNostr.Model.Nostr;

/// <summary>検証済みの kind:1。同じ投稿が別リレーからも届いたら IsDuplicate=true で通知する。</summary>
public sealed record ReceivedNote(NostrEvent Event, string RelayHost, bool IsDuplicate);

public interface INostrTimelineService : IDisposable
{
    IReadOnlyList<RelayConnection> Relays { get; }
    /// <summary>受信スレッドから流れる。UI 側で ObserveOn すること。</summary>
    Observable<ReceivedNote> Notes { get; }
    /// <summary>投稿者のプロフィール。同じ人の分が複数届くことがある。受信スレッドから流れる。</summary>
    Observable<Profile> Profiles { get; }
    void Start();
    Task RequestOlderAsync(long until);
}

/// <summary>全リレーを束ね、重複排除と署名検証をして流す。投稿者のプロフィールもまとめて取り寄せる。</summary>
public sealed class NostrTimelineService : INostrTimelineService
{
    public static readonly Uri[] DefaultRelays =
    {
        new("wss://yabu.me"),
        new("wss://relay-jp.nostr.wirednet.jp"),
    };

    const int MaxSeen = 20000;
    static readonly TimeSpan ProfileInterval = TimeSpan.FromMilliseconds(400);
    static readonly TimeSpan MaxFuture = TimeSpan.FromMinutes(5);

    readonly ILogger<NostrTimelineService> logger;
    readonly RelayConnection[] relays;
    readonly CancellationTokenSource cts = new();
    readonly object gate = new();
    readonly HashSet<string> seen = new();
    readonly Queue<string> seenOrder = new();
    readonly Subject<ReceivedNote> notes = new();
    readonly Subject<Profile> profiles = new();
    readonly ProfileRequestQueue profileQueue = new();
    readonly CompositeDisposable subscriptions = new();
    bool started, disposed;

    public NostrTimelineService(ILogger<NostrTimelineService> logger)
    {
        this.logger = logger;
        relays = DefaultRelays.AsValueEnumerable().Select(x => new RelayConnection(x, logger)).ToArray();
    }

    public IReadOnlyList<RelayConnection> Relays => relays;
    public Observable<ReceivedNote> Notes => notes;
    public Observable<Profile> Profiles => profiles;

    public void Start()
    {
        if (started) return;
        started = true;
        foreach (var relay in relays)
        {
            var host = relay.Uri.Host;
            relay.Events.Subscribe(ev => OnEvent(ev, host)).AddTo(subscriptions);
            _ = Task.Run(() => relay.RunAsync(cts.Token));
        }
        _ = Task.Run(() => RequestProfilesAsync(cts.Token));
    }

    async Task RequestProfilesAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(ProfileInterval, ct).ConfigureAwait(false);
                if (!relays.AsValueEnumerable().Any(x => x.State.CurrentValue == RelayState.Connected)) continue;
                var batch = profileQueue.Take(DateTimeOffset.UtcNow);
                if (batch.Count == 0) continue;
                await Task.WhenAll(relays.AsValueEnumerable().Select(x => x.RequestProfilesAsync(batch, ct)).ToArray()).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.ZLogWarning($"profile request failed: {e.GetType().Name} {e.Message}"); // 返事が無い分は後で聞き直す
            }
        }
    }

    public Task RequestOlderAsync(long until) =>
        Task.WhenAll(relays.AsValueEnumerable().Select(x => x.RequestOlderAsync(until, 40, cts.Token)).ToArray());

    void OnEvent(NostrEvent ev, string host)
    {
        bool known;
        lock (gate) known = seen.Contains(ev.Id);
        if (ev.Kind == 0 && (known || !profileQueue.IsKnown(ev.PubKey))) return;

        if (!known)
        {
            if (ev.CreatedAt > DateTimeOffset.UtcNow.Add(MaxFuture).ToUnixTimeSeconds()) return;
            if (!NostrEventVerifier.Verify(ev))
            {
                logger.ZLogWarning($"invalid signature from {host}: {ev.Id}");
                return;
            }
        }

        lock (gate)
        {
            if (disposed) return;
            var duplicate = !seen.Add(ev.Id); // 検証中にもう一方のリレーから届いた場合もここで拾う
            if (!duplicate)
            {
                seenOrder.Enqueue(ev.Id);
                if (seenOrder.Count > MaxSeen) seen.Remove(seenOrder.Dequeue());
            }
            if (ev.Kind == 0)
            {
                if (duplicate || !Profile.TryParse(ev, out var profile)) return;
                profileQueue.Answered(ev.PubKey);
                profiles.OnNext(profile);
                return;
            }
            profileQueue.Add(ev.PubKey);
            notes.OnNext(new ReceivedNote(ev, host, duplicate));
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }
        cts.Cancel();
        subscriptions.Dispose();
        foreach (var relay in relays) relay.Dispose();
        notes.Dispose();
        profiles.Dispose();
    }
}