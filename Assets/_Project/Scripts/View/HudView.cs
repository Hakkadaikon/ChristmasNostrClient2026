using System;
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
    [SerializeField] internal TMP_Text versionLabel, punchCount, postCount, restoreLabel, modeLabel;
    [SerializeField] internal Image[] relayLamps;
    [SerializeField] internal TMP_Text[] relayLabels;
    [SerializeField] internal Button settingsButton, closeButton, restoreButton, topButton, resetButton, modeButton;
    [SerializeField] internal GameObject settingsPanel;
    [SerializeField] internal Slider punchSlider, runSlider, ballSlider, snowSlider, sfxSlider;
    [SerializeField] internal TMP_Text punchValue, runValue, ballValue, snowValue, sfxValue;

    [Inject]
    public void Construct(TimelineViewModel timeline, TimelineView timelineView, KaratekaViewModel karateka, SettingsViewModel settings,
        RelayStatusViewModel relays, AttackViewModel attack)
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
        OnClick(restoreButton, () => timeline.RestoreCommand.Execute(Unit.Default));
        timeline.IsAtTop.Subscribe(x => topButton.gameObject.SetActive(!x)).AddTo(this);
        OnClick(topButton, timelineView.ScrollToTop);

        attack.Mode.Subscribe(x => modeLabel.text = x switch
        {
            AttackMode.Karate => "空手家のパンチ　<size=70%>スペースキーで酔っぱらいへ</size>",
            AttackMode.Bottle => "NI57721の酒瓶　<size=70%>スペースキーで雪玉へ</size>",
            _ => "雪玉　<size=70%>スペースキーで空手家へ</size>",
        }).AddTo(this);
        OnClick(modeButton, () => attack.ToggleCommand.Execute(Unit.Default));

        settings.IsOpen.Subscribe(settingsPanel.SetActive).AddTo(this);
        OnClick(settingsButton, () => settings.ToggleOpenCommand.Execute(Unit.Default));
        OnClick(closeButton, () => settings.IsOpen.Value = false);
        OnClick(resetButton, () => karateka.ResetCommand.Execute(Unit.Default));

        Bind(punchSlider, punchValue, settings.PunchesPerSecond, "{0:F1} 本/秒");
        Bind(runSlider, runValue, settings.RunSpeed, "{0:F1} m/秒");
        Bind(ballSlider, ballValue, settings.SnowballSpeed, "{0:F0} km/h");
        Bind(snowSlider, snowValue, settings.SnowAmount, "{0:F0}%", 100);
        Bind(sfxSlider, sfxValue, settings.SfxVolume, "{0:F0}%", 100);
    }

    void OnClick(Button button, Action action) =>
        button.OnClickAsObservable().Subscribe(action, static (_, run) => run()).AddTo(this);

    void Bind(Slider slider, TMP_Text label, SettingProperty<float> property, string format, float scale = 1)
    {
        slider.minValue = property.Min;
        slider.maxValue = property.Max;
        property.Subscribe(x =>
        {
            slider.SetValueWithoutNotify(x);
            label.SetTextFormat(format, x * scale);
        }).AddTo(this);
        slider.onValueChanged.AsObservable().Subscribe(x => property.Value = x).AddTo(this);
    }
}