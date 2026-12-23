using System;
using System.Globalization;
using System.Text;
using System.Text.Json;
using XmasNostr.Model.Images;

namespace XmasNostr.Model.Nostr;

/// <summary>kind:0 から表示に使う分だけ取り出したもの。Name と PictureUrl は無ければ null。</summary>
public sealed record Profile(string PubKey, long CreatedAt, string Name, string PictureUrl)
{
    public const int MaxNameLength = 40;
    const char ZeroWidthJoiner = '\u200D';

    /// <summary>署名の検証は済んでいること。中身は他人が自由に書けるので、整えてから使う。</summary>
    public static bool TryParse(NostrEvent ev, out Profile profile)
    {
        profile = null;
        if (ev.Kind != 0) return false;
        try
        {
            using var doc = JsonDocument.Parse(ev.Content);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;
            var name = CleanName(Text(root, "display_name")) ?? CleanName(Text(root, "displayName")) ?? CleanName(Text(root, "name"));
            profile = new Profile(ev.PubKey, ev.CreatedAt, name, ImageUrl.TryParse(Text(root, "picture"), out var uri) ? uri.OriginalString : null);
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    static string Text(JsonElement root, string key) =>
        root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    static string CleanName(string raw)
    {
        if (raw is null) return null;
        var sb = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            // 書字方向の上書きなど、見えずに表示を崩す文字は落とす（絵文字をつなぐ文字は残す）
            else if (c == ZeroWidthJoiner || char.GetUnicodeCategory(c) != UnicodeCategory.Format) sb.Append(c);
        }
        var name = sb.ToString().Trim();
        if (name.Length > MaxNameLength)
        {
            var cut = MaxNameLength - 1;
            if (char.IsHighSurrogate(name[cut - 1])) cut--;
            name = name.Substring(0, cut) + "…";
        }
        return name.Length == 0 ? null : name;
    }
}
