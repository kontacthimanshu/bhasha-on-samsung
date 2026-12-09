using System.Text.Json.Nodes;
using AirLearning.Core.Session;
using AirLearning.Education.Content;
using AirLearning.Education.Knowledge;
using AirLearning.Recognition.Contracts;
using static AirLearning.Education.Tests.ContentTestSupport;

namespace AirLearning.Education.Tests;

/// <summary>T192: version supersession. Only a newer, valid AND approved version replaces the active one.</summary>
public sealed class ContentUpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("upd").FullName;

    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private JsonObject Approved(string version, string firstWordForA = "Apple")
    {
        Directory.CreateDirectory(Path.Combine(_dir, "audio"));
        var p = MiniEnglish(approved: true, withAudio: true);
        p["version"] = version;
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 1 })).ToLowerInvariant();
        foreach (var a in p["assets"]!.AsArray())
        {
            File.WriteAllBytes(Path.Combine(_dir, a!["path"]!.GetValue<string>()), new byte[] { 1 });
            a["sha256"] = hash;
        }
        if (firstWordForA != "Apple")
        {
            // Put the alternative association first: a content-only change of the selected example.
            var assoc = p["symbols"]![0]!["associations"]!.AsArray();
            var alt = assoc[1]!.DeepClone();
            alt["word"] = firstWordForA;
            alt["phrase"]!["text"] = $"A for {firstWordForA}";
            assoc.Clear();
            assoc.Add(alt);
            assoc.Add(MiniEnglish(true, true)["symbols"]![0]!["associations"]![0]!.DeepClone());
        }
        return p;
    }

    private static RecognitionResult A() => KnowledgeEngineTests.Char("Latn", "latn.A", "A");

    [Fact]
    public void NewerValidApproved_SupersedesAndChangesTheAssociation_WithoutCodeChange()
    {
        var reg = new ContentPackageRegistry(Validator);
        var engine = new KnowledgeEngine(reg);
        reg.Add(Approved("1.0.0").ToJsonString(), _dir);
        Assert.True(reg.Activate("bhasha.content.en").Activated);
        var ctx = new LearningContext(LearningModeId.FreeWriting, "en");
        Assert.Contains("Apple", engine.Plan(A(), ctx).Steps.OfType<AirLearning.Education.Contracts.SpeakStep>().First(s => s.Speech.Text.Contains(" for ")).Speech.Text);

        reg.Add(Approved("1.1.0", "Ant").ToJsonString(), _dir);
        var r = reg.Activate("bhasha.content.en");
        Assert.True(r.Activated, r.Diagnostic);
        Assert.Equal(PackageState.Superseded, reg.StateOf("bhasha.content.en", "1.0.0"));
        Assert.Equal(PackageState.Active, reg.StateOf("bhasha.content.en", "1.1.0"));
        Assert.Contains("Ant", engine.Plan(A(), ctx).Steps.OfType<AirLearning.Education.Contracts.SpeakStep>().First(s => s.Speech.Text.Contains(" for ")).Speech.Text);
    }

    [Fact]
    public void NewerInvalid_IsRejected_PreviousStaysActive()
    {
        var reg = new ContentPackageRegistry(Validator);
        reg.Add(Approved("1.0.0").ToJsonString(), _dir);
        reg.Activate("bhasha.content.en");
        var bad = Approved("2.0.0");
        bad["symbols"]![0]!["symbolId"] = "latn.?";
        reg.Add(bad.ToJsonString(), _dir);
        var r = reg.Activate("bhasha.content.en");
        Assert.False(r.Activated);
        Assert.Contains("invalid", r.Diagnostic);
        Assert.Equal("1.0.0", reg.ActiveFor("en")!.Version);
    }

    [Fact]
    public void NewerValidDraft_IsRefused_PreviousStaysActive()
    {
        var reg = new ContentPackageRegistry(Validator);
        reg.Add(Approved("1.0.0").ToJsonString(), _dir);
        reg.Activate("bhasha.content.en");
        var draft = MiniEnglish();
        draft["version"] = "1.2.0";
        reg.Add(draft.ToJsonString(), null);
        Assert.Equal(PackageState.Valid, reg.StateOf("bhasha.content.en", "1.2.0"));
        Assert.False(reg.Activate("bhasha.content.en").Activated);
        Assert.Equal("1.0.0", reg.ActiveFor("en")!.Version);
        Assert.Equal(PackageState.Active, reg.StateOf("bhasha.content.en", "1.0.0"));
    }

    [Fact]
    public void OlderOrEqualVersion_NeverReplacesTheActiveOne()
    {
        var reg = new ContentPackageRegistry(Validator);
        reg.Add(Approved("1.2.0").ToJsonString(), _dir);
        reg.Activate("bhasha.content.en");
        reg.Add(Approved("1.1.9").ToJsonString(), _dir);
        Assert.False(reg.Activate("bhasha.content.en").Activated);
        Assert.Equal("1.2.0", reg.ActiveFor("en")!.Version);
    }

    [Theory]
    [InlineData("1.10.0", "1.9.2", 1)]
    [InlineData("1.0.0", "1.0.0", 0)]
    [InlineData("1.0.0-rc1", "1.0.0", -1)]
    [InlineData("2", "1.9.9", 1)]
    public void VersionOrdering(string a, string b, int expected) => Assert.Equal(expected, Math.Sign(ContentPackageRegistry.CompareVersions(a, b)));
}
