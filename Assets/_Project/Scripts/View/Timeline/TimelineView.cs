using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ObservableCollections;
using R3;
using TMPro;
using UnityEngine;
using VContainer;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>看板を縦に並べるタイムライン。画面に見える分だけ看板を用意して使い回す。</summary>
public sealed class TimelineView : MonoBehaviour
{
    const float Gap = 0.17f;
    const int CollapsedLines = 5;
    const float MaxExpandedHeight = 4.4f;

    [SerializeField] internal PostCard cardPrefab;
    [SerializeField] internal TextMeshPro measurer;
    [SerializeField] internal float regionHeight = 5.2f;
    [SerializeField] internal GameObject emptyMessage;

    readonly Dictionary<PostViewModel, PostCard> active = [];
    readonly Dictionary<PostViewModel, float> heights = [];
    readonly Stack<PostCard> pool = new();
    readonly HashSet<PostViewModel> visible = [];
    readonly List<PostViewModel> leaving = [];
    TimelineLayout layout;
    Func<int, float> heightOf;
    TimelineViewModel vm;
    AvatarCache avatars;
    float oneLine, lineStep;

    [Inject]
    public void Construct(TimelineViewModel viewModel, AvatarCache avatarCache)
    {
        avatars = avatarCache;
        vm = viewModel;
        layout = new TimelineLayout(regionHeight, Gap);
        heightOf = i => MeasureHeight(vm.Posts[i]);
        measurer.font = Fonts.Main;
        oneLine = measurer.GetPreferredValues("あ", 100, 100).y;
        lineStep = measurer.GetPreferredValues("あ\nあ", 100, 100).y - oneLine;

        vm.Posts.ObserveAdd().Subscribe(this, static (e, self) => self.layout.OnInserted(e.Index, self.MeasureHeight(e.Value))).AddTo(this);
        vm.Posts.ObserveRemove().Subscribe(heights, static (e, h) => h.Remove(e.Value)).AddTo(this);
        vm.PostCount.Subscribe(emptyMessage, static (x, message) => message.SetActive(x == 0)).AddTo(this);
        Observable.Interval(TimeSpan.FromSeconds(10)).Subscribe(vm, static (_, model) => model.RefreshTimes()).AddTo(this);
    }

    public void ScrollBy(float amount) => layout.ScrollBy(amount);
    public void ScrollToTop() => layout.ScrollToTop();
    public IEnumerable<PostCard> VisibleCards => active.Values;

    public void SetHover(PostCard card)
    {
        foreach (var c in active.Values) c.Hovered = c == card;
    }

    public void ToggleExpanded(PostCard card)
    {
        if (card.Post is null || !active.ContainsKey(card.Post)) return;
        card.Post.ToggleExpanded();
        heights.Remove(card.Post);
        card.SetHeight(MeasureHeight(card.Post));
    }

    /// <summary>命中した看板を吹き飛ばす。既に無ければ false。</summary>
    public bool BlowAway(PostCard card, Knockback knockback, float sideways, Vector3 hitPoint)
    {
        var post = card.Post;
        if (post is null || card.IsFlying || !active.Remove(post)) return false;
        card.Launch(knockback, sideways, hitPoint);
        foreach (var near in active.Values) near.Shake(knockback.Shock / (1 + Mathf.Abs(near.Top - card.Top) * 0.4f));
        vm.BlowAway(post.Id);
        RecycleLaterAsync(card, destroyCancellationToken).Forget();
        return true;
    }

    async UniTaskVoid RecycleLaterAsync(PostCard card, CancellationToken ct)
    {
        await UniTask.Delay(TimeSpan.FromSeconds(0.3), cancellationToken: ct);
        card.LeaveRow();
        await UniTask.Delay(TimeSpan.FromSeconds(3.2), cancellationToken: ct);
        card.Release();
        pool.Push(card);
    }

    float MeasureHeight(PostViewModel post)
    {
        if (heights.TryGetValue(post, out var h)) return h;
        var text = measurer.GetPreferredValues(post.DisplayBody, PostCard.TextWidth, 1000).y;
        var limit = post.IsExpanded.CurrentValue ? MaxExpandedHeight : oneLine + lineStep * (CollapsedLines - 1);
        h = Mathf.Max(0.92f, PostCard.TextTop + Mathf.Min(text, limit) + PostCard.PaddingBottom);
        return heights[post] = h;
    }

    void LateUpdate()
    {
        if (vm is null) return;
        var dt = Time.deltaTime;
        var wasAtTop = layout.IsAtTop;
        layout.Update(vm.Posts.Count, heightOf, dt);

        visible.Clear();
        foreach (var slot in layout.Visible)
        {
            var post = vm.Posts[slot.Index];
            visible.Add(post);
            if (!active.TryGetValue(post, out var card))
            {
                card = pool.TryPop(out var spare) ? spare : Instantiate(cardPrefab, transform);
                card.Bind(post, slot.Height, Fonts.Main, avatars);
                // 新着は上から、過去の投稿はその場に現れる
                card.Top = slot.Index == 0 && wasAtTop ? slot.Top + slot.Height : slot.Top;
                active.Add(post, card);
            }
            // 並びが変わったときは滑らかに詰め、スクロールには遅れず付いていく
            card.Top = Mathf.Lerp(card.Top + layout.Moved, slot.Top, 1 - Mathf.Exp(-9 * dt));
            card.Place(regionHeight, 0);
        }

        leaving.Clear();
        foreach (var post in active.Keys) if (!visible.Contains(post)) leaving.Add(post);
        foreach (var post in leaving)
        {
            active.Remove(post, out var card);
            card.Release();
            pool.Push(card);
        }

        if (layout.ReachedEnd) vm.RequestOlder();
        vm.IsAtTop.Value = layout.IsAtTop;
    }
}