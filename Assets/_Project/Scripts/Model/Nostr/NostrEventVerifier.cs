using System;
using System.Buffers;
using System.Buffers.Text;
using System.Text;
using NBitcoin.Secp256k1;

namespace XmasNostr.Model.Nostr;

/// <summary>イベントIDの再計算と BIP-340 Schnorr 署名の検証。</summary>
public static class NostrEventVerifier
{
    const int HashLength = 32;

    [ThreadStatic] static System.Security.Cryptography.SHA256 sha; // Secp256k1 側にも同名の型がある

    public static bool Verify(NostrEvent ev)
    {
        Span<byte> id = stackalloc byte[HashLength];
        Span<byte> pub = stackalloc byte[32];
        Span<byte> sig = stackalloc byte[64];
        if (!Hex.TryDecode(ev.Id, id) || !Hex.TryDecode(ev.PubKey, pub) || !Hex.TryDecode(ev.Sig, sig)) return false;

        // NIP-01 は制御文字をそのまま入れる規定だが、\u00XX で計算する実装も多いので両方認める
        Span<byte> computed = stackalloc byte[HashLength];
        ComputeId(ev, false, computed);
        if (!id.SequenceEqual(computed))
        {
            ComputeId(ev, true, computed);
            if (!id.SequenceEqual(computed)) return false;
        }

        return ECXOnlyPubKey.TryCreate(pub, out var key)
            && SecpSchnorrSignature.TryCreate(sig, out var schnorr)
            && key.SigVerifyBIP340(schnorr, id);
    }

    public static byte[] ComputeId(NostrEvent ev, bool escapeControlChars = false)
    {
        var hash = new byte[HashLength];
        ComputeId(ev, escapeControlChars, hash);
        return hash;
    }

    static void ComputeId(NostrEvent ev, bool escapeControlChars, Span<byte> hash)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(CanonicalWriter.MaxLength(ev, escapeControlChars));
        try
        {
            var writer = new CanonicalWriter(buffer, escapeControlChars);
            writer.Write(ev);
            sha ??= System.Security.Cryptography.SHA256.Create();
            if (!sha.TryComputeHash(writer.Written, hash, out _)) throw new InvalidOperationException("hash buffer too small");
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>NIP-01 の正規形 [0,pubkey,created_at,kind,tags,content] を、文字列を経由せず UTF-8 で書く。</summary>
    ref struct CanonicalWriter
    {
        readonly Span<byte> buffer;
        readonly bool escapeControlChars;
        int position;

        public CanonicalWriter(Span<byte> buffer, bool escapeControlChars)
        {
            this.buffer = buffer;
            this.escapeControlChars = escapeControlChars;
            position = 0;
        }

        public readonly ReadOnlySpan<byte> Written => buffer[..position];

        /// <summary>必要な長さの上限。1文字は UTF-8 で3バイト以下、\u00XX なら6バイト。</summary>
        public static int MaxLength(NostrEvent ev, bool escapeControlChars)
        {
            var chars = ev.PubKey.Length + ev.Content.Length;
            var overhead = 64;
            foreach (var tag in ev.Tags)
            {
                overhead += 3 + tag.Length * 3;
                foreach (var item in tag) chars += item.Length;
            }
            return checked(chars * (escapeControlChars ? 6 : 3) + overhead);
        }

        public void Write(NostrEvent ev)
        {
            Raw("[0,"u8);
            Quoted(ev.PubKey);
            Raw(","u8);
            Number(ev.CreatedAt);
            Raw(","u8);
            Number(ev.Kind);
            Raw(",["u8);
            for (var i = 0; i < ev.Tags.Length; i++)
            {
                Raw(i > 0 ? ",["u8 : "["u8);
                var tag = ev.Tags[i];
                for (var j = 0; j < tag.Length; j++)
                {
                    if (j > 0) Raw(","u8);
                    Quoted(tag[j]);
                }
                Raw("]"u8);
            }
            Raw("],"u8);
            Quoted(ev.Content);
            Raw("]"u8);
        }

        void Raw(ReadOnlySpan<byte> bytes)
        {
            bytes.CopyTo(buffer[position..]);
            position += bytes.Length;
        }

        void Number(long value)
        {
            Utf8Formatter.TryFormat(value, buffer[position..], out var written);
            position += written;
        }

        /// <summary>置き換えの要らない区間をまとめて変換する。区切りは必ず ASCII なので、絵文字の途中では切れない。</summary>
        void Quoted(ReadOnlySpan<char> value)
        {
            buffer[position++] = (byte)'"';
            var start = 0;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c >= 0x20 && c != '"' && c != '\\') continue;
                var escape = c switch
                {
                    '"' or '\\' => (byte)c,
                    '\n' => (byte)'n',
                    '\r' => (byte)'r',
                    '\t' => (byte)'t',
                    '\b' => (byte)'b',
                    '\f' => (byte)'f',
                    _ => (byte)0,
                };
                if (escape == 0 && !escapeControlChars) continue;

                Text(value[start..i]);
                start = i + 1;
                buffer[position++] = (byte)'\\';
                if (escape != 0) buffer[position++] = escape;
                else
                {
                    Raw("u00"u8);
                    buffer[position++] = "0123456789abcdef"u8[c >> 4];
                    buffer[position++] = "0123456789abcdef"u8[c & 15];
                }
            }
            Text(value[start..]);
            buffer[position++] = (byte)'"';
        }

        void Text(ReadOnlySpan<char> text) => position += Encoding.UTF8.GetBytes(text, buffer[position..]);
    }
}
