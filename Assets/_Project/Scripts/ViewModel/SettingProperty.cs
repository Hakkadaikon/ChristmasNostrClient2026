using System;
using R3;

namespace XmasNostr.ViewModel;

/// <summary>範囲の決まった設定。範囲外の初期値は収める（NaN は下限になる）。</summary>
public sealed class SettingProperty<T>(T value, T min, T max) : ReactiveProperty<T>(Clamp(value, min, max)) where T : IComparable<T>
{
    public T Min { get; } = min;
    public T Max { get; } = max;

    static T Clamp(T value, T min, T max) => value.CompareTo(min) < 0 ? min : value.CompareTo(max) > 0 ? max : value;
}
