using MemoryPack;

namespace XmasNostr.Model.Settings;

/// <summary>
/// 保存対象の設定（MemoryPack）。項目を足すときは末尾に追加し、
/// 前の版の保存データに無くても初期値が残るよう [SuppressDefaultInitialization] を付ける。
/// [Setting] を付けた項目は、画面用のプロパティ・範囲・読み書きが SettingsViewModel に自動で生える。
/// </summary>
[MemoryPackable]
public sealed partial class AppSettings
{
    [Setting(0.5, 12)] public float PunchesPerSecond { get; set; } = 2f;
    [Setting(0, 9)] public float RunSpeed { get; set; } = 3.5f;
    [Setting(0, 1)] public float SnowAmount { get; set; } = 0.6f;
    [Setting(0, 1)] public float SfxVolume { get; set; } = 0.35f;
    [Setting(0, Frequent = true)] public long TotalPunches { get; set; }
    /// <summary>左クリックで投げる雪玉の速さ (km/h)。</summary>
    [Setting(30, 200), SuppressDefaultInitialization] public float SnowballSpeed { get; set; } = 90;
}
