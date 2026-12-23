using System;

namespace XmasNostr.ViewModel;

/// <summary>投稿本文を看板に書ける形に整える。</summary>
public static class ContentFormatter
{
    public const int MaxLength = 1200;
    const int IdLength = 6;
    const int MaxReferenceLength = 16;

    /// <summary>改行を揃え、空行の連続を1行にし、nostr: の参照を短くして、長すぎる分を切る。1回の走査で済ませる。</summary>
    public static string Format(string content)
    {
        var source = content.AsSpan().Trim();
        // 上限を超えた時点でやめるので、どれほど長い投稿でもこの大きさで足りる
        Span<char> buffer = stackalloc char[MaxLength + MaxReferenceLength];
        int length = 0, newLines = 0;
        for (var i = 0; i < source.Length && length <= MaxLength;)
        {
            var c = source[i];
            if (c is '\r' or '\n')
            {
                i += c == '\r' && i + 1 < source.Length && source[i + 1] == '\n' ? 2 : 1;
                if (++newLines <= 2) buffer[length++] = '\n';
                continue;
            }
            newLines = 0;
            if (c == 'n' && TryReadReference(source[i..], out var isPerson, out var id, out var consumed))
            {
                Append(buffer, ref length, isPerson ? "@" : "[引用:");
                Append(buffer, ref length, id);
                Append(buffer, ref length, isPerson ? "…" : "…]");
                i += consumed;
                continue;
            }
            buffer[length++] = c;
            i++;
        }

        if (length == 0) return "（本文なし）";
        if (length > MaxLength)
        {
            length = char.IsHighSurrogate(buffer[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            buffer[length++] = '…';
        }
        ReadOnlySpan<char> result = buffer[..length];
        return result.SequenceEqual(content) ? content : new string(result); // 直す所が無ければ元の文字列を使い回す
    }

    static void Append(Span<char> buffer, ref int length, ReadOnlySpan<char> text)
    {
        text.CopyTo(buffer[length..]);
        length += text.Length;
    }

    /// <summary>NIP-21 の参照（nostr:npub1… など）。id は目印にする先頭6文字。</summary>
    static bool TryReadReference(ReadOnlySpan<char> text, out bool isPerson, out ReadOnlySpan<char> id, out int consumed)
    {
        id = default;
        consumed = 0;
        isPerson = false;
        if (!Skip(ref text, ref consumed, "nostr:")) return false;
        if (Skip(ref text, ref consumed, "npub1") || Skip(ref text, ref consumed, "nprofile1")) isPerson = true;
        else if (!Skip(ref text, ref consumed, "note1") && !Skip(ref text, ref consumed, "nevent1") && !Skip(ref text, ref consumed, "naddr1")) return false;

        var length = 0;
        while (length < text.Length && IsBech32(text[length])) length++;
        if (length < IdLength) return false;
        id = text[..IdLength];
        consumed += length;
        return true;
    }

    static bool Skip(ref ReadOnlySpan<char> text, ref int consumed, ReadOnlySpan<char> prefix)
    {
        if (!text.StartsWith(prefix)) return false;
        text = text[prefix.Length..];
        consumed += prefix.Length;
        return true;
    }

    static bool IsBech32(char c) => c is '0' or >= '2' and <= '9' or 'a' or >= 'c' and <= 'h' or >= 'j' and <= 'n' or >= 'p' and <= 'z';

    public static string RelativeTime(DateTimeOffset created, DateTimeOffset now) => (now - created) switch
    {
        { TotalSeconds: < 10 } => "たった今",
        { TotalMinutes: < 1 } d => $"{(int)d.TotalSeconds}秒前",
        { TotalHours: < 1 } d => $"{(int)d.TotalMinutes}分前",
        { TotalDays: < 1 } d => $"{(int)d.TotalHours}時間前",
        _ => created.ToLocalTime().ToString("M/d HH:mm"),
    };
}
