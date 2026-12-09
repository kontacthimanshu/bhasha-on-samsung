using System.Globalization;
using AirLearning.Core.Primitives;
using AirLearning.Languages.English;
using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Packs;
using AirLearning.Recognition.Session;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Recognition.Tests.Extensibility;

/// <summary>
/// T191 (FR-047/FR-048): test-only RTL and vertical packs register, recognize and compose through
/// the UNCHANGED core libraries: Writing (reconstruction, rasterization), Recognition (coordinator, fusion)
/// and Pxr. The test projects do not modify those assemblies; nothing here is a claim of real-language support.
/// </summary>
public class ExtensionPackTests
{
    private static readonly CharacterRasterizer Rasterizer = new();

    private static RecognitionResult Run(IRecognizer recognizer, ScriptDefinition script, SyntheticTrajectoryBuilder builder)
    {
        var coord = new RecognitionCoordinator(recognizer, Rasterizer, new StrokeReconstructor(), () => 1);
        return coord.Recognize(new AttemptSnapshot(1, AttemptKind.Character, builder.BuildRaw()), script, RecognitionProfile.Default);
    }

    private static LanguagePackRegistry Registry()
    {
        var reg = new LanguagePackRegistry();
        Assert.True(reg.Register(new EnglishScriptPack()));
        Assert.True(reg.Register(new DevanagariScriptPack()));
        Assert.True(reg.Register(new TestScriptRtlPack()));
        Assert.True(reg.Register(new TestScriptVerticalPack()));
        Assert.True(reg.Register(new EnglishLanguagePack()));
        Assert.True(reg.Register(new HindiLanguagePack()));
        Assert.True(reg.Register(new TestRtlLanguagePack()));
        return reg;
    }

    [Fact]
    public void RtlPack_Registers_AndResolvesByLanguage()
    {
        var reg = Registry();
        var rtl = reg.ScriptsFor("x-test-rtl").Single();
        Assert.Equal(WritingDirection.RightToLeft, rtl.Definition.Direction);
        Assert.Empty(reg.Rejected);
        Assert.Equal(new[] { "Deva" }, reg.ScriptsFor("hi").Select(s => s.Definition.ScriptId));
    }

    [Fact]
    public void MultiCodePointCharacter_IsNeverTruncated()
    {
        var pack = new TestScriptRtlPack();
        var sym = pack.Definition.Find("tr.lam-alef-fatha")!;
        Assert.Equal(3, sym.Unicode.Length);
        Assert.Equal(3, sym.Unicode.EnumerateRunes().Count());
        Assert.Equal(TestScriptRtlPack.Ligature, pack.ComposeUnicode(sym.Components!));

        // Through the generic coordinator with the script's own recognizer: 3 strokes give the full 3-code-point string.
        var recognizer = pack.AdditionalRecognizers.Single();
        var r = Run(recognizer, pack.Definition, new SyntheticTrajectoryBuilder()
            .Stroke((0.7, 0.1), (0.7, 0.8)).Stroke((0.4, 0.1), (0.4, 0.9)).Stroke((0.3, 0.05), (0.6, 0.0)));
        Assert.Equal(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Equal(TestScriptRtlPack.Ligature, r.Character!.Unicode);
        Assert.Equal("x-test-rtl", r.Character.LanguageId);
    }

    [Fact]
    public void VerticalPack_UsesTheGenericFusionRecognizer_Unchanged()
    {
        var pack = new TestScriptVerticalPack();
        var fusion = FusionRecognizer.FromPack(pack, Rasterizer);
        var one = Run(fusion, pack.Definition, new SyntheticTrajectoryBuilder().Stroke((0.15, 0.52), (0.85, 0.48)));
        Assert.Equal("tv.one", one.Top!.SymbolId);
        var ten = Run(fusion, pack.Definition, new SyntheticTrajectoryBuilder().Stroke((0.15, 0.5), (0.85, 0.5)).Stroke((0.5, 0.12), (0.5, 0.88)));
        Assert.Equal("tv.ten", ten.Top!.SymbolId);
        Assert.Equal("\u5341", ten.Top.Unicode);
    }

    [Fact]
    public void InvalidPacks_AreRejectedWithDiagnostics()
    {
        var reg = new LanguagePackRegistry();
        Assert.False(reg.Register(new TestRtlLanguagePack())); // its script is not registered yet
        Assert.Contains(reg.Rejected, r => r.Errors.Any(e => e.Contains("not registered")));
        Assert.True(reg.Register(new TestScriptRtlPack()));
        Assert.False(reg.Register(new TestScriptRtlPack())); // duplicate
        Assert.True(reg.Register(new TestRtlLanguagePack()));
        Assert.Contains("unknown component", string.Join(";", LanguagePackRegistry.Validate(new BrokenPack())));
    }

    [Fact]
    public void Discover_FindsTheShippedPacks()
    {
        var reg = new LanguagePackRegistry();
        reg.Discover(typeof(EnglishScriptPack).Assembly, typeof(DevanagariScriptPack).Assembly);
        Assert.NotNull(reg.Language("en"));
        Assert.NotNull(reg.Language("hi"));
        Assert.Empty(reg.Rejected);
    }

    [Fact]
    public void CoreAssemblies_DoNotReferenceAnyLanguageOrTestPack()
    {
        foreach (var core in new[] { typeof(Pxr.Core.PxrMatrix).Assembly, typeof(Point2).Assembly, typeof(StrokeReconstructor).Assembly, typeof(FusionRecognizer).Assembly })
        {
            var refs = core.GetReferencedAssemblies().Select(a => a.Name!).ToList();
            Assert.DoesNotContain(refs, n => n.StartsWith("AirLearning.Languages", StringComparison.Ordinal) || n.Contains("Tests", StringComparison.Ordinal));
        }
    }

    private sealed class BrokenPack : IScriptPack
    {
        public ScriptDefinition Definition { get; } = new("Broken", "b", WritingDirection.LeftToRight,
            new[] { new ScriptSymbol("b.x", "x", SymbolKind.Combination, new[] { "b.missing" }) });
        public IEnumerable<IRecognizer> AdditionalRecognizers => Array.Empty<IRecognizer>();
        public IStructuralRules? Rules => null;
        public IReadOnlyList<SymbolTemplate> Templates => Array.Empty<SymbolTemplate>();
        public string ComposeUnicode(IReadOnlyList<string> symbolIds) => "";
    }
}
