using System;
using R3;
using XmasNostr.Model.Nostr;

namespace XmasNostr.ViewModel;

/// <summary>看板1枚分。</summary>
public sealed class PostViewModel
{
    readonly string body;
    readonly string contentWarning;
    readonly string npubLabel;
    readonly ReactiveProperty<string> relays;
    readonly ReactiveProperty<string> time;
    readonly ReactiveProperty<string> authorName;
    readonly ReactiveProperty<string> pictureUrl = new(null);
    readonly ReactiveProperty<bool> isExpanded = new(false);

    public PostViewModel(NostrEvent ev, string relayHost, DateTimeOffset now)
    {
        Id = ev.Id;
        PubKey = ev.PubKey;
        CreatedAtUnix = ev.CreatedAt;
        CreatedAt = DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(ev.CreatedAt, 0, 253402300799));
        var npub = Bech32.ToNpub(ev.PubKey);
        npubLabel = npub.Length > 20 ? $"{npub[..12]}…{npub[^5..]}" : npub;
        authorName = new(npubLabel);
        body = ContentFormatter.Format(ev.Content);
        contentWarning = ev.ContentWarning;
        relays = new(ShortRelayName(relayHost));
        time = new(ContentFormatter.RelativeTime(CreatedAt, now));
    }

    public string Id { get; }
    public string PubKey { get; }
    public long CreatedAtUnix { get; }
    public DateTimeOffset CreatedAt { get; }
    /// <summary>プロフィールの名前。届くまでと、名前が無い人は短縮した npub。</summary>
    public ReadOnlyReactiveProperty<string> AuthorName => authorName;
    /// <summary>アイコンのURL。無ければ null。</summary>
    public ReadOnlyReactiveProperty<string> PictureUrl => pictureUrl;
    public ReadOnlyReactiveProperty<string> Relays => relays;
    public ReadOnlyReactiveProperty<string> Time => time;
    public ReadOnlyReactiveProperty<bool> IsExpanded => isExpanded;

    /// <summary>閲覧注意の投稿は、開くまで本文を伏せる。</summary>
    public string DisplayBody => contentWarning is not null && !isExpanded.Value
        ? $"【閲覧注意】{contentWarning}\nホイールクリックか E キーで表示"
        : body;

    public void ToggleExpanded() => isExpanded.Value = !isExpanded.Value;

    internal void Apply(Profile profile)
    {
        authorName.Value = profile.Name ?? npubLabel;
        pictureUrl.Value = profile.PictureUrl;
    }

    internal void AddRelay(string host)
    {
        var name = ShortRelayName(host);
        if (!relays.Value.Contains(name)) relays.Value += " + " + name;
    }

    internal void RefreshTime(DateTimeOffset now) => time.Value = ContentFormatter.RelativeTime(CreatedAt, now);

    public static string ShortRelayName(string host) => host.Contains("wirednet") ? "wirednet" : host;
}