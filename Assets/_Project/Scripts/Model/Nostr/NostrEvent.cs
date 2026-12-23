using System;
using System.Collections.Generic;
using System.Text.Json;

namespace XmasNostr.Model.Nostr;

/// <summary>NIP-01 のイベント。</summary>
public sealed record NostrEvent(
    string Id,
    string PubKey,
    long CreatedAt,
    int Kind,
    IReadOnlyList<IReadOnlyList<string>> Tags,
    string Content,
    string Sig)
{
    public static bool TryParse(JsonElement json, out NostrEvent ev)
    {
        ev = null;
        try
        {
            if (json.ValueKind != JsonValueKind.Object) return false;
            var tags = new List<IReadOnlyList<string>>();
            foreach (var tag in json.GetProperty("tags").EnumerateArray())
            {
                var items = new List<string>(tag.GetArrayLength());
                foreach (var item in tag.EnumerateArray()) items.Add(item.GetString() ?? "");
                tags.Add(items);
            }
            ev = new NostrEvent(
                json.GetProperty("id").GetString() ?? "",
                json.GetProperty("pubkey").GetString() ?? "",
                json.GetProperty("created_at").GetInt64(),
                json.GetProperty("kind").GetInt32(),
                tags,
                json.GetProperty("content").GetString() ?? "",
                json.GetProperty("sig").GetString() ?? "");
            return true;
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return false; // リレーは信頼しない。壊れたイベントは黙って捨てる
        }
    }

    /// <summary>NIP-36 の閲覧注意タグ。無ければ null。</summary>
    public string ContentWarning
    {
        get
        {
            foreach (var tag in Tags)
                if (tag.Count > 0 && tag[0] == "content-warning")
                    return tag.Count > 1 ? tag[1] : "";
            return null;
        }
    }
}