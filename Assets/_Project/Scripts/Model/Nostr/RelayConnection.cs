using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using R3;
using ZLogger;

namespace XmasNostr.Model.Nostr;

public enum RelayState { Connecting, Connected, Reconnecting, Stopped }

/// <summary>
/// 1リレー分の接続。閲覧専用なので送信するのは REQ / CLOSE だけで、EVENT を送る手段は持たない。
/// 切断時は指数バックオフで再接続する。
/// </summary>
public sealed class RelayConnection : IDisposable
{
    const string LiveSubscription = "xmas-live";
    const string OlderSubscription = "xmas-older";
    const string PingSubscription = "xmas-ping";
    const string ProfileSubscription = "xmas-profile-";
    const int InitialLimit = 60;
    const int MaxMessageBytes = 2 * 1024 * 1024;
    static readonly TimeSpan IdleBeforePing = TimeSpan.FromSeconds(60);
    static readonly TimeSpan PingTimeout = TimeSpan.FromSeconds(20);

    readonly ILogger logger;
    readonly SemaphoreSlim sendLock = new(1, 1);
    readonly ReactiveProperty<RelayState> state = new(RelayState.Connecting);
    readonly Subject<NostrEvent> events = new();
    ClientWebSocket socket;
    int profileRequests;

    public RelayConnection(Uri uri, ILogger logger)
    {
        Uri = uri;
        this.logger = logger;
    }

    public Uri Uri { get; }
    public ReadOnlyReactiveProperty<RelayState> State => state;

    /// <summary>受信した kind:1 と kind:0（未検証）。受信スレッドから流れる。</summary>
    public Observable<NostrEvent> Events => events;

    public async Task RunAsync(CancellationToken ct)
    {
        var failures = 0;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                state.Value = failures == 0 ? RelayState.Connecting : RelayState.Reconnecting;
                using var ws = new ClientWebSocket();
                using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    connectTimeout.CancelAfter(TimeSpan.FromSeconds(15));
                    await ws.ConnectAsync(Uri, connectTimeout.Token).ConfigureAwait(false);
                }
                socket = ws;
                state.Value = RelayState.Connected;
                failures = 0;
                logger.ZLogInformation($"connected {Uri}");
                await SendAsync($"[\"REQ\",\"{LiveSubscription}\",{{\"kinds\":[1],\"limit\":{InitialLimit}}}]", ct).ConfigureAwait(false);
                await ReceiveLoopAsync(ws, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.ZLogWarning($"{Uri} disconnected: {e.GetType().Name} {e.Message}");
            }
            finally
            {
                socket = null;
            }

            if (ct.IsCancellationRequested) break;
            failures++;
            state.Value = RelayState.Reconnecting;
            var delay = TimeSpan.FromSeconds(Math.Min(60, Math.Pow(2, Math.Min(failures, 6))));
            try { await Task.Delay(delay, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
        state.Value = RelayState.Stopped;
    }

    /// <summary>until より古い投稿を追加で要求する。</summary>
    public Task RequestOlderAsync(long until, int limit, CancellationToken ct) =>
        SendAsync($"[\"REQ\",\"{OlderSubscription}\",{{\"kinds\":[1],\"until\":{until},\"limit\":{limit}}}]", ct);

    /// <summary>投稿者のプロフィール (kind:0) を要求する。</summary>
    public Task RequestProfilesAsync(IReadOnlyList<string> pubKeys, CancellationToken ct) =>
        SendAsync(ProfileRequest(ProfileSubscription + Interlocked.Increment(ref profileRequests), pubKeys), ct);

    public static string ProfileRequest(string subscription, IReadOnlyList<string> pubKeys) =>
        $"[\"REQ\",\"{subscription}\",{{\"kinds\":[0],\"authors\":[\"{string.Join("\",\"", pubKeys)}\"],\"limit\":{pubKeys.Count}}}]";

    async Task SendAsync(string text, CancellationToken ct)
    {
        var ws = socket;
        if (ws is not { State: WebSocketState.Open }) return;
        await sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
        }
        finally
        {
            sendLock.Release();
        }
    }

    async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[32 * 1024];
        using var message = new MemoryStream();
        var pinged = false;
        var receive = ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
        while (true)
        {
            // 静かなだけなのか回線が死んでいるのかを、軽い REQ への応答で見分ける
            using (var timer = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                var idle = Task.Delay(pinged ? PingTimeout : IdleBeforePing, timer.Token);
                if (await Task.WhenAny(receive, idle).ConfigureAwait(false) == idle)
                {
                    ct.ThrowIfCancellationRequested();
                    if (pinged) throw new TimeoutException("no response from relay");
                    pinged = true;
                    await SendAsync($"[\"REQ\",\"{PingSubscription}\",{{\"kinds\":[1],\"limit\":1}}]", ct).ConfigureAwait(false);
                    continue;
                }
                timer.Cancel();
            }

            var result = await receive.ConfigureAwait(false);
            pinged = false;
            if (result.MessageType == WebSocketMessageType.Close) throw new WebSocketException("closed by relay");
            message.Write(buffer, 0, result.Count);
            if (message.Length > MaxMessageBytes) throw new InvalidDataException("message too large");
            if (result.EndOfMessage)
            {
                await HandleMessageAsync(new ReadOnlyMemory<byte>(message.GetBuffer(), 0, (int)message.Length), ct).ConfigureAwait(false);
                message.SetLength(0);
            }
            receive = ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
        }
    }

    async Task HandleMessageAsync(ReadOnlyMemory<byte> utf8, CancellationToken ct)
    {
        string closeSubscription = null;
        try
        {
            using var doc = JsonDocument.Parse(utf8);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 2) return;
            switch (root[0].GetString())
            {
                case "EVENT" when root.GetArrayLength() >= 3:
                    if (NostrEvent.TryParse(root[2], out var ev) && ev.Kind is 0 or 1) events.OnNext(ev);
                    break;
                case "EOSE":
                    var sub = root[1].GetString();
                    if (sub is OlderSubscription or PingSubscription || sub?.StartsWith(ProfileSubscription, StringComparison.Ordinal) == true) closeSubscription = sub;
                    break;
                case "CLOSED" when root[1].GetString() == LiveSubscription:
                    throw new WebSocketException("live subscription closed by relay");
                case "NOTICE":
                    logger.ZLogInformation($"NOTICE {Uri}: {root[1].ToString()}");
                    break;
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            logger.ZLogDebug($"ignored malformed message from {Uri}: {e.Message}");
        }
        if (closeSubscription != null) await SendAsync($"[\"CLOSE\",\"{closeSubscription}\"]", ct).ConfigureAwait(false);
    }

    public void Dispose()
    {
        socket?.Abort();
        events.Dispose();
        state.Dispose();
    }
}