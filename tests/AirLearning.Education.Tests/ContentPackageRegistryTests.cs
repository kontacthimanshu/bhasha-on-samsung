using AirLearning.Education.Content;
using static AirLearning.Education.Tests.ContentTestSupport;

namespace AirLearning.Education.Tests;

public class ContentPackageRegistryTests
{
    [Fact]
    public void Invalid_IsNeverActive()
    {
        var reg = new ContentPackageRegistry(Validator);
        var p = MiniEnglish();
        p["symbols"]![0]!["symbolId"] = "latn.?";
        reg.Add(p.ToJsonString(), null);
        Assert.Equal(PackageState.Invalid, reg.StateOf("bhasha.content.en"));
        Assert.False(reg.Activate("bhasha.content.en").Activated);
        Assert.Empty(reg.Active);
    }

    [Fact]
    public void Draft_ActivationRefused_WithDiagnostic_AndPreviousActiveStays()
    {
        var reg = new ContentPackageRegistry(Validator);
        // The development preview may use drafts (labelled); the normal registry must not.
        var preview = new ContentPackageRegistry(Validator) { DevelopmentPreview = true };
        preview.Add(MiniEnglish().ToJsonString(), null);
        Assert.True(preview.Activate("bhasha.content.en").Activated);

        var v2 = MiniEnglish();
        v2["version"] = "0.2.0";
        reg.Add(v2.ToJsonString(), null);
        Assert.Equal(PackageState.Valid, reg.StateOf("bhasha.content.en"));
        var result = reg.Activate("bhasha.content.en");
        Assert.False(result.Activated);
        Assert.Contains("not activatable: draft", result.Diagnostic);
        Assert.Null(reg.ActiveFor("en"));
    }

    [Fact]
    public void ValidApproved_BecomesActive_AndANewDraftDoesNotReplaceIt()
    {
        var dir = Directory.CreateTempSubdirectory("reg").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "audio"));
            var p = MiniEnglish(approved: true, withAudio: true);
            foreach (var a in p["assets"]!.AsArray())
            {
                File.WriteAllBytes(Path.Combine(dir, a!["path"]!.GetValue<string>()), new byte[] { 1 });
                a["sha256"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 1 })).ToLowerInvariant();
            }
            var reg = new ContentPackageRegistry(Validator);
            reg.Add(p.ToJsonString(), dir);
            Assert.True(reg.Activate("bhasha.content.en").Activated);
            Assert.Equal(PackageState.Active, reg.StateOf("bhasha.content.en"));

            var draft = MiniEnglish();
            draft["version"] = "0.3.0";
            reg.Add(draft.ToJsonString(), null);
            Assert.False(reg.Activate("bhasha.content.en").Activated);
            Assert.Equal("0.1.0", reg.ActiveFor("en")!.Version); // previous Active stays in use
        }
        finally { Directory.Delete(dir, true); }
    }
}
