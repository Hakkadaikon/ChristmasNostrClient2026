using System;
using R3;

namespace XmasNostr.ViewModel;

public enum AttackMode { Snowball, Karate, Bottle }

/// <summary>看板をクリックしたときの吹き飛ばし方。雪玉か、空手家の突きか、酔っぱらいの酒瓶か。</summary>
public sealed class AttackViewModel : IDisposable
{
    readonly ReactiveProperty<AttackMode> mode = new(AttackMode.Snowball);

    public AttackViewModel() => ToggleCommand = new(_ =>
        mode.Value = Next(mode.Value));

    public ReadOnlyReactiveProperty<AttackMode> Mode => mode;
    public ReactiveCommand<Unit> ToggleCommand { get; }

    public static AttackMode Next(AttackMode mode) => mode switch
    {
        AttackMode.Snowball => AttackMode.Karate,
        AttackMode.Karate => AttackMode.Bottle,
        _ => AttackMode.Snowball,
    };

    public void Dispose()
    {
        ToggleCommand.Dispose();
        mode.Dispose();
    }
}
