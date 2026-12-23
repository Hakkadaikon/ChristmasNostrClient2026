using System;

namespace XmasNostr.Model.Images;

/// <summary>プロフィールの画像URLは他人が自由に書けるので、外部の https だけを認め、手元や LAN 内の機器へは繋がない。</summary>
public static class ImageUrl
{
    static readonly string[] LocalSuffixes = { ".localhost", ".local", ".lan", ".internal", ".home", ".home.arpa" };

    public static bool TryParse(string text, out Uri uri) =>
        Uri.TryCreate(text?.Trim(), UriKind.Absolute, out uri) && IsAllowed(uri);

    public static bool IsAllowed(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0 || uri.HostNameType != UriHostNameType.Dns) return false;
        var host = uri.Host.TrimEnd('.');
        if (!host.Contains('.')) return false;
        foreach (var suffix in LocalSuffixes)
            if (host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }
}
