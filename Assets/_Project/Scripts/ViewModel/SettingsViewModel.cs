using System;
using R3;
using XmasNostr.Model;
using XmasNostr.Model.Settings;

namespace XmasNostr.ViewModel;

/// <summary>
/// 設定。変更が落ち着いたら自動保存する。
/// 各項目の ReactiveProperty・範囲・Load・Snapshot・変更通知は、AppSettings の [Setting] から生成される。
/// </summary>
[GenerateSettings(typeof(AppSettings))]
public sealed partial class SettingsViewModel : IDisposable
{
    readonly ISettingsStore store;
    readonly CompositeDisposable disposables = new();

    public SettingsViewModel(ISettingsStore store)
    {
        this.store = store;
        Load(store.Load());
        OccasionalChanges.Debounce(TimeSpan.FromSeconds(1)).Subscribe(this, static (_, self) => self.Save()).AddTo(disposables);
        FrequentChanges.ThrottleLast(TimeSpan.FromSeconds(15)).Subscribe(this, static (_, self) => self.Save()).AddTo(disposables);
        ToggleOpenCommand.Subscribe(IsOpen, static (_, isOpen) => isOpen.Value = !isOpen.Value).AddTo(disposables);
    }

    public ReactiveProperty<bool> IsOpen { get; } = new(false);
    public ReactiveCommand<Unit> ToggleOpenCommand { get; } = new();

    void Save() => store.Save(Snapshot());

    public void Dispose()
    {
        disposables.Dispose();
        Save();
    }
}
