using System;
using System.Globalization;
using System.Text;
using NBitcoin.Secp256k1;

namespace XmasNostr.Model.Nostr;

/// <summary>イベントIDの再計算と BIP-340 Schnorr 署名の検証。</summary>
public static class NostrEventVerifier
{
    public static bool Verify(NostrEvent ev)
    {
        if (!Hex.TryDecode(ev.Id, 32, out var id)) return false;
        if (!Hex.TryDecode(ev.PubKey, 32, out var pub)) return false;
        if (!Hex.TryDecode(ev.Sig, 64, out var sig)) return false;

        // NIP-01 は制御文字をそのまま入れる規定だが、\u00XX で計算する実装も多いので両方認める
        if (!id.AsSpan().SequenceEqual(ComputeId(ev, false)) && !id.AsSpan().SequenceEqual(ComputeId(ev, true))) return false;

        return ECXOnlyPubKey.TryCreate(pub, out var key)
            && SecpSchnorrSignature.TryCreate(sig, out var schnorr)
            && key.SigVerifyBIP340(schnorr, id);
    }

    public static byte[] ComputeId(NostrEvent ev, bool escapeControlChars = false)
    {
        var sb = new StringBuilder(ev.Content.Length + 256);
        sb.Append("[0,");
        AppendString(sb, ev.PubKey, escapeControlChars);
        sb.Append(',').Append(ev.CreatedAt.ToString(CultureInfo.InvariantCulture));
        sb.Append(',').Append(ev.Kind.ToString(CultureInfo.InvariantCulture)).Append(",[");
        for (var i = 0; i < ev.Tags.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('[');
            for (var j = 0; j < ev.Tags[i].Count; j++)
            {
                if (j > 0) sb.Append(',');
                AppendString(sb, ev.Tags[i][j], escapeControlChars);
            }
            sb.Append(']');
        }
        sb.Append("],");
        AppendString(sb, ev.Content, escapeControlChars);
        sb.Append(']');
        using var sha = System.Security.Cryptography.SHA256.Create(); // Secp256k1 側にも同名の型がある
        return sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    static void AppendString(StringBuilder sb, string value, bool escapeControlChars)
    {
        sb.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                default:
                    if (escapeControlChars && c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}

public static class Hex
{
    public static bool TryDecode(string hex, int expectedBytes, out byte[] bytes)
    {
        bytes = null;
        if (hex is null || hex.Length != expectedBytes * 2) return false;
        var result = new byte[expectedBytes];
        for (var i = 0; i < expectedBytes; i++)
        {
            int hi = Nibble(hex[i * 2]), lo = Nibble(hex[i * 2 + 1]);
            if (hi < 0 || lo < 0) return false;
            result[i] = (byte)(hi << 4 | lo);
        }
        bytes = result;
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