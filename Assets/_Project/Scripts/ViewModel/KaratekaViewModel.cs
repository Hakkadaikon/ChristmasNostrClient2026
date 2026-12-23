using System;
using MessagePipe;
using R3;

namespace XmasNostr.ViewModel;

/// <summary>空手家。突きの本数と速さを持つ（体の動きは View の担当）。</summary>
public sealed class KaratekaViewModel : IDisposable
{
    const int MilestoneInterval = 100;

    readonly SettingsViewModel settings;
    readonly IPublisher<PunchMilestone> milestonePublisher;
    readonly IDisposable resetSubscription;

    public KaratekaViewModel(SettingsViewModel settings, IPublisher<PunchMilestone> milestonePublisher)
    {
        this.settings = settings;
        this.milestonePublisher = milestonePublisher;
        resetSubscription = ResetCommand.Subscribe(settings, static (_, s) => s.TotalPunches.Value = 0);
    }

    public ReadOnlyReactiveProperty<long> PunchCount => settings.TotalPunches;
    public ReadOnlyReactiveProperty<float> PunchesPerSecond => settings.PunchesPerSecond;
    public ReadOnlyReactiveProperty<float> RunSpeed => settings.RunSpeed;
    public ReactiveCommand<Unit> ResetCommand { get; } = new();

    /// <summary>拳が伸びきった瞬間に View から呼ばれる。</summary>
    public void RegisterPunch()
    {
        var total = ++settings.TotalPunches.Value;
        if (total % MilestoneInterval == 0) milestonePublisher.Publish(new PunchMilestone(total));
    }

    public void Dispose()
    {
        resetSubscription.Dispose();
        ResetCommand.Dispose();
    }
}