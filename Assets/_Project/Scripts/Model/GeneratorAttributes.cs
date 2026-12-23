using System;

namespace XmasNostr.Model;

// Tools/Generators のソースジェネレーターへの指示。実行時には何もしない

/// <summary>設定項目の範囲。範囲外の保存値は読み込み時に収める。</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SettingAttribute(double min, double max = double.PositiveInfinity) : Attribute
{
    public double Min => min;
    public double Max => max;
    /// <summary>絶えず変わる値。保存を間引く。</summary>
    public bool Frequent { get; init; }
}

/// <summary>設定クラスの [Setting] 項目から、ReactiveProperty と読み書きを生成する。</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GenerateSettingsAttribute(Type settings) : Attribute
{
    public Type Settings => settings;
}

/// <summary>enum に、snake_case の名前から変換する「型名Names」を生成する。</summary>
[AttributeUsage(AttributeTargets.Enum)]
public sealed class SnakeCaseNamesAttribute : Attribute;
