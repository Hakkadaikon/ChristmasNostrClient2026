namespace XmasNostr.Model.Nostr;

public enum IdleAction { None, Ping, Disconnect }

/// <summary>静かなだけなのか回線が死んでいるのかを見分ける。受信と監視の両スレッドから呼ばれる。時刻は秒。</summary>
public sealed class IdleMonitor(double now)
{
    const double IdleBeforePing = 60, PingTimeout = 20;

    readonly object gate = new();
    double last = now;
    bool pinged;

    public void Received(double time)
    {
        lock (gate) (last, pinged) = (time, false);
    }

    public IdleAction Check(double time)
    {
        lock (gate)
        {
            var action = (pinged, time - last) switch
            {
                (false, < IdleBeforePing) or (true, < PingTimeout) => IdleAction.None,
                (false, _) => IdleAction.Ping,
                (true, _) => IdleAction.Disconnect,
            };
            if (action is IdleAction.Ping) (last, pinged) = (time, true);
            return action;
        }
    }
}
