using System;

namespace XmasNostr.Model.Nostr;

/// <summary>NIP-19 の npub 表記（bech32）。</summary>
public static class Bech32
{
    const string Prefix = "npub1";
    const int DataLength = 52; // 256bit を 5bit ずつに分けた数
    const int ChecksumLength = 6;

    static ReadOnlySpan<byte> Charset => "qpzry9x8gf2tvdw0s3jn54khce6mua7l"u8;

    /// <summary>"npub" の分まで進めたチェックサム。</summary>
    static readonly uint PrefixChecksum = ChecksumOf("npub");

    public static string ToNpub(string pubKeyHex)
    {
        Span<byte> key = stackalloc byte[32];
        if (!Hex.TryDecode(pubKeyHex, key)) return pubKeyHex;

        Span<char> text = stackalloc char[Prefix.Length + DataLength + ChecksumLength];
        Prefix.AsSpan().CopyTo(text);
        var charset = Charset;
        var checksum = PrefixChecksum;
        var at = Prefix.Length;
        uint acc = 0;
        var bits = 0;
        foreach (var b in key)
        {
            acc = acc << 8 | b;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                var value = acc >> bits & 31;
                checksum = Next(checksum, value);
                text[at++] = (char)charset[(int)value];
            }
        }
        var last = acc << (5 - bits) & 31;
        checksum = Next(checksum, last);
        text[at++] = (char)charset[(int)last];

        for (var i = 0; i < ChecksumLength; i++) checksum = Next(checksum, 0);
        checksum ^= 1;
        for (var shift = 25; shift >= 0; shift -= 5) text[at++] = (char)charset[(int)(checksum >> shift & 31)];
        return new string(text);
    }

    static uint ChecksumOf(string humanReadablePart)
    {
        uint checksum = 1;
        foreach (var c in humanReadablePart) checksum = Next(checksum, (uint)c >> 5);
        checksum = Next(checksum, 0);
        foreach (var c in humanReadablePart) checksum = Next(checksum, (uint)c & 31);
        return checksum;
    }

    // 0u - bit は、bit が 1 なら全ビット1、0 なら 0。分岐なしで生成多項式を選ぶ
    static uint Next(uint checksum, uint value)
    {
        var top = checksum >> 25;
        return (checksum & 0x1ffffff) << 5 ^ value
            ^ (0u - (top & 1)) & 0x3b6a57b2
            ^ (0u - (top >> 1 & 1)) & 0x26508e6d
            ^ (0u - (top >> 2 & 1)) & 0x1ea119fa
            ^ (0u - (top >> 3 & 1)) & 0x3d4233dd
            ^ (0u - (top >> 4 & 1)) & 0x2a1462b3;
    }
}
