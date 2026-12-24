using System;

namespace XmasNostr.ViewModel;

/// <summary>雪玉1球。速さから、飛び方と当たった看板の飛ばし方を決める。</summary>
public readonly record struct Pitch(float KilometersPerHour)
{
    /// <summary>右クリックで投げる超豪速球 (km/h)。</summary>
    public const float SuperFast = 360;
    const float Normal = 90;

    /// <summary>普通の速さを1とした勢い。</summary>
    float Power => KilometersPerHour / Normal;

    /// <summary>届くまでの秒数。</summary>
    public float FlightTime(float meters) => Math.Clamp(meters / (KilometersPerHour / 3.6f), 0.05f, 1.6f);

    /// <summary>山なりの高さ (m)。速い球ほどまっすぐ飛ぶ。</summary>
    public float ArcHeight(float meters)
    {
        var time = FlightTime(meters);
        return MathF.Min(4.25f * time * time, 1.9f);
    }

    public Knockback Knockback => new(
        Forward: 8.5f * MathF.Pow(Power, 1.2f),
        // 遅い球では浮かずに落ち、速い球では上がりすぎずに奥へ飛ぶ
        Up: 5.2f * MathF.Pow(Power, Power < 1 ? 1.5f : 0.4f),
        Spin: Power,
        Shock: Math.Clamp((KilometersPerHour - 120) / 180, 0, 1));
}

/// <summary>看板の飛ばし方。奥と上への速さ (m/s)、回転の倍率、周りの看板を揺らす強さ (0〜1)。</summary>
public readonly record struct Knockback(float Forward, float Up, float Spin, float Shock);
