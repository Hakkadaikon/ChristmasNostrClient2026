using R3;
using UnityEngine;
using VContainer;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>奥・中・手前の3層で雪を降らせる。手前の層は結晶の3Dモデルが回りながら落ちる。</summary>
public sealed class SnowfallView : MonoBehaviour
{
    [SerializeField] internal ParticleSystem[] layers;
    [SerializeField] internal float[] maxRates;

    [Inject]
    public void Construct(SettingsViewModel settings) => settings.SnowAmount.Subscribe(SetAmount).AddTo(this);

    void SetAmount(float amount)
    {
        for (var i = 0; i < layers.Length; i++)
        {
            var emission = layers[i].emission;
            emission.rateOverTime = maxRates[i] * amount;
        }
    }

    void Update()
    {
        // ゆっくり強弱のつく風
        var wind = Mathf.Sin(Time.time * 0.23f) * 0.5f + Mathf.Sin(Time.time * 0.071f + 1) * 0.5f;
        foreach (var layer in layers)
        {
            var velocity = layer.velocityOverLifetime;
            velocity.x = new ParticleSystem.MinMaxCurve(wind - 0.25f, wind + 0.25f);
        }
    }
}