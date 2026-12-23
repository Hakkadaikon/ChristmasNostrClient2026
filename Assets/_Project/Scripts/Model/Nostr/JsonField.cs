using System.Collections.Generic;
using System.Text.Json;

namespace XmasNostr.Model.Nostr;

/// <summary>項目名に居る reader から値を1つ読む。[JsonRecord] の生成コードが、引数の型で選んで呼ぶ。</summary>
static class JsonField
{
    public static bool TryRead(ref Utf8JsonReader reader, out string value)
    {
        value = reader.Read() && IsText(reader.TokenType) ? reader.GetString() ?? "" : null;
        return value is not null;
    }

    public static bool TryRead(ref Utf8JsonReader reader, out long value)
    {
        value = 0;
        return reader.Read() && reader.TokenType is JsonTokenType.Number && reader.TryGetInt64(out value);
    }

    public static bool TryRead(ref Utf8JsonReader reader, out int value)
    {
        value = 0;
        return reader.Read() && reader.TokenType is JsonTokenType.Number && reader.TryGetInt32(out value);
    }

    public static bool TryRead(ref Utf8JsonReader reader, out string[][] value)
    {
        value = null;
        if (!reader.Read() || reader.TokenType is not JsonTokenType.StartArray) return false;
        List<string[]> all = null;
        List<string> items = null; // 使い回して、タグごとの確保を配列1つだけにする
        while (reader.Read() && reader.TokenType is not JsonTokenType.EndArray)
        {
            if (reader.TokenType is not JsonTokenType.StartArray) return false;
            (items ??= []).Clear();
            while (reader.Read() && reader.TokenType is not JsonTokenType.EndArray)
            {
                if (!IsText(reader.TokenType)) return false;
                items.Add(reader.GetString() ?? "");
            }
            (all ??= []).Add(items is [] ? [] : [.. items]);
        }
        value = all is null ? [] : [.. all];
        return true;
    }

    /// <summary>文字列でなければ読み飛ばして null。</summary>
    public static void ReadOptional(ref Utf8JsonReader reader, out string value)
    {
        reader.Read();
        if (reader.TokenType is JsonTokenType.String)
        {
            value = reader.GetString();
            return;
        }
        value = null;
        reader.Skip();
    }

    static bool IsText(JsonTokenType type) => type is JsonTokenType.String or JsonTokenType.Null;
}
