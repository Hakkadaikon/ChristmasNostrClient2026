using System;
using R3;
using UnityEngine;
using VContainer;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>効果音。素材を使わず、起動時に波形を計算して作る。</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class Sfx : MonoBehaviour
{
    const int Rate = 44100;

    AudioSource source;
    AudioClip punch, hit, toss, bell, clink;
    float lastPunch;

    [Inject]
    public void Construct(SettingsViewModel settings)
    {
        source = GetComponent<AudioSource>();
        settings.SfxVolume.Subscribe(x => source.volume = x).AddTo(this);
        var random = new System.Random(2026);
        float Noise() => (float)random.NextDouble() * 2 - 1;
        float low = 0;
        punch = Make("punch", 0.13f, t => { low += (Noise() - low) * Mathf.Lerp(0.35f, 0.05f, t / 0.13f); return low * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.13f)) * 0.8f; });
        low = 0;
        hit = Make("hit", 0.45f, t => { low += (Noise() - low) * 0.22f; return (low * 1.5f + Mathf.Sin(2 * Mathf.PI * (95 - 90 * t) * t)) * Mathf.Exp(-t * 13) * 0.8f; });
        low = 0;
        toss = Make("toss", 0.28f, t => { low += (Noise() - low) * (0.04f + 0.3f * t); return low * Mathf.Sin(Mathf.PI * t / 0.28f) * 0.7f; });
        bell = Make("bell", 1.1f, t => (Mathf.Sin(2 * Mathf.PI * 1318.5f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 2637 * t) + 0.25f * Mathf.Sin(2 * Mathf.PI * 3951 * t)) * Mathf.Exp(-t * 5) * 0.16f);
        // 厚いガラス瓶の、短く濁った響き
        clink = Make("clink", 0.5f, t => (Mathf.Sin(2 * Mathf.PI * 1730 * t) + 0.7f * Mathf.Sin(2 * Mathf.PI * 2890 * t) + 0.4f * Mathf.Sin(2 * Mathf.PI * 4410 * t)) * Mathf.Exp(-t * 16) * 0.3f);
    }

    static AudioClip Make(string clipName, float seconds, Func<float, float> wave)
    {
        var data = new float[(int)(seconds * Rate)];
        for (var i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1, 1);
        var clip = AudioClip.Create(clipName, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public void Punch()
    {
        if (Time.time - lastPunch < 0.07f) return;
        lastPunch = Time.time;
        source.PlayOneShot(punch, 0.5f);
    }

    /// <param name="shock">豪速球の勢い (0〜1)。強いほど大きな音にする</param>
    public void Hit(float shock) => source.PlayOneShot(hit, 1 + shock * 0.7f);
    public void Toss() => source.PlayOneShot(toss, 0.7f);
    /// <summary>瓶で殴った音。</summary>
    public void Clink() => source.PlayOneShot(clink, 0.8f);
    public void Bell() => source.PlayOneShot(bell, 0.6f);
}