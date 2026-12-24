using System.Linq;
using NUnit.Framework;
using XmasNostr.Model.Settings;
using XmasNostr.ViewModel;

namespace XmasNostr.Tests;

public class SnowballTests
{
    static readonly Pitch Slow = new(30), Normal = new(90), Fast = new(200), Super = new(Pitch.SuperFast);

    [Test]
    public void 速いほど早く着き_軌道が平らになる()
    {
        Pitch[] pitches = [Slow, Normal, Fast, Super];
        Assert.That(pitches.Select(x => x.FlightTime(10)), Is.Ordered.Descending);
        Assert.That(pitches.Select(x => x.ArcHeight(10)), Is.Ordered.Descending);
        Assert.That(Normal.FlightTime(10), Is.EqualTo(0.4f).Within(0.001f), "時速90kmで10m");
        Assert.That(Super.FlightTime(10), Is.LessThan(0.12f));
    }

    [Test]
    public void 近すぎても遠すぎても飛ぶ時間は常識の範囲()
    {
        Assert.That(Super.FlightTime(0), Is.GreaterThan(0));
        Assert.That(Slow.FlightTime(1000), Is.LessThan(3));
    }

    [Test]
    public void 遅い球では手前に落ち_速い球ほど奥へ激しく回って飛ぶ()
    {
        var (slow, normal, fast, super) = (Slow.Knockback, Normal.Knockback, Fast.Knockback, Super.Knockback);
        Assert.That(slow.Forward, Is.LessThan(3), "その場に近い所へ落ちる");
        Assert.That(slow.Up, Is.LessThan(1.5f), "ほとんど浮かない");
        Assert.That((normal.Forward, normal.Up, normal.Spin), Is.EqualTo((8.5f, 5.2f, 1f)), "普通の速さは今までどおり");
        Assert.That(fast.Forward, Is.GreaterThan(normal.Forward * 2));
        Assert.That(super.Forward, Is.GreaterThan(fast.Forward * 1.5f));
        Assert.That(super.Spin, Is.GreaterThan(fast.Spin));
    }

    [Test]
    public void 周りの看板が揺れるのは速い球だけ()
    {
        Assert.That((Slow.Knockback.Shock, Normal.Knockback.Shock), Is.EqualTo((0f, 0f)));
        Assert.That(Fast.Knockback.Shock, Is.InRange(0.01f, 0.99f));
        Assert.That(Super.Knockback.Shock, Is.EqualTo(1));
    }

    [Test]
    public void 設定の速さは超豪速球より遅い範囲で変えられる()
    {
        using var settings = new SettingsViewModel(new MemoryStore());
        Assert.That(settings.SnowballSpeed.Value, Is.EqualTo(90));
        Assert.That((settings.SnowballSpeed.Min, settings.SnowballSpeed.Max), Is.EqualTo((30f, 200f)));
        Assert.That(settings.SnowballSpeed.Max, Is.LessThan(Pitch.SuperFast));
    }

    [Test]
    public void 前の版で保存した設定を読むと雪玉の速さだけ初期値になる()
    {
        // 項目が5つだった v1.0.0 の並び（MemoryPack: 項目数 + 値を順に）
        var old = new byte[1 + 4 * 4 + 8];
        old[0] = 5;
        System.BitConverter.GetBytes(7.5f).CopyTo(old, 1);
        System.BitConverter.GetBytes(12345L).CopyTo(old, 17);
        var loaded = MemoryPack.MemoryPackSerializer.Deserialize<AppSettings>(old);
        Assert.That((loaded.PunchesPerSecond, loaded.TotalPunches, loaded.SnowballSpeed), Is.EqualTo((7.5f, 12345L, 90f)));
    }

    static int Hold(RepeatTrigger trigger, float seconds, float frame)
    {
        var count = 0;
        for (var t = 0f; t < seconds; t += frame) if (trigger.Update(false, true, frame)) count++;
        return count;
    }

    [Test]
    public void 押した瞬間に1球_押し続けると一定の間隔で続く([Values(1 / 30f, 1 / 144f)] float frame)
    {
        var trigger = new RepeatTrigger(0.2f);
        Assert.That(trigger.Update(true, true, frame), Is.True, "押した瞬間");
        Assert.That(trigger.Update(false, true, frame), Is.False, "次のコマではまだ投げない");
        Assert.That(Hold(trigger, 2, frame), Is.InRange(9, 11));
    }

    [Test]
    public void 離したら止まる()
    {
        var trigger = new RepeatTrigger(0.2f);
        trigger.Update(true, true, 0.01f);
        Assert.That(trigger.Update(false, false, 1), Is.False);
        Assert.That(Hold(trigger, 1, 0.01f), Is.EqualTo(0), "押し直すまで投げない");
    }

    [Test]
    public void 画面のボタンの上で押し始めたら投げない() =>
        Assert.That(Hold(new RepeatTrigger(0.2f), 1, 0.01f), Is.EqualTo(0));

    [Test]
    public void 一瞬で押して離しても1球は投げる() =>
        Assert.That(new RepeatTrigger(0.2f).Update(true, false, 0.01f), Is.True);

    [Test]
    public void 固まった後にまとめて投げない()
    {
        var trigger = new RepeatTrigger(0.2f);
        trigger.Update(true, true, 0.01f);
        Assert.That(trigger.Update(false, true, 5), Is.True);
        Assert.That(trigger.Update(false, true, 0.01f), Is.False);
    }

    sealed class MemoryStore : ISettingsStore
    {
        public AppSettings Load() => new();
        public void Save(AppSettings settings) { }
    }
}
