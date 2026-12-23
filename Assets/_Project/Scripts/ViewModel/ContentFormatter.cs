using System;
using System.Text.RegularExpressions;

namespace XmasNostr.ViewModel;

/// <summary>投稿本文を看板に書ける形に整える。</summary>
public static class ContentFormatter
{
    public const int MaxLength = 1200;

    static readonly Regex NostrReference = new(@"nostr:(npub|nprofile|note|nevent|naddr)1([02-9ac-hj-np-z]{6})[02-9ac-hj-np-z]*", RegexOptions.Compiled);
    static readonly Regex BlankLines = new(@"\n{3,}", RegexOptions.Compiled);

    public static string Format(string content)
    {
        var text = content.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        text = NostrReference.Replace(text, m => m.Groups[1].Value is "npub" or "nprofile"
            ? $"@{m.Groups[2].Value}…"
            : $"[引用:{m.Groups[2].Value}…]");
        text = BlankLines.Replace(text, "\n\n");
        if (text.Length > MaxLength)
        {
            var end = char.IsHighSurrogate(text[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            text = text[..end] + "…";
        }
        return text.Length == 0 ? "（本文なし）" : text;
    }

    public static string RelativeTime(DateTimeOffset created, DateTimeOffset now)
    {
        var d = now - created;
        if (d.TotalSeconds < 10) return "たった今";
        if (d.TotalMinutes < 1) return $"{(int)d.TotalSeconds}秒前";
        if (d.TotalHours < 1) return $"{(int)d.TotalMinutes}分前";
        if (d.TotalDays < 1) return $"{(int)d.TotalHours}時間前";
        return created.ToLocalTime().ToString("M/d HH:mm");
    }
}