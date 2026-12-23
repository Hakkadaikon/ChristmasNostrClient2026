using System;
using System.Collections.Generic;

namespace XmasNostr.ViewModel;

/// <summary>
/// 看板の縦の並びとスクロール位置の計算。座標は枠の下端が 0、上端が regionHeight。
/// </summary>
public sealed class TimelineLayout
{
    public readonly record struct Slot(int Index, float Top, float Height);

    const float Stiffness = 12;
    const float TopThreshold = 0.3f;

    readonly float regionHeight, gap;
    float scroll, target;
    int firstVisible;

    public TimelineLayout(float regionHeight, float gap)
    {
        this.regionHeight = regionHeight;
        this.gap = gap;
    }

    public List<Slot> Visible { get; } = new();
    public bool ReachedEnd { get; private set; }
    public bool IsAtTop => target < TopThreshold;

    /// <summary>直前の Update でスクロールした量。</summary>
    public float Moved { get; private set; }

    public void ScrollBy(float amount) => target = Math.Max(0, target + amount);
    public void ScrollToTop() => target = 0;

    /// <summary>投稿が挿入された。過去を読んでいる間に上へ入ったなら、その分ずらして見ている位置を保つ。</summary>
    public void OnInserted(int index, float height)
    {
        if (IsAtTop || index > firstVisible) return;
        scroll += height + gap;
        target += height + gap;
        firstVisible++;
    }

    public void Update(int count, Func<int, float> heightOf, float deltaTime)
    {
        var previous = scroll;
        scroll += (target - scroll) * (1 - MathF.Exp(-Stiffness * deltaTime));

        var bottom = Arrange(count, heightOf);
        if (ReachedEnd && bottom > 0)
        {
            // 最後の看板の下に隙間ができるところまでは送らせない
            scroll = Math.Max(0, scroll - bottom);
            target = Math.Min(target, scroll);
            Arrange(count, heightOf);
        }
        Moved = scroll - previous;
    }

    /// <returns>最後に置いた看板の下端</returns>
    float Arrange(int count, Func<int, float> heightOf)
    {
        Visible.Clear();
        ReachedEnd = count > 0;
        firstVisible = 0;
        var top = regionHeight + scroll;
        var bottom = top;
        for (var i = 0; i < count; i++)
        {
            var height = heightOf(i);
            bottom = top - height;
            if (bottom < regionHeight && top > 0)
            {
                if (Visible.Count == 0) firstVisible = i;
                Visible.Add(new Slot(i, top, height));
            }
            top = bottom - gap;
            if (top > 0) continue;
            ReachedEnd = i == count - 1;
            break;
        }
        return bottom;
    }
}