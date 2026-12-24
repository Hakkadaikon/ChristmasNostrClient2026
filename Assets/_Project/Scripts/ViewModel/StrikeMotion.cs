using System;

namespace XmasNostr.ViewModel;

public enum StrikePhase { None, Leap, Hold, Return }

/// <summary>空手家や酔っぱらいが看板へ跳び、一撃を入れ、地面へ戻るまでの進み具合。</summary>
public sealed class StrikeMotion
{
    /// <summary>突きの速さ (km/h)。</summary>
    public const float KilometersPerHour = 400;
    /// <summary>引き手から突き切るまでに拳が進む距離 (m)。</summary>
    public const float Reach = 0.72f;

    /// <summary>振り下ろした瓶の速さ (km/h)。</summary>
    public const float BottleKilometersPerHour = 180;

    const float HoldTime = 0.1f, ReturnTime = 0.42f;

    readonly float thrustTime, minLeap, maxLeap;
    float elapsed, leapTime;
    int strikes;

    StrikeMotion(float speed, float reach, float minLeap, float maxLeap) =>
        (thrustTime, this.minLeap, this.maxLeap) = (reach / (speed / 3.6f), minLeap, maxLeap);

    /// <summary>空手家の突き。</summary>
    public StrikeMotion() : this(KilometersPerHour, Reach, 0.1f, 0.3f) { }

    /// <summary>瓶の一撃。大きく振りかぶる分だけ長く跳ぶ。</summary>
    public static StrikeMotion Bottle() => new(BottleKilometersPerHour, 1.7f, 0.26f, 0.36f);

    public StrikePhase Phase { get; private set; }
    /// <summary>次の突きに移れるか。戻っている途中でも続けて跳べる。</summary>
    public bool Ready => Phase is StrikePhase.None or StrikePhase.Return;
    /// <summary>いまの段階の進み具合 (0〜1)。</summary>
    public float Progress => Math.Clamp(elapsed / Duration, 0, 1);
    /// <summary>一撃の伸び (0〜1)。跳んでいる間は構え、着く直前に一気に伸ばす。</summary>
    public float Thrust => Phase is StrikePhase.Leap ? Math.Clamp((elapsed - leapTime + thrustTime) / thrustTime, 0, 1) : 1;
    /// <summary>空手家の姿勢に渡す突きの位相。</summary>
    public float PunchPhase => (strikes & 1) + PunchClock.ImpactPhase * Thrust;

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
        leapTime = Math.Clamp(meters / 28, minLeap, maxLeap);
        elapsed = 0;
        strikes++;
        Phase = StrikePhase.Leap;
    }

    /// <returns>当たった瞬間だけ true</returns>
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
