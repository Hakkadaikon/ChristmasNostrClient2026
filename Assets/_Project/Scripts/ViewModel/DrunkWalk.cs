using System;

namespace XmasNostr.ViewModel;

/// <summary>酔っぱらいの千鳥足。周期の合わない波を重ね、蛇行、傾き、後ずさり、立ち止まっての一口を作る。</summary>
public sealed class DrunkWalk
{
    /// <summary>道の中心から左右に外れる最大の幅 (m)。</summary>
    public const float MaxSide = 0.35f;

    const double SipEvery = 9, SipLength = 2.6, FirstSip = 4, Raise = 0.45;

    double time, side;

    /// <summary>進む速さ (m/秒)。負なら後ずさり。</summary>
    public float Speed { get; private set; }
    public float Side => (float)(MaxSide * 0.97 * (Math.Sin(side * 0.83) + 0.6 * Math.Sin(side * 1.91)) / 1.6);
    /// <summary>体の左右の傾き（度）。</summary>
    public float Roll { get; private set; }
    /// <summary>瓶を口へ運んだ度合い (0〜1)。1 の間は飲んでいる。</summary>
    public float Drink { get; private set; }

    /// <returns>飲み終えてしゃっくりする瞬間だけ true</returns>
    public bool Advance(float deltaTime)
    {
        var before = Sip(time);
        time += deltaTime;
        var sip = Sip(time);
        Drink = sip < SipLength ? Smooth(Math.Min(sip, SipLength - sip) / Raise) : 0;
        var walking = 1 - Drink;
        side += deltaTime * walking; // 立ち止まっている間に横へ滑らないように
        Speed = (float)(1.2 * (1 + 0.75 * Math.Sin(time * 1.3) + 0.5 * Math.Sin(time * 2.17 + 1))) * walking;
        Roll = (float)(10 * Math.Sin(time * 1.47) + 6 * Math.Sin(time * 2.63)) * (1 - 0.6f * Drink);
        return before < SipLength && sip >= SipLength;
    }

    /// <summary>飲むのを途中でやめる。次の一口は、いつもの間隔を空けてから。</summary>
    public void StopDrinking()
    {
        if (Sip(time) < SipLength) time += SipLength - Sip(time);
        Drink = 0;
    }

    /// <summary>直前の一口を始めてからの秒数。</summary>
    static double Sip(double time) => (time + SipEvery - FirstSip) % SipEvery;

    static float Smooth(double x)
    {
        var t = (float)Math.Clamp(x, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
