using System;
using R3;

namespace XmasNostr.ViewModel;

public enum AttackMode { Snowball, Karate }

/// <summary>看板をクリックしたときの吹き飛ばし方。雪玉か、空手家の突きか。</summary>
public sealed class AttackViewModel : IDisposable
{
    readonly ReactiveProperty<AttackMode> mode = new(AttackMode.Snowball);

    public AttackViewModel() => ToggleCommand = new(_ =>
        mode.Value = mode.Value is AttackMode.Snowball ? AttackMode.Karate : AttackMode.Snowball);

    public ReadOnlyReactiveProperty<AttackMode> Mode => mode;
    public ReactiveCommand<Unit> ToggleCommand { get; }

    public void Dispose()
    {
        ToggleCommand.Dispose();
        mode.Dispose();
    }
}
