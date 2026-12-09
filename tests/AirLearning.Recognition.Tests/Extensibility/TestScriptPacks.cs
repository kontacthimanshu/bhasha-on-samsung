using AirLearning.Core.Primitives;
using AirLearning.Recognition.Contracts;

namespace AirLearning.Recognition.Tests.Extensibility;

/// <summary>
/// TEST-ONLY right-to-left script (T191). It is not a claim of support for any real language.
/// "tr.lam-alef-fatha" is ONE logical character of THREE code points (U+0644 U+0627 U+064E).
/// Its own trivial recognizer reads the stroke count.
/// </summary>
public sealed class TestScriptRtlPack : IScriptPack
{
    public const string ScriptId = "Test-Rtl";
    public const string Ligature = "\u0644\u0627\u064E";

    public ScriptDefinition Definition { get; } = new(ScriptId, "Test RTL", WritingDirection.RightToLeft, new[]
    {
        new ScriptSymbol("tr.alef", "\u0627", SymbolKind.Letter),
        new ScriptSymbol("tr.lam", "\u0644", SymbolKind.Letter),
        new ScriptSymbol("tr.fatha", "\u064E", SymbolKind.Sign),
        new ScriptSymbol("tr.lam-alef-fatha", Ligature, SymbolKind.Combination, new[] { "tr.lam", "tr.alef", "tr.fatha" }),
    });

    public IEnumerable<IRecognizer> AdditionalRecognizers => new[] { new StrokeCountRecognizer(this) };
    public IStructuralRules? Rules => null;

    public IReadOnlyList<SymbolTemplate> Templates { get; } = new[]
    {
        // A vertical bar (alef) and a hook (lam), in 0..1 canvas space.
        new SymbolTemplate("tr.alef", "a", new IReadOnlyList<Point2>[] { Line((0.5, 0.1), (0.5, 0.9)) }),
        new SymbolTemplate("tr.lam", "a", new IReadOnlyList<Point2>[] { Line((0.7, 0.1), (0.7, 0.8), (0.5, 0.9), (0.3, 0.8)) }),
    };

    /// <summary>Logical (storage) order. Direction affects only display, never the Unicode sequence.</summary>
    public string ComposeUnicode(IReadOnlyList<string> symbolIds) =>
        string.Concat(symbolIds.Select(id => Definition.Find(id)?.Unicode ?? throw new ArgumentException(id)));

    internal static IReadOnlyList<Point2> Line(params (double X, double Y)[] pts)
    {
        var list = new List<Point2>();
        for (var i = 0; i < pts.Length - 1; i++)
            for (var k = 0; k < 16; k++)
            {
                var t = k / 16.0;
                list.Add(new Point2(pts[i].X + (pts[i + 1].X - pts[i].X) * t, pts[i].Y + (pts[i + 1].Y - pts[i].Y) * t));
            }
        list.Add(new Point2(pts[^1].X, pts[^1].Y));
        return list;
    }

    /// <summary>1 stroke → alef, 2 strokes → lam, 3 strokes → the 3-code-point ligature. A script-specific recognizer.</summary>
    public sealed class StrokeCountRecognizer : IRecognizer
    {
        private readonly TestScriptRtlPack _pack;
        public StrokeCountRecognizer(TestScriptRtlPack pack) => _pack = pack;
        public string RecognizerId => "test-rtl-stroke-count";

        public RecognitionResult Recognize(RecognitionInput input, RecognitionProfile profile)
        {
            var id = input.Strokes.Count switch { 1 => "tr.alef", 2 => "tr.lam", 3 => "tr.lam-alef-fatha", _ => null };
            if (id is null)
                return new RecognitionResult(RecognitionOutcome.Unknown, Array.Empty<RecognitionCandidate>(), null, null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration, "unsupported");
            var sym = input.Script.Find(id)!;
            var cand = new RecognitionCandidate(id, sym.Unicode, 1.0, new Dictionary<string, double> { ["strokes"] = input.Strokes.Count });
            return new RecognitionResult(RecognitionOutcome.Accepted, new[] { cand }, new RecognizedCharacter(_pack.Definition.ScriptId, id, sym.Unicode, "x-test-rtl"),
                null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration);
        }
    }
}

/// <summary>TEST-ONLY top-to-bottom script (T191). It uses the generic fusion recognizer with its own templates.</summary>
public sealed class TestScriptVerticalPack : IScriptPack
{
    public const string ScriptId = "Test-Vert";

    public ScriptDefinition Definition { get; } = new(ScriptId, "Test vertical", WritingDirection.TopToBottom, new[]
    {
        new ScriptSymbol("tv.one", "\u4E00", SymbolKind.Letter),   // a horizontal bar
        new ScriptSymbol("tv.ten", "\u5341", SymbolKind.Letter),   // a cross
    });

    public IEnumerable<IRecognizer> AdditionalRecognizers => Array.Empty<IRecognizer>();
    public IStructuralRules? Rules => null;

    public IReadOnlyList<SymbolTemplate> Templates { get; } = new[]
    {
        new SymbolTemplate("tv.one", "a", new[] { TestScriptRtlPack.Line((0.1, 0.5), (0.9, 0.5)) }),
        new SymbolTemplate("tv.ten", "a", new[] { TestScriptRtlPack.Line((0.1, 0.5), (0.9, 0.5)), TestScriptRtlPack.Line((0.5, 0.1), (0.5, 0.9)) }),
    };

    public string ComposeUnicode(IReadOnlyList<string> symbolIds) => string.Concat(symbolIds.Select(id => Definition.Find(id)!.Unicode));
}

public sealed class TestRtlLanguagePack : ILanguagePack
{
    public LanguageDefinition Definition { get; } = new("x-test-rtl", "Test RTL language", new[] { "x-test" }, new[] { TestScriptRtlPack.ScriptId });
    public IReadOnlyList<string> ScriptIds => Definition.ScriptIds;
    public string ContentPackagePath => "content/x-test-rtl";
}
