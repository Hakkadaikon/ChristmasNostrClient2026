using NUnit.Framework;
using XmasNostr.ViewModel;

namespace XmasNostr.Tests;

public class PunchClockTests
{
    static int Run(PunchClock clock, float rate, float seconds, float dt)
    {
        var total = 0;
        for (var i = 0; i < (int)System.Math.Round(seconds / dt); i++) total += clock.Advance(rate, dt);
        return total;
    }

    [TestCase(1f / 144)]
    [TestCase(1f / 60)]
    [TestCase(1f / 10)]
    public void フレームレートによらず設定した速さで数える(float dt) =>
        Assert.That(Run(new PunchClock(), 4, 30, dt), Is.EqualTo(120).Within(1));

    [Test]
    public void 一フレームで複数本進んでも取りこぼさない() =>
        Assert.That(Run(new PunchClock(), 12, 10, 0.25f), Is.EqualTo(120).Within(1));

    [Test]
    public void 腕が伸びきるまでは数えない()
    {
        var clock = new PunchClock();
        Assert.That(clock.Advance(1, PunchClock.ImpactPhase - 0.05f), Is.EqualTo(0));
        Assert.That(clock.Advance(1, 0.1f), Is.EqualTo(1));
        Assert.That(clock.Advance(1, 0.1f), Is.EqualTo(0), "同じ突きを二度数えない");
    }

    [Test]
    public void 左右の拳が交互に出る()
    {
        var clock = new PunchClock();
        var hands = "";
        for (var i = 0; i < 400; i++) if (clock.Advance(2, 0.01f) > 0) hands += clock.LastHandIsRight ? "右" : "左";
        Assert.That(hands, Is.EqualTo("右左右左右左右左"));
    }

    [Test]
    public void 長時間動かしても精度が落ちない()
    {
        var clock = new PunchClock();
        Run(clock, 12, 20000, 0.05f);
        Assert.That(Run(clock, 12, 100, 1f / 60), Is.EqualTo(1200).Within(1));
        Assert.That(clock.Phase, Is.LessThan(100f), "描画に渡す位相は小さく保つ");
    }

    [Test]
    public void 不正な速さや時間では進まない()
    {
        var clock = new PunchClock();
        Assert.That(clock.Advance(-3, 1) + clock.Advance(float.NaN, 1) + clock.Advance(3, -1), Is.EqualTo(0));
        Assert.That(clock.Phase, Is.EqualTo(0));
    }
}