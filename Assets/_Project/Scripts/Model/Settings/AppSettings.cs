using MemoryPack;

namespace XmasNostr.Model.Settings;

/// <summary>保存対象の設定（MemoryPack）。項目を足すときは末尾に追加する。</summary>
[MemoryPackable]
public sealed partial class AppSettings
{
    public float PunchesPerSecond { get; set; } = 2f;
    public float RunSpeed { get; set; } = 3.5f;
    public float SnowAmount { get; set; } = 0.6f;
    public float SfxVolume { get; set; } = 0.35f;
    public long TotalPunches { get; set; }
}