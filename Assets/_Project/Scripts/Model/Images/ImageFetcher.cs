using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace XmasNostr.Model.Images;

/// <summary>外部の画像を取得する。失敗・時間切れ・大きすぎるものは null。</summary>
/// <param name="handler">転送先も調べるため、自動では転送に従わないもの</param>
public sealed class ImageFetcher(HttpMessageHandler handler) : IDisposable
{
    public const int MaxBytes = 8 * 1024 * 1024;
    const int MaxRedirects = 4;
    static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(15);

    readonly HttpClient http = new(handler)
    {
        Timeout = Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders =
        {
            { "User-Agent", "Mozilla/5.0 (compatible)" },
            { "Accept", "image/webp,image/png,image/jpeg,image/gif;q=0.9" },
        },
    };

    public ImageFetcher() : this(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { }

    public async Task<byte[]> FetchAsync(string url, CancellationToken ct)
    {
        if (!ImageUrl.TryParse(url, out var uri)) return null;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeLimit);
        try
        {
            for (var i = 0; i <= MaxRedirects; i++)
            {
                using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
                switch (response)
                {
                    case { IsSuccessStatusCode: true }:
                        return await ReadAsync(response.Content, limit.Token).ConfigureAwait(false);
                    case { StatusCode: >= HttpStatusCode.Ambiguous and < HttpStatusCode.BadRequest, Headers.Location: { } location }:
                        uri = new Uri(uri, location);
                        if (!ImageUrl.IsAllowed(uri)) return null;
                        break;
                    default:
                        return null;
                }
            }
            return null;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null; // 相手のサーバーの都合で起きること。看板はオーナメントのまま表示する
        }
    }

    static async Task<byte[]> ReadAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxBytes) return null;
        using var stream = await content.ReadAsStreamAsync().ConfigureAwait(false);
        using var result = new MemoryStream();
        var buffer = new byte[32 * 1024];
        while (await stream.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false) is var read and > 0)
        {
            if (result.Length + read > MaxBytes) return null;
            result.Write(buffer, 0, read);
        }
        return result.ToArray();
    }

    public void Dispose() => http.Dispose();
}
