using System;

namespace XmasNostr.Model.Nostr;

public static class Hex
{
    /// <summary>bytes をちょうど埋める長さの小文字hexだけを受け付ける。</summary>
    public static bool TryDecode(ReadOnlySpan<char> hex, Span<byte> bytes)
    {
        if (hex.Length != bytes.Length * 2) return false;
        for (var i = 0; i < bytes.Length; i++)
        {
            int hi = Nibble(hex[i * 2]), lo = Nibble(hex[i * 2 + 1]);
            if ((hi | lo) < 0) return false;
            bytes[i] = (byte)(hi << 4 | lo);
        }
        return true;
    }

    // NIP-01 は小文字hexのみ
    static int Nibble(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        _ => -1,
    };
}
