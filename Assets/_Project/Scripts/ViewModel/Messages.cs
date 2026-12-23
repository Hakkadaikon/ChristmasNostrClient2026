namespace XmasNostr.ViewModel;

// MessagePipe で ViewModel 間を流れるメッセージ

/// <summary>雪玉で投稿が吹き飛んだ。</summary>
public readonly record struct PostBlownAway(string PostId, int TotalBlown);

/// <summary>正拳突きがキリの良い本数に達した。</summary>
public readonly record struct PunchMilestone(long Total);