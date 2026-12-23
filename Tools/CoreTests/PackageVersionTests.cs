using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;
using NUnit.Framework;

namespace XmasNostr.Tests;

public class PackageVersionTests
{
    static string File(string path) => System.IO.File.ReadAllText(Path.Combine(UnityEngine.Application.Root(), path));

    [TestCase("R3", "com.cysharp.r3")]
    [TestCase("ZLogger", "com.cysharp.zlogger")]
    [TestCase("MemoryPack", "com.cysharp.memorypack")]
    [TestCase("MessagePipe", "com.cysharp.messagepipe")]
    [TestCase("MessagePipe", "com.cysharp.messagepipe.vcontainer")]
    public void NuGetとUnity側の版が揃っている(string nuget, string upm)
    {
        var props = XDocument.Parse(File("Tools/Directory.Packages.props")).Descendants("PackageVersion")
            .Single(x => (string)x.Attribute("Include") == nuget);
        using var manifest = JsonDocument.Parse(File("Packages/manifest.json"));
        Assert.That(manifest.RootElement.GetProperty("dependencies").GetProperty(upm).GetString(), Is.EqualTo((string)props.Attribute("Version")));
    }
}
