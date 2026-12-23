using System;
using R3;
using XmasNostr.Model.Settings;

namespace XmasNostr.ViewModel;

/// <summary>設定。変更が落ち着いたら自動保存する。</summary>
public sealed class SettingsViewModel : IDisposable
{
    public const float MinPunchRate = 0.5f, MaxPunchRate = 12f;
    public const float MinRunSpeed = 0f, MaxRunSpeed = 9f;

    readonly ISettingsStore store;
    readonly CompositeDisposable disposables = new();

    public SettingsViewModel(ISettingsStore store)
    {
        this.store = store;
        var s = store.Load();
        PunchesPerSecond = new(Clamp(s.PunchesPerSecond, MinPunchRate, MaxPunchRate));
        RunSpeed = new(Clamp(s.RunSpeed, MinRunSpeed, MaxRunSpeed));
        SnowAmount = new(Clamp(s.SnowAmount, 0f, 1f));
        SfxVolume = new(Clamp(s.SfxVolume, 0f, 1f));
        TotalPunches = new(Math.Max(0, s.TotalPunches));

        Observable.Merge(PunchesPerSecond.AsUnitObservable(), RunSpeed.AsUnitObservable(), SnowAmount.AsUnitObservable(), SfxVolume.AsUnitObservable())
            .Skip(4) // 購読時の初期値
            .Debounce(TimeSpan.FromSeconds(1))
            .Subscribe(_ => Save())
            .AddTo(disposables);
        // 突きは常時増えるので間引いて保存する
        TotalPunches.Skip(1).ThrottleLast(TimeSpan.FromSeconds(15)).Subscribe(_ => Save()).AddTo(disposables);

        ToggleOpenCommand.Subscribe(_ => IsOpen.Value = !IsOpen.Value).AddTo(disposables);
    }

    public ReactiveProperty<float> PunchesPerSecond { get; }
    public ReactiveProperty<float> RunSpeed { get; }
    public ReactiveProperty<float> SnowAmount { get; }
    public ReactiveProperty<float> SfxVolume { get; }
    public ReactiveProperty<long> TotalPunches { get; }
    public ReactiveProperty<bool> IsOpen { get; } = new(false);
    public ReactiveCommand<Unit> ToggleOpenCommand { get; } = new();

    // MathF.Clamp と違い NaN も下限に落とす
    static float Clamp(float v, float min, float max) => v >= min ? Math.Min(v, max) : min;

    void Save() => store.Save(new AppSettings
    {
        PunchesPerSecond = PunchesPerSecond.Value,
        RunSpeed = RunSpeed.Value,
        SnowAmount = SnowAmount.Value,
        SfxVolume = SfxVolume.Value,
        TotalPunches = TotalPunches.Value,
    });

    public void Dispose()
    {
        disposables.Dispose();
        Save();
    }
}