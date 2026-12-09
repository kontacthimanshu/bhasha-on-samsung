using System.Xml.Linq;

namespace AirLearning.Architecture.Tests;

/// <summary>
/// The TV runs the app on its own .NET 6 runtime (Tizen 8.0: .NET 6.0.9). Framework assemblies such as
/// System.Text.Json and System.Threading.Channels come from the runtime, at assembly version 6.0.0.0. The
/// runtime's copy takes precedence over a copy in the app package, so referencing a newer assembly version fails
/// at first use. That happened on the owner's Q60C on 2026-12-09: FileNotFoundException for System.Text.Json
/// 9.0.0.0, during companion pairing. The versions used by non-.NETCoreApp builds must stay on 6.0.x.
/// </summary>
public class TizenRuntimeAssemblyTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static IEnumerable<XElement> PackageVersions(string id) =>
        XDocument.Load(Path.Combine(Root, "Directory.Packages.props")).Descendants()
            .Where(e => e.Name.LocalName == "PackageVersion" && (string?)e.Attribute("Include") == id);

    [Theory]
    [InlineData("System.Text.Json")]
    [InlineData("System.Threading.Channels")]
    public void InBoxFrameworkPackages_StayOnTheTvRuntimeMajorVersion(string id)
    {
        var v = Assert.Single(PackageVersions(id));
        Assert.StartsWith("6.0.", (string?)v.Attribute("Version"));
    }

    /// <summary>JsonSchema.Net 6+ needs System.Text.Json 8+ through Json.More.Net 2.x, so TV builds use 5.x.</summary>
    [Fact]
    public void JsonSchemaNet_ForTvBuilds_IsTheSystemTextJson6CompatibleLine()
    {
        var tv = Assert.Single(PackageVersions("JsonSchema.Net"), e => ((string?)e.Attribute("Condition") ?? "").Contains("!= '.NETCoreApp'"));
        Assert.StartsWith("5.", (string?)tv.Attribute("Version"));
    }
}
