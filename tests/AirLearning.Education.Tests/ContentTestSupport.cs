using System.Text.Json.Nodes;
using AirLearning.Education.Content;
using AirLearning.Languages.English;
using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Numbers;
using AirLearning.TestKit.Fixtures;

namespace AirLearning.Education.Tests;

internal static class ContentTestSupport
{
    public static readonly EnglishScriptPack English = new();
    public static readonly DevanagariScriptPack Hindi = new();
    public static readonly IReadOnlyList<ScriptDefinition> Scripts = new[] { English.Definition, Hindi.Definition, DigitScripts.Latn, DigitScripts.Deva };
    public static ContentPackageValidator Validator => new(Scripts);

    public static string Root => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(FixtureLoader.FixturesRoot)!, ".."));
    public static string ContentDir(string name) => Path.Combine(Root, "content", name);

    /// <summary>A small, valid English package (draft by default) that tests mutate.</summary>
    public static JsonObject MiniEnglish(bool approved = false, bool withAudio = false)
    {
        JsonObject Speech(string id, string text) => withAudio
            ? new JsonObject { ["speechId"] = id, ["text"] = text, ["audio"] = "a." + id }
            : new JsonObject { ["speechId"] = id, ["text"] = text, ["ttsAllowed"] = true };
        var review = approved
            ? new JsonObject { ["status"] = "approved", ["educationalReviewer"] = "early-years educator", ["languageReviewer"] = "native speaker", ["reviewedAt"] = "2026-12-01" }
            : new JsonObject { ["status"] = "draft" };
        var symbols = new JsonArray();
        var assets = new JsonArray();
        foreach (var (id, word) in new[] { ("A", "Apple"), ("B", "Ball") })
        {
            symbols.Add(new JsonObject
            {
                ["symbolId"] = "latn." + id, ["unicode"] = id, ["name"] = Speech($"en.{id}.name", id),
                ["associations"] = new JsonArray(
                    new JsonObject { ["associationId"] = $"en.{id}.{word.ToLowerInvariant()}", ["locale"] = "en", ["word"] = word, ["phrase"] = Speech($"en.{id}.{word}.phrase", $"{id} for {word}"), ["objectId"] = "obj." + word.ToLowerInvariant(), ["animationId"] = "anim." + word.ToLowerInvariant() },
                    new JsonObject { ["associationId"] = $"en.{id}.alt", ["locale"] = "en", ["word"] = "Alt" + word, ["phrase"] = Speech($"en.{id}.alt.phrase", $"{id} for Alt{word}"), ["objectId"] = "obj.alt", ["animationId"] = "anim.alt" }),
            });
        }
        var phrases = new JsonArray(Speech("en.try-again", "Let's try again!"), Speech("en.not-sure", "I'm not sure. Can you write it once more?"));
        if (withAudio)
            foreach (var id in new[] { "en.A.name", "en.A.Apple.phrase", "en.A.alt.phrase", "en.B.name", "en.B.Ball.phrase", "en.B.alt.phrase", "en.try-again", "en.not-sure" })
                assets.Add(new JsonObject { ["assetId"] = "a." + id, ["path"] = $"audio/{id}.ogg", ["sha256"] = new string('0', 64), ["kind"] = "audio", ["license"] = "CC-BY-4.0", ["owner"] = "project", ["redistributable"] = true });
        return new JsonObject
        {
            ["packageId"] = "bhasha.content.en", ["version"] = "0.1.0", ["languageId"] = "en", ["locales"] = new JsonArray("en-US"), ["scripts"] = new JsonArray("Latn"),
            ["review"] = review, ["symbols"] = symbols, ["phrases"] = phrases, ["assets"] = assets,
        };
    }
}

internal static class Registries
{
    /// <summary>The shipped DRAFT packages, activated through the labelled development preview (tests only).</summary>
    public static ContentPackageRegistry ShippedPreview()
    {
        var reg = new ContentPackageRegistry(ContentTestSupport.Validator) { DevelopmentPreview = true };
        foreach (var name in new[] { "en", "hi", "numbers" })
        {
            var r = reg.AddDirectory(ContentTestSupport.ContentDir(name));
            Assert.True(r.IsValid, string.Join("; ", r.Errors.Take(5)));
            Assert.True(reg.Activate(r.Package!.PackageId).Activated);
        }
        return reg;
    }
}
