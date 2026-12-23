using System;
using System.Text.Json;

namespace XmasNostr.Model.Nostr;

public enum RelayMessageType { Event, Eose, Closed, Notice }

/// <summary>リレーから届く通知。</summary>
/// <param name="Subscription">購読の名前（Notice では null）</param>
/// <param name="Text">Notice の文面（それ以外は null）</param>
/// <param name="Event">Event の中身（それ以外は null）</param>
public readonly record struct RelayMessage(RelayMessageType Type, string Subscription, string Text, NostrEvent Event)
{
    /// <summary>受信したバイト列から、途中の木構造を作らずに直接読む。壊れたものや使わない種類は false。</summary>
    public static bool TryRead(ReadOnlySpan<byte> utf8, out RelayMessage message)
    {
        message = default;
        try
        {
            var reader = new Utf8JsonReader(utf8);
            if (!reader.Read() || reader.TokenType is not JsonTokenType.StartArray || !reader.Read()) return false;
            RelayMessageType? known = reader.TokenType switch
            {
                not JsonTokenType.String => null,
                _ when reader.ValueTextEquals("EVENT"u8) => RelayMessageType.Event,
                _ when reader.ValueTextEquals("EOSE"u8) => RelayMessageType.Eose,
                _ when reader.ValueTextEquals("CLOSED"u8) => RelayMessageType.Closed,
                _ when reader.ValueTextEquals("NOTICE"u8) => RelayMessageType.Notice,
                _ => null,
            };
            if (known is not { } type || !reader.Read() || reader.TokenType is not JsonTokenType.String) return false;
            var text = reader.GetString();
            NostrEvent ev = null;
            if (type is RelayMessageType.Event && (!reader.Read() || !NostrEvent.TryRead(ref reader, out ev))) return false;

            // 最後まで正しい JSON であることを確かめる
            while (reader.Read()) { }
            message = type is RelayMessageType.Notice ? new(type, null, text, null) : new(type, text, null, ev);
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return false;
        }
    }
}
