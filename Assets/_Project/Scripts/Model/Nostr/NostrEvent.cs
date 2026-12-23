namespace XmasNostr.Model.Nostr;

/// <summary>NIP-01 のイベント。項目の不足や型違いがあれば読まない（リレーは信頼しない）。</summary>
[JsonRecord]
public sealed partial record NostrEvent(
    string Id,
    [JsonName("pubkey")] string PubKey,
    long CreatedAt,
    int Kind,
    string[][] Tags,
    string Content,
    string Sig)
{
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
