using System.Reflection;

namespace AirLearning.Architecture.Tests;

/// <summary>T193: language packs depend only on contracts (Recognition/Core/Pxr.Core and the Writing data model they use).</summary>
public class ExtensibilityRulesTests
{
    private static readonly string[] Forbidden = { "AirLearning.Capture", "AirLearning.Vision", "AirLearning.Companion", "AirLearning.Tizen", "AirLearning.Tv", "AirLearning.Education", "Tizen" };

    public static IEnumerable<object[]> LanguagePacks() => new[] { new object[] { "AirLearning.Languages.English" }, new object[] { "AirLearning.Languages.Hindi" } };

    [Theory]
    [MemberData(nameof(LanguagePacks))]
    public void LanguagePack_ReferencesOnlyContracts(string name)
    {
        var refs = Assembly.Load(name).GetReferencedAssemblies().Select(r => r.Name!).ToList();
        foreach (var f in Forbidden)
            Assert.DoesNotContain(refs, r => r == f || r.StartsWith(f + ".", StringComparison.Ordinal));
        var allowedPrefixes = new[] { "AirLearning.Recognition", "AirLearning.Core", "AirLearning.Writing", "Pxr.Core", "System", "netstandard", "mscorlib", "Microsoft.CSharp" };
        Assert.All(refs, r => Assert.True(allowedPrefixes.Any(p => r == p || r.StartsWith(p + ".", StringComparison.Ordinal) || r.StartsWith(p, StringComparison.Ordinal)), $"{name} references {r}"));
    }
}
