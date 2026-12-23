using System;
using SkiaSharp;

namespace XmasNostr.Model.Images;

/// <summary>PNG / JPEG / WebP / GIF を、中央を切り抜いた正方形の RGBA にする。どのスレッドからでも呼べる。</summary>
public static class AvatarDecoder
{
    public const int Size = 192;
    const long MaxPixels = 36_000_000; // 展開すると巨大になる画像でメモリを使い切らないため

    /// <returns>下の行から並んだ RGBA32（Unity のテクスチャと同じ並び）。読めなければ null</returns>
    public static byte[] Decode(byte[] encoded)
    {
        if (encoded is null || encoded.Length == 0) return null;
        using var data = SKData.CreateCopy(encoded);
        using var codec = SKCodec.Create(data);
        if (codec is null) return null;
        var full = codec.Info;
        if (full.Width <= 0 || full.Height <= 0 || (long)full.Width * full.Height > MaxPixels) return null;

        // JPEG などは縮小しながら読める
        var wanted = Math.Min(1f, Size * 2f / Math.Min(full.Width, full.Height));
        var scaled = codec.GetScaledDimensions(wanted);
        using var source = new SKBitmap(new SKImageInfo(scaled.Width, scaled.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(source.Info, source.GetPixels()) != SKCodecResult.Success) return null;

        using var square = new SKBitmap(new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var image = SKImage.FromBitmap(source))
        using (var canvas = new SKCanvas(square))
        {
            canvas.Clear(SKColors.White);
            canvas.Translate(Size / 2f, Size / 2f);
            canvas.Scale(1, -1);
            Orient(canvas, codec.EncodedOrigin);
            var side = Math.Min(source.Width, source.Height);
            var from = SKRect.Create((source.Width - side) / 2f, (source.Height - side) / 2f, side, side);
            canvas.DrawImage(image, from, SKRect.Create(-Size / 2f, -Size / 2f, Size, Size), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), null);
        }
        return square.Bytes;
    }

    /// <summary>写真に記録された向き（EXIF）を反映する。</summary>
    static void Orient(SKCanvas canvas, SKEncodedOrigin origin)
    {
        var (flipX, flipY, degrees) = origin switch
        {
            SKEncodedOrigin.TopRight => (-1, 1, 0),
            SKEncodedOrigin.BottomRight => (1, 1, 180),
            SKEncodedOrigin.BottomLeft => (1, -1, 0),
            SKEncodedOrigin.LeftTop => (-1, 1, 90),
            SKEncodedOrigin.RightTop => (1, 1, 90),
            SKEncodedOrigin.RightBottom => (1, -1, 90),
            SKEncodedOrigin.LeftBottom => (1, 1, 270),
            _ => (1, 1, 0),
        };
        canvas.Scale(flipX, flipY);
        canvas.RotateDegrees(degrees);
    }
}
