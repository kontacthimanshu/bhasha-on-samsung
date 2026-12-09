using System.Security.Cryptography;
using System.Text.Json.Nodes;
using AirLearning.Education.Content;
using static AirLearning.Education.Tests.ContentTestSupport;

namespace AirLearning.Education.Tests;

public class ContentPackageValidatorTests
{
    private static ContentValidationReport V(JsonObject pkg, string? root = null) => Validator.Validate(pkg.ToJsonString(), root);

    [Fact]
    public void SchemaViolation_IsRejected()
    {
        var p = MiniEnglish();
        p.Remove("symbols");
        var r = V(p);
        Assert.False(r.IsValid);
        Assert.Contains(r.Errors, e => e.Rule == "schema");
    }

    [Fact]
    public void ApprovedPackage_MissingAudioForASymbol_IsRejected()
    {
        var p = MiniEnglish(approved: true);
        var r = V(p);
        Assert.False(r.IsValid);
        Assert.Contains(r.Errors, e => e.Rule == "audio-missing" && e.Message.Contains("latn.A"));
    }

    [Fact]
    public void Draft_WithoutAudioOrTts_IsRejected()
    {
        var p = MiniEnglish();
        p["symbols"]![0]!["name"]!.AsObject().Remove("ttsAllowed");
        Assert.Contains(V(p).Errors, e => e.Rule == "audio-missing");
    }

    [Fact]
    public void CountNotEqualToValue_IsRejected()
    {
        var p = JsonNode.Parse(File.ReadAllText(Path.Combine(ContentDir("numbers"), "package.json")))!.AsObject();
        p["numbers"]![30]!["counting"]!["count"] = 29;
        var r = V(p);
        Assert.Contains(r.Errors, e => e.Rule == "count-mismatch");
    }

    [Fact]
    public void Sha256Mismatch_And_MissingFile_AreRejected()
    {
        var dir = Directory.CreateTempSubdirectory("content-test").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "audio"));
            var p = MiniEnglish(approved: true, withAudio: true);
            foreach (var a in p["assets"]!.AsArray())
            {
                var path = Path.Combine(dir, a!["path"]!.GetValue<string>());
                File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
                a["sha256"] = Convert.ToHexString(SHA256.HashData(new byte[] { 1, 2, 3 })).ToLowerInvariant();
            }
            Assert.True(V(p, dir).IsValid, string.Join("; ", V(p, dir).Errors));
            p["assets"]![0]!["sha256"] = new string('a', 64);
            Assert.Contains(V(p, dir).Errors, e => e.Rule == "asset-hash");
            File.Delete(Path.Combine(dir, p["assets"]![1]!["path"]!.GetValue<string>()));
            Assert.Contains(V(p, dir).Errors, e => e.Rule == "asset-missing");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void NonRedistributableAsset_IsRejected()
    {
        var p = MiniEnglish(withAudio: true);
        p["assets"]![0]!["redistributable"] = false;
        Assert.False(V(p).IsValid);
    }

    [Fact]
    public void UnknownSymbolId_IsRejected()
    {
        var p = MiniEnglish();
        p["symbols"]![0]!["symbolId"] = "latn.Ω";
        Assert.Contains(V(p).Errors, e => e.Rule == "symbol-unknown");
    }

    [Fact]
    public void ApprovedWithoutReviewers_IsRejected()
    {
        var p = MiniEnglish();
        p["review"] = new JsonObject { ["status"] = "approved" };
        Assert.False(V(p).IsValid);
    }

    [Fact]
    public void Draft_IsValid_ButNotActivatable()
    {
        var r = V(MiniEnglish());
        Assert.True(r.IsValid, string.Join("; ", r.Errors));
        Assert.False(r.IsActivatable);
        Assert.Contains(r.Diagnostics, d => d.Rule == "review");
    }

    [Fact]
    public void ApprovedValidPackage_PassesAndIsActivatable()
    {
        var dir = Directory.CreateTempSubdirectory("content-ok").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "audio"));
            var p = MiniEnglish(approved: true, withAudio: true);
            foreach (var a in p["assets"]!.AsArray())
            {
                File.WriteAllBytes(Path.Combine(dir, a!["path"]!.GetValue<string>()), new byte[] { 7 });
                a["sha256"] = Convert.ToHexString(SHA256.HashData(new byte[] { 7 })).ToLowerInvariant();
            }
            var r = V(p, dir);
            Assert.True(r.IsActivatable, string.Join("; ", r.Diagnostics));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("hi")]
    [InlineData("numbers")]
    public void ShippedDraftPackages_AreValid_ButNotActivatable(string name)
    {
        var r = Validator.ValidateDirectory(ContentDir(name));
        Assert.True(r.IsValid, string.Join("\n", r.Errors.Take(10)));
        Assert.False(r.IsActivatable);
    }
}
