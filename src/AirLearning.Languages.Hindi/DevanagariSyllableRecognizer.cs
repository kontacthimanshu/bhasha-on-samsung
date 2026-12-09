using AirLearning.Core.Primitives;
using AirLearning.Recognition;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Stroke;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rasterization;

namespace AirLearning.Languages.Hindi;

/// <summary>
/// Script-aware Devanagari recognizer (US5). It reads a syllable compositionally:
/// 1. <see cref="DevanagariStructuralRules.Analyze"/> finds the headline, the body and the matra or sign
///    components by position, in any writing order;
/// 2. the body (headline + body components) is recognized as a vowel, consonant or conjunct by the
///    PXR/point-cloud fusion recognizer;
/// 3. matra components are identified by position (bars, hooks, marks above) and, for marks below,
///    by shape;
/// 4. the parts are composed into the correct Unicode (<see cref="DevanagariComposer"/>).
/// Distinguishing components are never discarded. A component that cannot be explained makes the
/// result Uncertain instead of being dropped.
/// </summary>
public sealed class DevanagariSyllableRecognizer : IRecognizer
{
    private readonly DevanagariScriptPack _pack;
    private readonly FusionRecognizer _bases;
    private readonly CharacterRasterizer _rasterizer;
    private readonly PointCloudRecognizer _below = new();

    public DevanagariSyllableRecognizer(DevanagariScriptPack pack, FusionRecognizer bases, CharacterRasterizer rasterizer)
    {
        _pack = pack;
        _bases = bases;
        _rasterizer = rasterizer;
        // Shapes of marks written BELOW the body, in their own box (y down).
        _below.AddTemplate("u", new[] { Arc(0.5, 0.5, 0.35, 0.35, -90, 170) });
        _below.AddTemplate("uu", new[] { Arc(0.5, 0.45, 0.32, 0.3, -90, -250), Line((0.25, 0.65), (0.9, 0.85)) });
        _below.AddTemplate("uu", new[] { Concat(Arc(0.5, 0.45, 0.32, 0.3, -90, -250), Line((0.25, 0.65), (0.9, 0.85))) });
        _below.AddTemplate("ri", new[] { Concat(Line((0.6, 0.0), (0.6, 0.45)), Arc(0.45, 0.6, 0.18, 0.18, 0, 200)) });
        _below.AddTemplate("virama", new[] { Line((0.8, 0.1), (0.2, 0.9)) });
    }

    public string RecognizerId => "deva-syllable";

    public RecognitionResult Recognize(RecognitionInput input, RecognitionProfile profile)
    {
        var segments = new List<(int Stroke, IReadOnlyList<TrajectoryPoint> Points)>();
        foreach (var s in input.Strokes)
            for (var k = 0; k < s.SegmentStarts.Count; k++)
            {
                var from = s.SegmentStarts[k];
                var to = k + 1 < s.SegmentStarts.Count ? s.SegmentStarts[k + 1] : s.FilteredPoints.Count;
                segments.Add((s.Index, s.FilteredPoints.Skip(from).Take(to - from).ToList()));
            }
        var layout = DevanagariStructuralRules.Analyze(segments.Select(s => (IReadOnlyList<Point2>)s.Points.Select(p => p.Position).ToList()).ToList());

        // Digits have no headline and no matras: recognize them whole.
        var baseScript = input.Script with { Symbols = input.Script.Symbols.Where(s => s.Kind is SymbolKind.IndependentVowel or SymbolKind.Consonant or SymbolKind.Conjunct or SymbolKind.Digit).ToList() };
        if (!layout.HasHeadline)
            return _bases.Recognize(input with { Script = baseScript }, profile);

        var bodyIdx = layout.Components.Where(c => c.Role is ComponentRole.Headline or ComponentRole.Body).Select(c => c.Index).ToHashSet();
        var marks = layout.Components.Where(c => !bodyIdx.Contains(c.Index)).ToList();
        var noDigits = baseScript with { Symbols = baseScript.Symbols.Where(s => s.Kind != SymbolKind.Digit).ToList() };

        // Hypothesis 0: everything is the base (e.g. आ, ओ written as whole templates, or a consonant whose stem looked like a bar).
        var whole = _bases.Recognize(input with { Script = noDigits }, profile);
        if (marks.Count == 0) return whole;

        var (vowel, sign, unexplained) = ReadMarks(layout, marks);
        var bodyStrokes = segments.Where((_, i) => bodyIdx.Contains(i)).Select((s, i) => Stroke(i, s.Points)).ToList();
        using var canvas = _rasterizer.Rasterize(bodyStrokes);
        var body = _bases.Recognize(new RecognitionInput(canvas, bodyStrokes, noDigits, input.AttemptGeneration), profile);

        // Occam: when one base symbol explains ALL the ink at least as well as body + marks, the "mark" was part
        // of the base glyph (e.g. the stem of म or ज taken for ा). A bare bar must clearly improve the body to count.
        var onlyBar = marks.All(m => m.Role == ComponentRole.BarRight);
        if (whole.Top is not null && (body.Top is null || whole.Top.Score + (onlyBar ? 0.06 : 0.0) >= body.Top.Score))
            return whole;
        if (unexplained)
            return Uncertain(body, input, profile, "unexplained-component");
        if (body.Outcome != RecognitionOutcome.Accepted || body.Character is null)
            return body with { Reason = "body-" + (body.Reason ?? body.Outcome.ToString()) };

        var baseId = body.Character.SymbolId["deva.".Length..];
        var baseSymbol = _pack.Definition.Find(body.Character.SymbolId)!;
        string composedId;
        if (baseSymbol.Kind == SymbolKind.IndependentVowel)
        {
            // अ + ा/ो/ौ is how आ/ओ/औ are written; other vowel+matra pairs are not valid Hindi.
            composedId = (baseId, vowel) switch
            {
                ("a", "aa") => "deva.aa", ("a", "o") => "deva.o", ("a", "au") => "deva.au", ("e", "e") => "deva.ai",
                (_, null) => "deva." + baseId,
                _ => "",
            };
            if (composedId.Length == 0) return Uncertain(body, input, profile, "invalid-vowel-matra");
            if (sign is not null) composedId = DevanagariScriptPack.CombinationId(composedId["deva.".Length..], null, sign);
        }
        else composedId = DevanagariScriptPack.CombinationId(baseId, vowel, sign);

        var symbol = _pack.Definition.Find(composedId);
        if (symbol is null || input.Script.Find(composedId) is null) return Uncertain(body, input, profile, "combination-not-in-inventory");
        var top = body.Candidates[0];
        var composed = new RecognitionCandidate(composedId, symbol.Unicode, top.Score,
            new Dictionary<string, double>(top.Evidence) { ["components"] = marks.Count });
        return new RecognitionResult(RecognitionOutcome.Accepted, new[] { composed }.Concat(body.Candidates.Skip(1)).ToList(),
            new RecognizedCharacter(DevanagariScriptPack.ScriptId, composedId, symbol.Unicode), null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration);
    }

    /// <summary>Position grammar for matras and signs.</summary>
    private (string? Vowel, string? Sign, bool Unexplained) ReadMarks(DevanagariLayout layout, IReadOnlyList<DevanagariComponent> marks)
    {
        string? vowel = null, sign = null;
        var unexplained = false;
        var hy = layout.HeadlineY!.Value;
        var dots = marks.Where(m => m.Role == ComponentRole.Dot).ToList();
        var above = marks.Where(m => m.Role == ComponentRole.Above).ToList();
        var dotsAbove = dots.Where(d => d.Box.Bottom < hy + 0.02).ToList();
        var dotsRight = dots.Where(d => d.Box.X > layout.Body.Right && d.Box.Y > hy).ToList();

        // Chandrabindu: a cup-shaped arc above with a dot; anusvara: a dot above; visarga: two dots to the right.
        var cup = above.FirstOrDefault(a => a.Box.Width > 1.4 * a.Box.Height && Sag(a.Points) > 0.25 * a.Box.Height);
        if (cup is not null && dotsAbove.Count >= 1) { sign = "chandrabindu"; above.Remove(cup); dotsAbove.RemoveAt(0); }
        else if (dotsAbove.Count == 1) { sign = "anusvara"; dotsAbove.Clear(); }
        if (dotsRight.Count == 2) { sign ??= "visarga"; dotsRight.Clear(); }

        if (marks.Any(m => m.Role == ComponentRole.HookedBarLeft)) vowel = "i";
        else if (marks.Any(m => m.Role == ComponentRole.HookedBarRight)) vowel = "ii";
        else if (marks.Any(m => m.Role == ComponentRole.BarRight))
            vowel = above.Count switch { 0 => "aa", 1 => "o", 2 => "au", _ => null };
        else if (above.Count is 1 or 2) vowel = above.Count == 1 ? "e" : "ai";

        var below = marks.Where(m => m.Role == ComponentRole.Below).ToList();
        if (below.Count > 0)
        {
            if (vowel is not null) unexplained = true; // two vowel signs on one syllable
            var pts = below.Select(b => b.Points).ToList();
            var best = _below.Score(pts, 20);
            vowel = best.Count > 0 && best[0].Score >= 0.55 ? best[0].SymbolId : null;
            if (vowel is null) unexplained = true;
            if (vowel == "virama") { vowel = null; unexplained = true; } // a halant on a single consonant is not in the introductory inventory
        }
        if (above.Count > 2 || dotsAbove.Count > 0 || dotsRight.Count > 0 || marks.Any(m => m.Role == ComponentRole.Unknown)) unexplained = true;
        return (vowel, sign, unexplained);
    }

    /// <summary>How far the middle of a component sags below the line joining its ends (cup shape).</summary>
    private static double Sag(IReadOnlyList<Point2> p)
    {
        if (p.Count < 3) return 0;
        var a = p[0]; var b = p[^1];
        return p.Max(q => q.Y) - Math.Max(a.Y, b.Y);
    }

    private static RecognitionResult Uncertain(RecognitionResult body, RecognitionInput input, RecognitionProfile profile, string reason) =>
        new(RecognitionOutcome.Uncertain, body.Candidates, null, null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration, reason);

    private static WritingStroke Stroke(int index, IReadOnlyList<TrajectoryPoint> pts) =>
        new(index, pts, pts, new[] { 0 }, new StrokeGeometry(0, TimeSpan.Zero, 0, new double[8], default, false, 0));

    private static IReadOnlyList<Point2> Arc(double cx, double cy, double rx, double ry, double a0, double a1, int n = 16) =>
        Enumerable.Range(0, n + 1).Select(i => { var t = (a0 + (a1 - a0) * i / n) * Math.PI / 180; return new Point2(cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)); }).ToList();
    private static IReadOnlyList<Point2> Line((double X, double Y) a, (double X, double Y) b) => new[] { new Point2(a.X, a.Y), new Point2(b.X, b.Y) };
    private static IReadOnlyList<Point2> Concat(IReadOnlyList<Point2> a, IReadOnlyList<Point2> b) => a.Concat(b).ToList();
}
