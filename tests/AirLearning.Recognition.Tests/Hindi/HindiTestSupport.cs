using AirLearning.Core.Primitives;
using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Session;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Recognition.Tests.Hindi;

/// <summary>SYNTHETIC Devanagari drawings built from the draft templates (engineering signal only).</summary>
internal static class HindiTestSupport
{
    public static readonly DevanagariScriptPack Pack = new();
    public static readonly CharacterRasterizer Rasterizer = new();
    public static readonly DevanagariSyllableRecognizer Recognizer = Pack.CreateRecognizer(Rasterizer);

    public static (double X, double Y)[][] Base(string id, string variant = "headline-first") =>
        Pack.Templates.First(t => t.SymbolId == "deva." + id && (t.Variant == variant || !id.Contains('.') && t.Variant == "1" || id.StartsWith("digit")))
            .Strokes.Select(s => s.Select(p => (p.X, p.Y)).ToArray()).ToArray();

    /// <summary>Adds matra/sign strokes in the template frame (headline y = 0.15, baseline y = 0.85).</summary>
    public static (double X, double Y)[][] With(string baseId, string? matra = null, string? sign = null, bool marksFirst = false)
    {
        var strokes = Base(baseId).ToList();
        var extra = new List<(double, double)[]>();
        static (double, double)[] Arc(double cx, double cy, double rx, double ry, double a0, double a1) =>
            Enumerable.Range(0, 17).Select(i => { var t = (a0 + (a1 - a0) * i / 16.0) * Math.PI / 180; return (cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)); }).ToArray();
        switch (matra)
        {
            case "aa": extra.Add(new[] { (1.02, 0.15), (1.02, 0.85) }); strokes[0] = new[] { (0.1, 0.15), (1.02, 0.15) }; break;
            case "i": extra.Add(new[] { (0.0, 0.85), (0.0, 0.15) }.Concat(Arc(0.2, 0.12, 0.2, 0.1, 180, 340)).ToArray()); strokes[0] = new[] { (0.0, 0.15), (0.9, 0.15) }; break;
            case "ii": extra.Add(new[] { (1.02, 0.85), (1.02, 0.15) }.Concat(Arc(0.82, 0.12, 0.2, 0.1, 0, -160)).ToArray()); strokes[0] = new[] { (0.1, 0.15), (1.02, 0.15) }; break;
            case "e": extra.Add(new[] { (0.62, 0.15), (0.45, 0.0) }); break;
            case "ai": extra.Add(new[] { (0.62, 0.15), (0.45, 0.0) }); extra.Add(new[] { (0.75, 0.15), (0.58, 0.0) }); break;
            case "o": extra.Add(new[] { (1.02, 0.15), (1.02, 0.85) }); extra.Add(new[] { (1.0, 0.15), (0.84, 0.0) }); strokes[0] = new[] { (0.1, 0.15), (1.02, 0.15) }; break;
            case "u": extra.Add(Arc(0.62, 1.0, 0.1, 0.1, -90, 170)); break;
            case "uu": extra.Add(Arc(0.62, 0.98, 0.1, 0.09, -90, -250).Concat(new[] { (0.66, 1.05), (0.8, 1.1) }).ToArray()); break;
        }
        switch (sign)
        {
            case "anusvara": extra.Add(new[] { (0.7, 0.04), (0.71, 0.05) }); break;
            case "chandrabindu": extra.Add(Arc(0.62, 0.0, 0.1, 0.07, 180, 0)); extra.Add(new[] { (0.62, -0.02), (0.63, -0.01) }); break;
        }
        return marksFirst ? extra.Concat(strokes).ToArray() : strokes.Concat(extra).ToArray();
    }

    public static IReadOnlyList<IReadOnlyList<TrajectoryPoint>> Raw((double X, double Y)[][] glyph, double jitter = 0.004, int seed = 1, double scale = 0.6, double rotDeg = 0, double shear = 0)
    {
        var b = new SyntheticTrajectoryBuilder { Jitter = jitter, Seed = seed };
        var a = rotDeg * Math.PI / 180;
        foreach (var s in glyph)
            b.Stroke(s.Select(p =>
            {
                double x = p.X - 0.5 + shear * (p.Y - 0.5), y = p.Y - 0.5;
                return (0.5 + (x * Math.Cos(a) - y * Math.Sin(a)) * scale, 0.5 + (x * Math.Sin(a) + y * Math.Cos(a)) * scale);
            }).ToArray());
        return b.BuildRaw();
    }

    public static RecognitionResult Recognize(IReadOnlyList<IReadOnlyList<TrajectoryPoint>> raw)
    {
        var coord = new RecognitionCoordinator(Recognizer, Rasterizer, new StrokeReconstructor(), () => 1);
        return coord.Recognize(new AttemptSnapshot(1, AttemptKind.Character, raw), Pack.Definition, DevanagariScriptPack.Profile);
    }

    public static IReadOnlyList<IReadOnlyList<Point2>> Segments((double X, double Y)[][] glyph) =>
        glyph.Select(s => (IReadOnlyList<Point2>)s.Select(p => new Point2(p.X, p.Y)).ToList()).ToList();
}
