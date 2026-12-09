using AirLearning.Core.Primitives;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Templates;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;

namespace AirLearning.Recognition.Tests;

/// <summary>SYNTHETIC test glyphs (engineering signal only, never evaluation evidence).</summary>
internal static class SyntheticGlyphs
{
    public static readonly Dictionary<string, (double X, double Y)[][]> Shapes = new()
    {
        ["t.L"] = new[] { new[] { (0.25, 0.1), (0.25, 0.9), (0.8, 0.9) } },
        ["t.T"] = new[] { new[] { (0.1, 0.1), (0.9, 0.1) }, new[] { (0.5, 0.1), (0.5, 0.9) } },
        ["t.N"] = new[] { new[] { (0.2, 0.9), (0.2, 0.1), (0.8, 0.9), (0.8, 0.1) } },
        ["t.Z"] = new[] { new[] { (0.2, 0.1), (0.8, 0.1), (0.2, 0.9), (0.8, 0.9) } },
        ["t.X"] = new[] { new[] { (0.15, 0.1), (0.85, 0.9) }, new[] { (0.85, 0.1), (0.15, 0.9) } },
        ["t.V"] = new[] { new[] { (0.1, 0.1), (0.5, 0.9), (0.9, 0.1) } },
        ["t.H"] = new[] { new[] { (0.2, 0.1), (0.2, 0.9) }, new[] { (0.8, 0.1), (0.8, 0.9) }, new[] { (0.2, 0.5), (0.8, 0.5) } },
        ["t.O"] = new[] { Ellipse(0.5, 0.5, 0.35, 0.42, 0, 360) },
        ["t.C"] = new[] { Ellipse(0.55, 0.5, 0.38, 0.42, 45, 315) },
        ["t.8"] = new[] { Ellipse(0.5, 0.28, 0.2, 0.2, 90, 450), Ellipse(0.5, 0.71, 0.24, 0.22, -90, 270) },
    };

    public static (double, double)[] Ellipse(double cx, double cy, double rx, double ry, double from, double to, int n = 32) =>
        Enumerable.Range(0, n + 1).Select(i => { var t = (from + (to - from) * i / n) * Math.PI / 180; return (cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)); }).ToArray();

    public static ScriptDefinition Script { get; } = new("Test", "Synthetic test script", WritingDirection.LeftToRight,
        Shapes.Keys.Select(k => new ScriptSymbol(k, k.Substring(2), SymbolKind.Letter)).ToList());

    public static TemplateSet Templates { get; } = new("Test", "test-1",
        Shapes.Select(kv => new SymbolTemplate(kv.Key, "default",
            kv.Value.Select(s => (IReadOnlyList<Point2>)s.Select(p => new Point2(p.X, p.Y)).ToList()).ToList())).ToList());

    /// <summary>Transforms a glyph: scale about the centre, rotate (deg, clockwise on screen), translate; optionally reverse strokes / order.</summary>
    public static (double, double)[][] Variant(string id, double scale = 1, double rotateDeg = 0, double dx = 0, double dy = 0, bool reverseDirection = false, bool reverseOrder = false)
    {
        var a = rotateDeg * Math.PI / 180;
        var strokes = Shapes[id].Select(s =>
        {
            var pts = s.Select(p =>
            {
                double x = p.X - 0.5, y = p.Y - 0.5;
                var rx = x * Math.Cos(a) - y * Math.Sin(a);
                var ry = x * Math.Sin(a) + y * Math.Cos(a);
                return (0.5 + rx * scale + dx, 0.5 + ry * scale + dy);
            }).ToArray();
            return reverseDirection ? pts.Reverse().ToArray() : pts;
        }).ToArray();
        return reverseOrder ? strokes.Reverse().ToArray() : strokes;
    }

    public static IReadOnlyList<WritingStroke> Strokes((double, double)[][] glyph, double jitter = 0.004, int seed = 1)
    {
        var b = new SyntheticTrajectoryBuilder { Jitter = jitter, Seed = seed };
        foreach (var s in glyph) b.Stroke(s);
        return new StrokeReconstructor().Reconstruct(b.BuildRaw());
    }

    public static readonly CharacterRasterizer Rasterizer = new();

    public static FusionRecognizer Recognizer(IStructuralRules? rules = null) => FusionRecognizer.FromTemplates(Templates, Rasterizer, rules);

    public static RecognitionResult Recognize((double, double)[][] glyph, RecognitionProfile? profile = null, int generation = 1, int seed = 1)
    {
        var strokes = Strokes(glyph, seed: seed);
        using var canvas = Rasterizer.Rasterize(strokes);
        return Recognizer().Recognize(new RecognitionInput(canvas, strokes, Script, generation), profile ?? RecognitionProfile.Default);
    }
}
