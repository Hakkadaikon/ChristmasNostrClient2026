using System;
using System.Collections.Generic;

namespace XmasNostr.Model.Nostr;

/// <summary>プロフィールを問い合わせる相手をまとめる。同じ人は聞き直さず、返事が無いときだけ間を空けて再度聞く。</summary>
public sealed class ProfileRequestQueue
{
    public const int BatchSize = 100;
    public const int MaxAttempts = 3;
    static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(20);

    sealed class Entry(string pubKey)
    {
        public string PubKey => pubKey;
        public int Attempts;
        public bool Answered;
        public DateTimeOffset RetryAt;
    }

    readonly object gate = new();
    readonly Dictionary<string, Entry> known = [];
    readonly Queue<Entry> fresh = new();
    readonly Queue<Entry> waiting = new(); // 待ち時間は一定なので、先頭ほど早く期限が来る

    public void Add(string pubKey)
    {
        lock (gate)
        {
            if (known.ContainsKey(pubKey)) return;
            var entry = new Entry(pubKey);
            known.Add(pubKey, entry);
            fresh.Enqueue(entry);
        }
    }

    public bool IsKnown(string pubKey)
    {
        lock (gate) return known.ContainsKey(pubKey);
    }

    public void Answered(string pubKey)
    {
        lock (gate)
            if (known.TryGetValue(pubKey, out var entry)) entry.Answered = true;
    }

    /// <summary>いま問い合わせるべき公開鍵。</summary>
    public IReadOnlyList<string> Take(DateTimeOffset now)
    {
        var batch = new List<string>();
        lock (gate)
        {
            while (batch.Count < BatchSize)
            {
                Entry entry;
                if (fresh.Count > 0) entry = fresh.Dequeue();
                else if (waiting.Count > 0 && waiting.Peek().RetryAt <= now) entry = waiting.Dequeue();
                else break;
                if (entry.Answered) continue;
                batch.Add(entry.PubKey);
                if (++entry.Attempts >= MaxAttempts) continue;
                entry.RetryAt = now + RetryAfter;
                waiting.Enqueue(entry);
            }
        }
        return batch;
    }
}
