using NUnit.Framework;
using R3;
using XmasNostr.ViewModel;

namespace XmasNostr.Tests;

public class StrikeTests
{
    const float Frame = 1 / 60f;

    static (int impacts, float seconds) RunUntil(StrikeMotion motion, StrikePhase phase, float frame = Frame)
    {
        var (impacts, seconds) = (0, 0f);
        for (; motion.Phase != phase && seconds < 5; seconds += frame) if (motion.Advance(frame)) impacts++;
        return (impacts, seconds);
    }

    [Test]
    public void 跳んで_突いて_戻る([Values(1 / 30f, 1 / 250f)] float frame)
    {
        var motion = new StrikeMotion();
        Assert.That((motion.Phase, motion.Advance(frame)), Is.EqualTo((StrikePhase.None, false)));
        motion.Begin(5);
        Assert.That(motion.Phase, Is.EqualTo(StrikePhase.Leap));
        Assert.That(RunUntil(motion, StrikePhase.Hold, frame).impacts, Is.EqualTo(1), "当たるのは突き切った瞬間の1回");
        Assert.That(RunUntil(motion, StrikePhase.Return, frame).impacts, Is.EqualTo(0));
        Assert.That(RunUntil(motion, StrikePhase.None, frame).impacts, Is.EqualTo(0));
    }

    [Test]
    public void 近くても遠くても待たせない([Values(0f, 3f, 12f, 1000f)] float meters)
    {
        var motion = new StrikeMotion();
        motion.Begin(meters);
        Assert.That(RunUntil(motion, StrikePhase.Hold).seconds, Is.InRange(0.08f, 0.4f));
    }

    [Test]
    public void 拳は時速400kmで伸びる()
    {
        Assert.That(StrikeMotion.KilometersPerHour, Is.EqualTo(400));
        const float fine = 0.0001f;
        var motion = new StrikeMotion();
        motion.Begin(5);
        var moving = 0f;
        while (motion.Phase == StrikePhase.Leap)
        {
            motion.Advance(fine);
            if (motion.PunchPhase % 1 is > 0 and < PunchClock.ImpactPhase) moving += fine;
        }
        Assert.That(motion.PunchPhase % 1, Is.EqualTo(PunchClock.ImpactPhase).Within(1e-4f), "当たった時には伸びきっている");
        Assert.That(StrikeMotion.Reach / moving * 3.6f, Is.EqualTo(400).Within(12));
    }

    [Test]
    public void 左右の拳を交互に使う()
    {
        var motion = new StrikeMotion();
        motion.Begin(1);
        var first = (int)motion.PunchPhase % 2;
        RunUntil(motion, StrikePhase.None);
        motion.Begin(1);
        Assert.That((int)motion.PunchPhase % 2, Is.Not.EqualTo(first));
    }

    [Test]
    public void 跳んでいる間は次を受け付けず_突いた後は着地を待たずに続けられる()
    {
        var motion = new StrikeMotion();
        Assert.That(motion.Ready, Is.True);
        motion.Begin(5);
        Assert.That(motion.Ready, Is.False);
        RunUntil(motion, StrikePhase.Hold);
        Assert.That(motion.Ready, Is.False, "看板が飛ぶのを見せる間");
        RunUntil(motion, StrikePhase.Return);
        Assert.That(motion.Ready, Is.True);
    }

    [Test]
    public void 受け付けられない間のクリックは覚えておく()
    {
        var trigger = new ReadyTrigger();
        Assert.That(trigger.Update(pressed: true, held: true, ready: false), Is.False);
        Assert.That(trigger.Update(false, false, false), Is.False);
        Assert.That(trigger.Update(false, false, true), Is.True, "用意ができたら1回");
        Assert.That(trigger.Update(false, false, true), Is.False);
    }

    [Test]
    public void 押し続けると用意ができるたびに作動し_離すと止まる()
    {
        var trigger = new ReadyTrigger();
        Assert.That(trigger.Update(true, true, true), Is.True);
        Assert.That(trigger.Update(false, true, false), Is.False);
        Assert.That(trigger.Update(false, true, true), Is.True);
        Assert.That(trigger.Update(false, false, true), Is.False);
        Assert.That(trigger.Update(false, true, true), Is.False, "ボタンの上で押し始めた分は数えない");
    }

    [Test]
    public void 雪玉と空手家を何度でも切り替えられる()
    {
        using var attack = new AttackViewModel();
        Assert.That(attack.Mode.CurrentValue, Is.EqualTo(AttackMode.Snowball));
        attack.ToggleCommand.Execute(Unit.Default);
        Assert.That(attack.Mode.CurrentValue, Is.EqualTo(AttackMode.Karate));
        attack.ToggleCommand.Execute(Unit.Default);
        Assert.That(attack.Mode.CurrentValue, Is.EqualTo(AttackMode.Snowball));
    }

    [Test]
    public void 空手家の突きは超豪速球より強く看板を飛ばす()
    {
        var (punch, ball) = (new Pitch(StrikeMotion.KilometersPerHour).Knockback, new Pitch(Pitch.SuperFast).Knockback);
        Assert.That(punch.Forward, Is.GreaterThan(ball.Forward));
        Assert.That(punch.Shock, Is.EqualTo(1));
    }
}
