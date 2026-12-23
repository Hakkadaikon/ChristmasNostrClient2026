using Cysharp.Text;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using XmasNostr.Model.Nostr;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>画面に重ねる表示。題名、リレーの状態、突きの本数、設定。</summary>
public sealed class HudView : MonoBehaviour
{
    [SerializeField] internal TMP_Text versionLabel, punchCount, postCount, restoreLabel;
    [SerializeField] internal Image[] relayLamps;
    [SerializeField] internal TMP_Text[] relayLabels;
    [SerializeField] internal Button settingsButton, closeButton, restoreButton, topButton, resetButton;
    [SerializeField] internal GameObject settingsPanel;
    [SerializeField] internal Slider punchSlider, runSlider, snowSlider, sfxSlider;
    [SerializeField] internal TMP_Text punchValue, runValue, snowValue, sfxValue;

    [Inject]
    public void Construct(TimelineViewModel timeline, TimelineView timelineView, KaratekaViewModel karateka, SettingsViewModel settings, RelayStatusViewModel relays)
    {
        versionLabel.text = $"v{Application.version}";
        karateka.PunchCount.Subscribe(x => punchCount.SetTextFormat("{0:N0}", x)).AddTo(this);
        timeline.PostCount.Subscribe(x => postCount.SetTextFormat("投稿 {0} 件", x)).AddTo(this);

        for (var i = 0; i < relayLabels.Length && i < relays.Relays.Count; i++)
        {
            var (lamp, label, relay) = (relayLamps[i], relayLabels[i], relays.Relays[i]);
            relay.State.Subscribe(state =>
            {
                label.SetTextFormat("{0}  {1}", relay.Name, RelayStatusViewModel.Label(state));
                lamp.color = state switch
                {
                    RelayState.Connected => new Color(0.35f, 0.95f, 0.5f),
                    RelayState.Stopped => new Color(0.95f, 0.35f, 0.3f),
                    _ => new Color(1f, 0.78f, 0.3f),
                };
            }).AddTo(this);
        }

        timeline.BlownCount.Subscribe(x =>
        {
            restoreButton.gameObject.SetActive(x > 0);
            restoreLabel.SetTextFormat("投稿を戻す（{0}）", x);
        }).AddTo(this);
        restoreButton.OnClickAsObservable().Subscribe(_ => timeline.RestoreCommand.Execute(Unit.Default)).AddTo(this);
        timeline.IsAtTop.Subscribe(x => topButton.gameObject.SetActive(!x)).AddTo(this);
        topButton.OnClickAsObservable().Subscribe(_ => timelineView.ScrollToTop()).AddTo(this);

        settings.IsOpen.Subscribe(settingsPanel.SetActive).AddTo(this);
        settingsButton.OnClickAsObservable().Subscribe(_ => settings.ToggleOpenCommand.Execute(Unit.Default)).AddTo(this);
        closeButton.OnClickAsObservable().Subscribe(_ => settings.IsOpen.Value = false).AddTo(this);
        resetButton.OnClickAsObservable().Subscribe(_ => karateka.ResetCommand.Execute(Unit.Default)).AddTo(this);

        Bind(punchSlider, punchValue, settings.PunchesPerSecond, SettingsViewModel.PunchesPerSecondMin, SettingsViewModel.PunchesPerSecondMax, "{0:F1} 本/秒", 1);
        Bind(runSlider, runValue, settings.RunSpeed, SettingsViewModel.RunSpeedMin, SettingsViewModel.RunSpeedMax, "{0:F1} m/秒", 1);
        Bind(snowSlider, snowValue, settings.SnowAmount, SettingsViewModel.SnowAmountMin, SettingsViewModel.SnowAmountMax, "{0:F0}%", 100);
        Bind(sfxSlider, sfxValue, settings.SfxVolume, SettingsViewModel.SfxVolumeMin, SettingsViewModel.SfxVolumeMax, "{0:F0}%", 100);
    }

    void Bind(Slider slider, TMP_Text label, ReactiveProperty<float> property, float min, float max, string format, float scale)
    {
        slider.minValue = min;
        slider.maxValue = max;
        property.Subscribe(x =>
        {
            slider.SetValueWithoutNotify(x);
            label.SetTextFormat(format, x * scale);
        }).AddTo(this);
        slider.onValueChanged.AsObservable().Subscribe(x => property.Value = x).AddTo(this);
    }
}