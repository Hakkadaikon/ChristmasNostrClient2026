using System;

namespace XmasNostr.ViewModel;

public enum StrikePhase { None, Leap, Hold, Return }

/// <summary>空手家が看板へ跳び、突き、地面へ戻るまでの進み具合。</summary>
public sealed class StrikeMotion
{
    /// <summary>突きの速さ (km/h)。</summary>
    public const float KilometersPerHour = 400;
    /// <summary>引き手から突き切るまでに拳が進む距離 (m)。</summary>
    public const float Reach = 0.72f;

    const float ThrustTime = Reach / (KilometersPerHour / 3.6f), HoldTime = 0.1f, ReturnTime = 0.42f;

    float elapsed, leapTime;
    int strikes;

    public StrikePhase Phase { get; private set; }
    /// <summary>次の突きに移れるか。戻っている途中でも続けて跳べる。</summary>
    public bool Ready => Phase is StrikePhase.None or StrikePhase.Return;
    /// <summary>いまの段階の進み具合 (0〜1)。</summary>
    public float Progress => Math.Clamp(elapsed / Duration, 0, 1);
    /// <summary>姿勢に渡す突きの位相。跳んでいる間は拳を引き、着く直前に突き切る。</summary>
    public float PunchPhase => (strikes & 1) + PunchClock.ImpactPhase *
        (Phase is StrikePhase.Leap ? Math.Clamp((elapsed - leapTime + ThrustTime) / ThrustTime, 0, 1) : 1);

    float Duration => Phase switch
    {
        StrikePhase.Leap => leapTime,
        StrikePhase.Hold => HoldTime,
        StrikePhase.Return => ReturnTime,
        _ => 1,
    };

    /// <param name="meters">突く場所までの距離</param>
    public void Begin(float meters)
    {
        leapTime = Math.Clamp(meters / 28, 0.1f, 0.3f);
        elapsed = 0;
        strikes++;
        Phase = StrikePhase.Leap;
    }

    /// <returns>拳が当たった瞬間だけ true</returns>
    public bool Advance(float deltaTime)
    {
        if (Phase is StrikePhase.None) return false;
        elapsed += deltaTime;
        if (elapsed < Duration) return false;
        elapsed = 0;
        (Phase, var impact) = Phase switch
        {
            StrikePhase.Leap => (StrikePhase.Hold, true),
            StrikePhase.Hold => (StrikePhase.Return, false),
            _ => (StrikePhase.None, false),
        };
        return impact;
    }
}
