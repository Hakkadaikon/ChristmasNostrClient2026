using System;

namespace XmasNostr.ViewModel;

/// <summary>突きの位相を進め、拳が伸びきった回数を数える。整数部の偶奇で左右が入れ替わる。</summary>
public sealed class PunchClock
{
    /// <summary>1本のうち、拳が伸びきる時点。</summary>
    public const float ImpactPhase = 0.35f;

    const int Wrap = 64; // 偶数で折り返すので左右の順は崩れない

    double phase;

    public float Phase => (float)phase;
    public bool LastHandIsRight { get; private set; }

    /// <returns>この間に伸びきった本数</returns>
    public int Advance(float punchesPerSecond, float deltaTime)
    {
        var step = (double)punchesPerSecond * deltaTime;
        if (!(step > 0) || deltaTime < 0) return 0;

        var before = Math.Floor(phase - ImpactPhase);
        phase += step;
        var last = Math.Floor(phase - ImpactPhase);
        var impacts = (int)(last - before);
        if (impacts > 0) LastHandIsRight = ((long)last & 1) == 0;
        if (phase >= Wrap) phase -= Math.Floor(phase / Wrap) * Wrap;
        return impacts;
    }
}