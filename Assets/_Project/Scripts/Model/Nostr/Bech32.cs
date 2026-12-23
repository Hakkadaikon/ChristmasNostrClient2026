using System.Collections.Generic;
using System.Text;

namespace XmasNostr.Model.Nostr;

/// <summary>NIP-19 の npub 表記を作るための bech32 エンコーダ。</summary>
public static class Bech32
{
    const string Charset = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";
    static readonly uint[] Generator = { 0x3b6a57b2, 0x26508e6d, 0x1ea119fa, 0x3d4233dd, 0x2a1462b3 };

    public static string ToNpub(string pubKeyHex) =>
        Hex.TryDecode(pubKeyHex, 32, out var bytes) ? Encode("npub", bytes) : pubKeyHex;

    public static string Encode(string hrp, byte[] data)
    {
        var values = new List<byte>(data.Length * 2);
        int acc = 0, bits = 0;
        foreach (var b in data)
        {
            acc = (acc << 8 | b) & 0xfff;
            bits += 8;
            while (bits >= 5)
            {
                bits -= 5;
                values.Add((byte)(acc >> bits & 31));
            }
        }
        if (bits > 0) values.Add((byte)(acc << (5 - bits) & 31));

        var check = new List<byte>();
        foreach (var c in hrp) check.Add((byte)(c >> 5));
        check.Add(0);
        foreach (var c in hrp) check.Add((byte)(c & 31));
        check.AddRange(values);
        check.AddRange(new byte[6]);
        var poly = Polymod(check) ^ 1;

        var sb = new StringBuilder(hrp).Append('1');
        foreach (var v in values) sb.Append(Charset[v]);
        for (var i = 0; i < 6; i++) sb.Append(Charset[(int)(poly >> 5 * (5 - i) & 31)]);
        return sb.ToString();
    }

    static uint Polymod(List<byte> values)
    {
        uint chk = 1;
        foreach (var v in values)
        {
            var top = chk >> 25;
            chk = (chk & 0x1ffffff) << 5 ^ v;
            for (var i = 0; i < 5; i++)
                if ((top >> i & 1) != 0) chk ^= Generator[i];
        }
        return chk;
    }
}