using System.Collections.Generic;
using NUnit.Framework;
using XmasNostr.ViewModel;

namespace XmasNostr.Tests;

public class TimelineLayoutTests
{
    const float Region = 5, Gap = 0.2f, H = 0.8f; // 1件あたり 1.0

    List<string> posts;
    TimelineLayout layout;

    [SetUp]
    public void SetUp()
    {
        posts = new List<string>();
        for (var i = 0; i < 30; i++) posts.Add("p" + i);
        layout = new TimelineLayout(Region, Gap);
        layout.Update(posts.Count, _ => H, 0);
    }

    void Settle()
    {
        for (var i = 0; i < 300; i++) layout.Update(posts.Count, _ => H, 1f / 60);
    }

    float TopOf(string id)
    {
        foreach (var slot in layout.Visible) if (posts[slot.Index] == id) return slot.Top;
        throw new AssertionException($"{id} が見えていない");
    }

    void Insert(int index, string id)
    {
        posts.Insert(index, id);
        layout.OnInserted(index, H);
    }

    [Test]
    public void 見える分だけを上から順に並べる()
    {
        Assert.That(layout.Visible.Count, Is.EqualTo(5));
        Assert.That(TopOf("p0"), Is.EqualTo(5).Within(1e-4));
        Assert.That(TopOf("p1"), Is.EqualTo(4).Within(1e-4));
    }

    [Test]
    public void 一番上では新着が先頭に出る()
    {
        Insert(0, "new");
        Settle();
        Assert.That(TopOf("new"), Is.EqualTo(5).Within(1e-4));
        Assert.That(layout.IsAtTop, Is.True);
    }

    [Test]
    public void 過去を読んでいる間は新着が入っても見ている投稿が動かない()
    {
        layout.ScrollBy(10);
        Settle();
        var before = TopOf("p12");
        Insert(0, "new1");
        Insert(0, "new2");
        layout.Update(posts.Count, _ => H, 0);
        Assert.That(TopOf("p12"), Is.EqualTo(before).Within(1e-3));
    }

    [Test]
    public void 同じフレームに続けて届いても見ている投稿が動かない()
    {
        layout.ScrollBy(10);
        Settle();
        var first = layout.Visible[0].Index;
        var before = TopOf("p12");
        Insert(0, "new");              // 先頭に入って見ている範囲が1つ後ろへずれ、
        Insert(first + 1, "late");     // その直前（まだ画面の上）に遅れて届いた投稿が入る
        layout.Update(posts.Count, _ => H, 0);
        Assert.That(TopOf("p12"), Is.EqualTo(before).Within(1e-3));
    }

    [Test]
    public void 見ている範囲より下に入った投稿では動かない()
    {
        layout.ScrollBy(10);
        Settle();
        var before = TopOf("p12");
        Insert(25, "old");
        layout.Update(posts.Count, _ => H, 0);
        Assert.That(TopOf("p12"), Is.EqualTo(before).Within(1e-3));
    }

    [Test]
    public void 下端より先へは送れず_下端で通知する()
    {
        Assert.That(layout.ReachedEnd, Is.False);
        layout.ScrollBy(1000);
        Settle();
        Assert.That(layout.ReachedEnd, Is.True);
        Assert.That(TopOf("p29"), Is.EqualTo(H).Within(0.01f), "最後の看板の下端が枠の下端に揃う");
    }

    [Test]
    public void 投稿が少なければ送れない()
    {
        posts.RemoveRange(2, 28);
        layout.ScrollBy(50);
        Settle();
        Assert.That(TopOf("p0"), Is.EqualTo(5).Within(0.01f));
    }

    [Test]
    public void 下端で看板が消えても隙間を残さない()
    {
        layout.ScrollBy(1000);
        Settle();
        posts.RemoveRange(26, 4);
        Settle();
        Assert.That(TopOf("p25"), Is.EqualTo(H).Within(0.01f));
    }

    [Test]
    public void 上へ戻れる()
    {
        layout.ScrollBy(10);
        Settle();
        Assert.That(layout.IsAtTop, Is.False);
        layout.ScrollToTop();
        Settle();
        Assert.That(TopOf("p0"), Is.EqualTo(5).Within(0.01f));
    }

    [Test]
    public void 投稿が無くても動く()
    {
        posts.Clear();
        Settle();
        Assert.That(layout.Visible, Is.Empty);
        Assert.That(layout.ReachedEnd, Is.False);
    }
}