using System.Net;
using System.Text.Json;
using AirLearning.Core.Session;
using AirLearning.Education.Knowledge;
using AirLearning.Languages.English;
using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Session;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;
using static AirLearning.Education.Tests.ContentTestSupport;

namespace AirLearning.Education.Tests;

/// <summary>T165: every learning resource is local, and the core learning loop makes no network request.</summary>
public class OfflineResourceTests
{
    private sealed class ThrowingProxy : IWebProxy
    {
        public static int Attempts;
        public ICredentials? Credentials { get; set; }
        public Uri GetProxy(Uri destination) { Interlocked.Increment(ref Attempts); throw new InvalidOperationException($"Network request to {destination} during offline learning."); }
        public bool IsBypassed(Uri host) => false;
    }

    [Fact]
    public void ModelsContentAndFonts_ResolveFromLocalPaths()
    {
        foreach (var manifest in new[] { "models.json", "models.tflite.json" })
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "models", manifest)));
            foreach (var m in doc.RootElement.EnumerateArray())
            {
                var file = m.GetProperty("file").GetString()!;
                Assert.False(Uri.TryCreate(file, UriKind.Absolute, out var u) && u.Scheme.StartsWith("http", StringComparison.Ordinal), file);
                Assert.True(File.Exists(Path.Combine(Root, "models", file)), file);
            }
        }
        foreach (var name in new[] { "en", "hi", "numbers" })
        {
            var r = Validator.ValidateDirectory(ContentDir(name));
            Assert.True(r.IsValid);
            foreach (var a in r.Package!.Assets) Assert.True(File.Exists(Path.Combine(ContentDir(name), a.Path)), a.Path);
            foreach (var s in r.Package.Symbols.Where(s => s.StrokeDemo is not null))
                Assert.True(File.Exists(Path.Combine(ContentDir(name), "demos", s.SymbolId + ".json")), s.SymbolId);
        }
        Assert.True(File.Exists(Path.Combine(Root, "src", "AirLearning.Tv", "res", "fonts", "NotoSansDevanagari.ttf")));
    }

    [Fact]
    public void CoreLearningLoop_MakesNoNetworkRequest()
    {
        var previous = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new ThrowingProxy();
        try
        {
            var before = ThrowingProxy.Attempts;
            var rasterizer = new CharacterRasterizer();
            var en = new EnglishScriptPack();
            var hi = new DevanagariScriptPack();
            var knowledge = new KnowledgeEngine(Registries.ShippedPreview());
            var raw = new SyntheticTrajectoryBuilder().Stroke((0.5, 0.2), (0.5, 0.8)).BuildRaw();
            foreach (var (recognizer, script, lang) in new (IRecognizer, ScriptDefinition, string)[] { (en.CreateRecognizer(rasterizer), en.Definition, "en"), (hi.CreateRecognizer(rasterizer), hi.Definition, "hi") })
            {
                var coord = new RecognitionCoordinator(recognizer, rasterizer, new StrokeReconstructor(), () => 1);
                var result = coord.Recognize(new AttemptSnapshot(1, AttemptKind.Character, raw), script, EnglishScriptPack.Profile);
                knowledge.Plan(result, new LearningContext(LearningModeId.FreeWriting, lang));
            }
            Assert.Equal(before, ThrowingProxy.Attempts);
        }
        finally { HttpClient.DefaultProxy = previous; }
    }
}
