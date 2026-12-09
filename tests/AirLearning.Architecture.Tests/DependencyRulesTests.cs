using System.Reflection;
using NetArchTest.Rules;

namespace AirLearning.Architecture.Tests;

/// <summary>T017 — dependency direction, platform isolation and no test doubles in production (§3.1, §4.5).</summary>
public class DependencyRulesTests
{
    public static readonly Assembly[] DomainAssemblies =
    {
        typeof(Pxr.Core.PxrMatrix).Assembly,
        typeof(Pxr.Codec.IPxrCodec).Assembly,
        typeof(AirLearning.Core.Primitives.Point2).Assembly,
        Assembly.Load("AirLearning.Capture"),
        Assembly.Load("AirLearning.Vision"),
        Assembly.Load("AirLearning.Writing"),
        Assembly.Load("AirLearning.Recognition"),
        Assembly.Load("AirLearning.Languages.English"),
        Assembly.Load("AirLearning.Languages.Hindi"),
        Assembly.Load("AirLearning.Education"),
    };

    public static IEnumerable<object[]> Domain() => DomainAssemblies.Select(a => new object[] { a.GetName().Name! });

    private static Assembly Get(string name) => DomainAssemblies.Single(a => a.GetName().Name == name);

    [Theory]
    [MemberData(nameof(Domain))]
    public void DomainAssemblies_DoNotReferencePlatformLibraries(string name)
    {
        var refs = Get(name).GetReferencedAssemblies().Select(r => r.Name!).ToList();
        Assert.DoesNotContain(refs, r => r.StartsWith("Tizen", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("OpenCvSharp", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.ML.OnnxRuntime", StringComparison.Ordinal));
        var result = Types.InAssembly(Get(name)).ShouldNot().HaveDependencyOnAny("Tizen", "OpenCvSharp", "Microsoft.ML.OnnxRuntime").GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? new List<string>()));
    }

    [Theory]
    [MemberData(nameof(Domain))]
    public void NoTestDoubles_InProductionAssemblies(string name)
    {
        var offenders = Get(name).GetTypes()
            .Where(t => t.Name.StartsWith("Fake", StringComparison.Ordinal) || t.Name.StartsWith("Synthetic", StringComparison.Ordinal))
            .Select(t => t.FullName).ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void DependencyDirection_PointsInward_AndHasNoCycles()
    {
        // Allowed direct references between our own assemblies (plan.md → Structure Decision).
        var allowed = new Dictionary<string, string[]>
        {
            ["Pxr.Core"] = Array.Empty<string>(),
            ["Pxr.Codec"] = new[] { "Pxr.Core" },
            ["AirLearning.Core"] = new[] { "Pxr.Core" },
            ["AirLearning.Capture"] = new[] { "Pxr.Core", "AirLearning.Core" },
            ["AirLearning.Vision"] = new[] { "Pxr.Core", "AirLearning.Core", "AirLearning.Capture" },
            ["AirLearning.Writing"] = new[] { "Pxr.Core", "AirLearning.Core" },
            ["AirLearning.Recognition"] = new[] { "Pxr.Core", "AirLearning.Core", "AirLearning.Writing" },
            ["AirLearning.Languages.English"] = new[] { "Pxr.Core", "AirLearning.Core", "AirLearning.Writing", "AirLearning.Recognition" },
            ["AirLearning.Languages.Hindi"] = new[] { "Pxr.Core", "AirLearning.Core", "AirLearning.Writing", "AirLearning.Recognition" },
            ["AirLearning.Education"] = new[] { "Pxr.Core", "AirLearning.Core", "AirLearning.Writing", "AirLearning.Recognition" },
        };
        foreach (var asm in DomainAssemblies)
        {
            var name = asm.GetName().Name!;
            var own = asm.GetReferencedAssemblies().Select(r => r.Name!).Where(allowed.ContainsKey).ToList();
            var illegal = own.Except(allowed[name]).ToList();
            Assert.True(illegal.Count == 0, $"{name} must not reference {string.Join(", ", illegal)}");
        }
    }
}
