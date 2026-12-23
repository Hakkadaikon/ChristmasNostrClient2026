using System;
using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using XmasNostr.Model.Images;

namespace XmasNostr.Model.Nostr;

/// <summary>kind:0 の本文のうち使う項目。無いものや文字列でないものは null。</summary>
[JsonRecord(Optional = true)]
readonly partial record struct ProfileContent(string DisplayName, [JsonName("displayName")] string OldDisplayName, string Name, string Picture);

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
        var buffer = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetMaxByteCount(ev.Content.Length));
        try
        {
            var reader = new Utf8JsonReader(buffer.AsSpan(0, Encoding.UTF8.GetBytes(ev.Content, buffer)));
            if (!reader.Read() || !ProfileContent.TryRead(ref reader, out var content)) return false;
            reader.Read(); // 後ろに余計なものがあれば JsonException になる
            profile = new Profile(ev.PubKey, ev.CreatedAt,
                CleanName(content.DisplayName) ?? CleanName(content.OldDisplayName) ?? CleanName(content.Name),
                ImageUrl.TryParse(content.Picture, out var uri) ? uri.OriginalString : null);
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    static string CleanName(ReadOnlySpan<char> raw)
    {
        // 上限を1文字超えたと分かれば足りる。末尾の空白1つ分も余分に取る
        Span<char> buffer = stackalloc char[MaxNameLength + 2];
        var length = 0;
        foreach (var c in raw)
        {
            if (length == buffer.Length) break;
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (length > 0 && buffer[length - 1] != ' ') buffer[length++] = ' ';
            }
            // 書字方向の上書きなど、見えずに表示を崩す文字は落とす（絵文字をつなぐ文字は残す）
            else if (c == ZeroWidthJoiner || char.GetUnicodeCategory(c) != UnicodeCategory.Format) buffer[length++] = c;
        }
        if (length > 0 && buffer[length - 1] == ' ') length--;
        if (length == 0) return null;
        if (length > MaxNameLength)
        {
            length = MaxNameLength - 1;
            if (char.IsHighSurrogate(buffer[length - 1])) length--;
            buffer[length++] = '…';
        }
        return new string(buffer[..length]);
    }
}
