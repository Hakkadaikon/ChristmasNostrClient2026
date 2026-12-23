using System;
using Microsoft.Extensions.Logging;
using ZLogger;

namespace XmasNostr.Model;

/// <summary>ログの文面。書式化のコードは ZLogger のソースジェネレーターが作る。</summary>
static partial class Log
{
    [ZLoggerMessage(LogLevel.Information, "connected {uri}")]
    public static partial void Connected(this ILogger logger, Uri uri);

    [ZLoggerMessage(LogLevel.Warning, "{uri} disconnected: {error} {message}")]
    public static partial void Disconnected(this ILogger logger, Uri uri, string error, string message);

    [ZLoggerMessage(LogLevel.Warning, "no response from {uri}")]
    public static partial void NoResponse(this ILogger logger, Uri uri);

    [ZLoggerMessage(LogLevel.Information, "NOTICE {uri}: {text}")]
    public static partial void Notice(this ILogger logger, Uri uri, string text);

    [ZLoggerMessage(LogLevel.Warning, "invalid signature from {host}: {id}")]
    public static partial void InvalidSignature(this ILogger logger, string host, string id);

    [ZLoggerMessage(LogLevel.Warning, "profile request failed: {error} {message}")]
    public static partial void ProfileRequestFailed(this ILogger logger, string error, string message);

    [ZLoggerMessage(LogLevel.Warning, "settings load failed, using defaults: {message}")]
    public static partial void SettingsLoadFailed(this ILogger logger, string message);

    [ZLoggerMessage(LogLevel.Warning, "settings save failed: {message}")]
    public static partial void SettingsSaveFailed(this ILogger logger, string message);
}
