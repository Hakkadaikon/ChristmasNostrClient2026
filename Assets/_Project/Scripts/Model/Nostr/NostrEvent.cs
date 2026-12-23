using System.Collections.Generic;
using System.Text.Json;

namespace XmasNostr.Model.Nostr;

/// <summary>NIP-01 のイベント。</summary>
public sealed record NostrEvent(
    string Id,
    string PubKey,
    long CreatedAt,
    int Kind,
    string[][] Tags,
    string Content,
    string Sig)
{
    /// <summary>
    /// 開き括弧に居る reader から1件読む。項目の不足や型違いは false（リレーは信頼しない）。
    /// 文字列として不正な値では InvalidOperationException が出るので、呼び出し側で捨てる。
    /// </summary>
    internal static bool TryRead(ref Utf8JsonReader reader, out NostrEvent ev)
    {
        ev = null;
        if (reader.TokenType != JsonTokenType.StartObject) return false;
        string id = null, pubKey = null, content = null, sig = null;
        string[][] tags = null;
        long? createdAt = null;
        int? kind = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            bool ok;
            if (reader.ValueTextEquals("id"u8)) ok = TryReadString(ref reader, out id);
            else if (reader.ValueTextEquals("pubkey"u8)) ok = TryReadString(ref reader, out pubKey);
            else if (reader.ValueTextEquals("content"u8)) ok = TryReadString(ref reader, out content);
            else if (reader.ValueTextEquals("sig"u8)) ok = TryReadString(ref reader, out sig);
            else if (reader.ValueTextEquals("tags"u8)) ok = TryReadTags(ref reader, out tags);
            else if (reader.ValueTextEquals("created_at"u8))
            {
                long value = 0;
                ok = reader.Read() && reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out value);
                createdAt = value;
            }
            else if (reader.ValueTextEquals("kind"u8))
            {
                var value = 0;
                ok = reader.Read() && reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out value);
                kind = value;
            }
            else
            {
                reader.Skip();
                ok = true;
            }
            if (!ok) return false;
        }
        if (id is null || pubKey is null || content is null || sig is null || tags is null || createdAt is not { } at || kind is not { } k) return false;
        ev = new NostrEvent(id, pubKey, at, k, tags, content, sig);
        return true;
    }

    static bool TryReadString(ref Utf8JsonReader reader, out string value)
    {
        reader.Read();
        value = reader.TokenType is JsonTokenType.String or JsonTokenType.Null ? reader.GetString() ?? "" : null;
        return value != null;
    }

    static bool TryReadTags(ref Utf8JsonReader reader, out string[][] tags)
    {
        tags = null;
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray) return false;
        List<string[]> all = null;
        List<string> items = null; // 使い回して、タグごとの確保を配列1つだけにする
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.StartArray) return false;
            (items ??= []).Clear();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType is not (JsonTokenType.String or JsonTokenType.Null)) return false;
                items.Add(reader.GetString() ?? "");
            }
            (all ??= []).Add(items.Count == 0 ? [] : items.ToArray());
        }
        tags = all is null ? [] : all.ToArray();
        return true;
    }

    /// <summary>NIP-36 の閲覧注意タグ。無ければ null。</summary>
    public string ContentWarning
    {
        get
        {
            foreach (var tag in Tags)
                if (tag is ["content-warning", .. var rest])
                    return rest is [var reason, ..] ? reason : "";
            return null;
        }
    }
}
