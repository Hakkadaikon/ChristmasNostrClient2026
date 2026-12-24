using System;
using System.Collections.Generic;
using NUnit.Framework;
using R3;
using XmasNostr.ViewModel;

namespace XmasNostr.Tests;

public class DrunkardTests
{
    const float Frame = 1 / 60f;

    [Test]
    public void ふらついても道を大きく外れず_転ばない()
    {
        var walk = new DrunkWalk();
        float side = 0, roll = 0;
        for (var time = 0f; time < 300; time += Frame)
        {
            walk.Advance(Frame);
            side = Math.Max(side, Math.Abs(walk.Side));
            roll = Math.Max(roll, Math.Abs(walk.Roll));
        }
        Assert.That(side, Is.InRange(0.2f, DrunkWalk.MaxSide), "はっきり蛇行する");
        Assert.That(roll, Is.InRange(8, 18), "はっきり傾く");
    }

    [Test]
    public void ときどき後ずさりするが_ならせば前へ進む()
    {
        var walk = new DrunkWalk();
        var (distance, back) = (0f, 0);
        for (var time = 0f; time < 120; time += Frame)
        {
            walk.Advance(Frame);
            distance += walk.Speed * Frame;
            if (walk.Speed < 0) back++;
        }
        Assert.That(distance / 120, Is.InRange(0.6f, 1.6f), "平均の速さ (m/秒)");
        Assert.That(back * Frame, Is.InRange(1, 30), "後ずさりした秒数");
    }

    [Test]
    public void ときどき立ち止まって飲み_飲み終わりにしゃっくりする([Values(1 / 30f, 1 / 240f)] float frame)
    {
        var walk = new DrunkWalk();
        int sips = 0, hiccups = 0;
        var drinking = false;
        for (var time = 0f; time < 60; time += frame)
        {
            if (walk.Advance(frame)) hiccups++;
            Assert.That(walk.Drink, Is.InRange(0, 1));
            if (walk.Drink >= 1) Assert.That(walk.Speed, Is.EqualTo(0), "飲んでいる間は歩かない");
            if (walk.Drink >= 1 && !drinking) sips++;
            drinking = walk.Drink >= 1;
        }
        Assert.That(sips, Is.InRange(4, 12));
        Assert.That(hiccups, Is.EqualTo(sips).Within(1));
    }

    [Test]
    public void 動きは滑らかにつながる()
    {
        var walk = new DrunkWalk();
        walk.Advance(Frame);
        for (var time = 0f; time < 60; time += Frame)
        {
            var (side, roll, drink) = (walk.Side, walk.Roll, walk.Drink);
            walk.Advance(Frame);
            Assert.That(Math.Abs(walk.Side - side), Is.LessThan(0.02f));
            Assert.That(Math.Abs(walk.Roll - roll), Is.LessThan(1));
            Assert.That(Math.Abs(walk.Drink - drink), Is.LessThan(0.1f));
        }
    }

    [Test]
    public void 看板へ跳ぶときは_飲むのをやめる()
    {
        var walk = new DrunkWalk();
        while (walk.Drink < 1) walk.Advance(Frame);
        walk.StopDrinking();
        Assert.That(walk.Drink, Is.EqualTo(0));
    }

    [Test]
    public void 瓶は振りかぶってから振り抜き_当たった時に届いている()
    {
        var motion = StrikeMotion.Bottle();
        motion.Begin(5);
        Assert.That(motion.Thrust, Is.EqualTo(0));
        while (motion.Phase is StrikePhase.Leap)
        {
            Assert.That(motion.Thrust, Is.LessThan(1));
            motion.Advance(0.0005f);
        }
        Assert.That((motion.Phase, motion.Thrust), Is.EqualTo((StrikePhase.Hold, 1f)));
    }

    [Test]
    public void 瓶の勢いは雪玉より強く_空手家の突きより弱い()
    {
        float Forward(float speed) => new Pitch(speed).Knockback.Forward;
        Assert.That(Forward(StrikeMotion.BottleKilometersPerHour), Is.GreaterThan(Forward(90)).And.LessThan(Forward(StrikeMotion.KilometersPerHour)));
    }

    [Test]
    public void スペースキーで_雪玉_空手家_酔っぱらい_の順に一巡する()
    {
        using var attack = new AttackViewModel();
        List<AttackMode> seen = [attack.Mode.CurrentValue];
        for (var i = 0; i < 3; i++)
        {
            attack.ToggleCommand.Execute(Unit.Default);
            seen.Add(attack.Mode.CurrentValue);
        }
        Assert.That(seen, Is.EqualTo(new[] { AttackMode.Snowball, AttackMode.Karate, AttackMode.Bottle, AttackMode.Snowball }));
    }
}
