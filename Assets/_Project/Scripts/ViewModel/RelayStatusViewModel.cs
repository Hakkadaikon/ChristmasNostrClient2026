using System;
using System.Collections.Generic;
using System.Threading;
using R3;
using XmasNostr.Model.Nostr;
using ZLinq;

namespace XmasNostr.ViewModel;

public sealed class RelayStatusViewModel : IDisposable
{
    public sealed record Relay(string Name, ReadOnlyReactiveProperty<RelayState> State);

    readonly CompositeDisposable disposables = new();

    public RelayStatusViewModel(INostrTimelineService service)
    {
        var context = SynchronizationContext.Current;
        Relays = service.Relays.AsValueEnumerable().Select(x =>
        {
            var state = context is not null ? x.State.ObserveOn(context) : x.State;
            return new Relay(PostViewModel.ShortRelayName(x.Uri.Host), state.ToReadOnlyReactiveProperty(x.State.CurrentValue).AddTo(disposables));
        }).ToArray();
    }

    public IReadOnlyList<Relay> Relays { get; }

    public static string Label(RelayState state) => state switch
    {
        RelayState.Connected => "接続中",
        RelayState.Connecting => "接続しています",
        RelayState.Reconnecting => "再接続待ち",
        _ => "停止",
    };

    public void Dispose() => disposables.Dispose();
}