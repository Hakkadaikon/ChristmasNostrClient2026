using System.IO;
using System.Runtime.CompilerServices;

namespace UnityEngine;

/// <summary>テストが使う分だけの代役。</summary>
public static class Application
{
    public static string dataPath => Path.Combine(Root(), "Assets");

    internal static string Root([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
}
