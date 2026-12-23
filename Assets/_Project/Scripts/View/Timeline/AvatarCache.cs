using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using XmasNostr.Model.Images;

namespace XmasNostr.View;

/// <summary>
/// アイコン画像を取り寄せてテクスチャにする。同じURLは1度だけ取得し、しばらく使われないものから捨てる。
/// 通信と展開は背景スレッドで行い、描画を止めない。
/// </summary>
public sealed class AvatarCache : IDisposable
{
    const int Capacity = 256; // 1枚あたり約200KB
    const int MaxParallel = 6;

    sealed class Entry(string url)
    {
        public string Url => url;
        public AsyncLazy<Texture2D> Load;
        public Texture2D Texture;
    }

    readonly ImageFetcher fetcher = new();
    readonly SemaphoreSlim slots = new(MaxParallel, MaxParallel);
    readonly CancellationTokenSource cts = new();
    readonly Dictionary<string, LinkedListNode<Entry>> byUrl = [];
    readonly LinkedList<Entry> recent = new(); // 先頭ほど最近使った

    /// <summary>メインスレッドから呼ぶ。読めない画像は null。</summary>
    public UniTask<Texture2D> GetAsync(string url)
    {
        if (byUrl.TryGetValue(url, out var node)) recent.Remove(node);
        else
        {
            var entry = new Entry(url);
            entry.Load = UniTask.Lazy(() => LoadAsync(entry, cts.Token));
            byUrl[url] = node = new LinkedListNode<Entry>(entry);
        }
        recent.AddFirst(node);
        while (recent.Count > Capacity)
        {
            var last = recent.Last.Value;
            recent.RemoveLast();
            byUrl.Remove(last.Url);
            if (last.Texture != null) UnityEngine.Object.Destroy(last.Texture);
        }
        return node.Value.Load.Task;
    }

    async UniTask<Texture2D> LoadAsync(Entry entry, CancellationToken ct)
    {
        await slots.WaitAsync(ct);
        byte[] pixels;
        try
        {
            pixels = await Task.Run(async () => AvatarDecoder.Decode(await fetcher.FetchAsync(entry.Url, ct)), ct);
        }
        finally
        {
            slots.Release();
        }
        await UniTask.SwitchToMainThread(ct);
        // 待っている間に捨てられていたら、テクスチャを作っても誰も片付けない
        if (pixels is null || !byUrl.TryGetValue(entry.Url, out var node) || node.Value != entry) return null;
        return entry.Texture = ToTexture(pixels);
    }

    internal static Texture2D ToTexture(byte[] pixels)
    {
        var texture = new Texture2D(AvatarDecoder.Size, AvatarDecoder.Size, TextureFormat.RGBA32, true)
        {
            name = "Avatar",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 4,
        };
        texture.SetPixelData(pixels, 0);
        texture.Apply(true, true);
        return texture;
    }

    public void Dispose()
    {
        cts.Cancel();
        fetcher.Dispose();
        foreach (var entry in recent)
            if (entry.Texture != null) UnityEngine.Object.Destroy(entry.Texture);
        recent.Clear();
        byUrl.Clear();
    }
}
