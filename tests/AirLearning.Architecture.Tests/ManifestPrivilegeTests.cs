using System.Xml.Linq;

namespace AirLearning.Architecture.Tests;

/// <summary>T167: the TV manifests request only what they need (FR-090, FR-085).</summary>
public class ManifestPrivilegeTests
{
    private static readonly string TvDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "AirLearning.Tv"));

    private static string[] Privileges(string file) =>
        XDocument.Load(Path.Combine(TvDir, file)).Descendants().Where(e => e.Name.LocalName == "privilege").Select(e => e.Value.Trim()).ToArray();

    [Fact]
    public void DefaultManifest_HasNoCameraMicrophoneOrRecorderPrivilege()
    {
        var p = Privileges("tizen-manifest.xml");
        Assert.DoesNotContain(p, x => x.EndsWith("/camera", StringComparison.Ordinal));
        Assert.DoesNotContain(p, x => x.Contains("recorder", StringComparison.Ordinal) || x.Contains("microphone", StringComparison.Ordinal) || x.Contains("audiorecorder", StringComparison.Ordinal));
        Assert.Equal(new[] { "http://tizen.org/privilege/internet", "http://tizen.org/privilege/network.get" }, p.OrderBy(x => x));
    }

    [Fact]
    public void DirectCameraManifest_AddsOnlyTheCamera_AndIsSelectedOnlyByTheBuildCondition()
    {
        var p = Privileges("tizen-manifest.direct-camera.xml");
        Assert.Contains("http://tizen.org/privilege/camera", p);
        Assert.DoesNotContain(p, x => x.Contains("recorder", StringComparison.Ordinal) || x.Contains("microphone", StringComparison.Ordinal));

        var proj = XDocument.Load(Path.Combine(TvDir, "AirLearning.Tv.csproj"));
        var manifestProps = proj.Descendants().Where(e => e.Name.LocalName == "TizenManifestFile").ToList();
        var direct = Assert.Single(manifestProps);
        Assert.Equal("tizen-manifest.direct-camera.xml", direct.Value.Trim());
        Assert.Contains("EnableDirectCamera", (string?)direct.Attribute("Condition") ?? "");
    }

    /// <summary>
    /// The manifest api-version is the minimum Tizen PLATFORM version. The tizen80 TFM is TizenFX API8,
    /// which is platform 6.5. A higher value (for example "8") makes 2022–2023 TVs (Tizen 6.5/7.0) refuse the install.
    /// </summary>
    [Theory]
    [InlineData("tizen-manifest.xml")]
    [InlineData("tizen-manifest.direct-camera.xml")]
    public void ManifestApiVersion_IsThePlatformVersionOfTheApi8Target(string file)
    {
        var root = XDocument.Load(Path.Combine(TvDir, file)).Root!;
        Assert.Equal("6.5", root.Attribute("api-version")!.Value);
        var props = XDocument.Load(Path.Combine(TvDir, "..", "..", "Directory.Build.props"));
        Assert.Contains(props.Descendants().Where(e => e.Name.LocalName == "TvTizenTargetFramework"), e => e.Value == "tizen80");
    }
}
