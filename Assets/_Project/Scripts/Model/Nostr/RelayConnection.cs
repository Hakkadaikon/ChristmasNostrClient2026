using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using R3;

namespace XmasNostr.Model.Nostr;

public enum RelayState { Connecting, Connected, Reconnecting, Stopped }

/// <summary>
/// 1リレー分の接続。閲覧専用なので送信するのは REQ / CLOSE だけで、EVENT を送る手段は持たない。
/// 切断時は指数バックオフで再接続する。
/// </summary>
public sealed class RelayConnection(Uri uri, ILogger logger) : IDisposable
{
    const string LiveSubscription = "xmas-live";
    const string OlderSubscription = "xmas-older";
    const string PingSubscription = "xmas-ping";
    const string ProfileSubscription = "xmas-profile-";
    const int InitialLimit = 60;
    const int MaxMessageBytes = 2 * 1024 * 1024;
    static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);
    static readonly TimeSpan IdleCheckInterval = TimeSpan.FromSeconds(5);

    readonly SemaphoreSlim sendLock = new(1, 1);
    readonly ReactiveProperty<RelayState> state = new(RelayState.Connecting);
    readonly Subject<NostrEvent> events = new();
    ClientWebSocket socket;
    int profileRequests;

    static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public Uri Uri => uri;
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
                    connectTimeout.CancelAfter(ConnectTimeout);
                    await ws.ConnectAsync(uri, connectTimeout.Token).ConfigureAwait(false);
                }
                socket = ws;
                state.Value = RelayState.Connected;
                failures = 0;
                logger.Connected(uri);
                await SendAsync($$"""["REQ","{{LiveSubscription}}",{"kinds":[1],"limit":{{InitialLimit}}}]""", ct).ConfigureAwait(false);
                await ReceiveAsync(ws, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.Disconnected(uri, e.GetType().Name, e.Message);
            }
            finally
            {
                socket = null;
            }

            if (ct.IsCancellationRequested) break;
            failures++;
            state.Value = RelayState.Reconnecting;
            var delay = TimeSpan.FromSeconds(Math.Min(60, 1 << Math.Min(failures, 6)));
            try { await Task.Delay(delay, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
        state.Value = RelayState.Stopped;
    }

    /// <summary>until より古い投稿を追加で要求する。</summary>
    public Task RequestOlderAsync(long until, int limit, CancellationToken ct) =>
        SendAsync($$"""["REQ","{{OlderSubscription}}",{"kinds":[1],"until":{{until}},"limit":{{limit}}}]""", ct);

    /// <summary>投稿者のプロフィール (kind:0) を要求する。</summary>
    public Task RequestProfilesAsync(IReadOnlyList<string> pubKeys, CancellationToken ct) =>
        SendAsync(ProfileRequest(ProfileSubscription + Interlocked.Increment(ref profileRequests), pubKeys), ct);

    public static string ProfileRequest(string subscription, IReadOnlyList<string> pubKeys) =>
        $$"""["REQ","{{subscription}}",{"kinds":[0],"authors":["{{string.Join("\",\"", pubKeys)}}"],"limit":{{pubKeys.Count}}}]""";

    async Task SendAsync(string text, CancellationToken ct)
    {
        if (socket is not { State: WebSocketState.Open } ws) return;
        var buffer = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetMaxByteCount(text.Length));
        try
        {
            var length = Encoding.UTF8.GetBytes(text, buffer);
            await sendLock.WaitAsync(ct).ConfigureAwait(false);
            try { await ws.SendAsync(new ArraySegment<byte>(buffer, 0, length), WebSocketMessageType.Text, true, ct).ConfigureAwait(false); }
            finally { sendLock.Release(); }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    async Task ReceiveAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var monitor = new IdleMonitor(Now);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var watch = WatchAsync(ws, monitor, stop.Token);
        try
        {
            var buffer = new byte[32 * 1024];
            using var message = new MemoryStream();
            while (true)
            {
                var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                monitor.Received(Now);
                if (result.MessageType == WebSocketMessageType.Close) throw new WebSocketException("closed by relay");

                // ほとんどの通知は1回で届くので、そのときは写さずにその場で読む
                var whole = result.EndOfMessage && message.Length == 0;
                if (!whole)
                {
                    message.Write(buffer, 0, result.Count);
                    if (message.Length > MaxMessageBytes) throw new InvalidDataException("message too large");
                    if (!result.EndOfMessage) continue;
                }
                var finished = Handle(whole ? buffer.AsSpan(0, result.Count) : message.GetBuffer().AsSpan(0, (int)message.Length));
                message.SetLength(0);
                if (finished is not null) await SendAsync($$"""["CLOSE","{{finished}}"]""", ct).ConfigureAwait(false);
            }
        }
        finally
        {
            stop.Cancel();
            try { await watch.ConfigureAwait(false); }
            catch (Exception) { } // 監視の失敗は切断が原因で、切断の理由は受信側が投げている
        }
    }

    /// <summary>しばらく静かなら軽い REQ を送り、それにも応答が無ければ切断する。</summary>
    async Task WatchAsync(ClientWebSocket ws, IdleMonitor monitor, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                await Task.Delay(IdleCheckInterval, ct).ConfigureAwait(false);
                switch (monitor.Check(Now))
                {
                    case IdleAction.Ping:
                        await SendAsync($$"""["REQ","{{PingSubscription}}",{"kinds":[1],"limit":1}]""", ct).ConfigureAwait(false);
                        break;
                    case IdleAction.Disconnect:
                        logger.NoResponse(uri);
                        ws.Abort();
                        return;
                }
            }
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            ws.Abort(); // 監視だけが止まって、切れた接続を待ち続けることがないようにする
        }
    }

    /// <returns>役目を終えたので閉じる購読の名前。無ければ null</returns>
    string Handle(ReadOnlySpan<byte> utf8)
    {
        if (!RelayMessage.TryRead(utf8, out var message)) return null; // リレーは信頼しない。壊れた通知は捨てる
        switch (message)
        {
            case { Type: RelayMessageType.Event, Event: { Kind: 0 or 1 } ev }:
                events.OnNext(ev);
                return null;
            case { Type: RelayMessageType.Eose, Subscription: OlderSubscription or PingSubscription }:
                return message.Subscription;
            // 名前はリレーが書いてきたものなので、自分が付けた形のときだけ送り返す
            case { Type: RelayMessageType.Eose, Subscription: var name } when IsProfileSubscription(name):
                return name;
            case { Type: RelayMessageType.Closed, Subscription: LiveSubscription }:
                throw new WebSocketException("live subscription closed by relay");
            case { Type: RelayMessageType.Notice, Text: var text }:
                logger.Notice(uri, text);
                return null;
            default:
                return null;
        }
    }

    static bool IsProfileSubscription(string name) =>
        name.StartsWith(ProfileSubscription, StringComparison.Ordinal) && int.TryParse(name.AsSpan(ProfileSubscription.Length), out _);

    public void Dispose()
    {
        socket?.Abort();
        events.Dispose();
        state.Dispose();
    }
}
