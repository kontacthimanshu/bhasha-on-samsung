using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Numbers;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;

namespace AirLearning.Recognition.Tests.Numbers;

/// <summary>SYNTHETIC multi-digit numbers laid out from the draft digit templates (engineering signal only).</summary>
internal static class NumberTestSupport
{
    public static readonly CharacterRasterizer Rasterizer = new();
    public static readonly NumberAssembler Assembler = new(Rasterizer);
    public static readonly RecognitionProfile Profile = RecognitionProfile.Default with { Weights = new FusionWeights(0.55, 0.45, 0) };
    public static readonly ScriptDefinition[] Both = { DigitScripts.Latn, DigitScripts.Deva };

    public static (double X, double Y)[][] Digit(string script, int d, int variant = 0)
    {
        var set = DigitScripts.TemplatesFor(script);
        var prefix = script == "Deva" ? "deva" : "latn";
        var all = set.Templates.Where(t => t.SymbolId == $"{prefix}.digit.{d}").ToList();
        return all[variant % all.Count].Strokes.Select(s => s.Select(p => (p.X, p.Y)).ToArray()).ToArray();
    }

    /// <summary>Lays digits out left to right ("1","5" → 15). <paramref name="scripts"/> gives the script per digit.</summary>
    public static (double X, double Y)[][] Number(IReadOnlyList<int> digits, IReadOnlyList<string> scripts, double gap = 0.35, IReadOnlyList<double>? extraGaps = null)
    {
        var strokes = new List<(double, double)[]>();
        var x = 0.0;
        for (var i = 0; i < digits.Count; i++)
        {
            var g = Digit(scripts[i], digits[i]);
            var minX = g.SelectMany(s => s).Min(p => p.X);
            var maxX = g.SelectMany(s => s).Max(p => p.X);
            strokes.AddRange(g.Select(s => s.Select(p => (p.X - minX + x, p.Y)).ToArray()));
            x += maxX - minX + gap + (extraGaps?[i] ?? 0);
        }
        return strokes.ToArray();
    }

    public static (double X, double Y)[][] Number(int value, string script) =>
        Number(value.ToString().Select(c => c - '0').ToList(), Enumerable.Repeat(script, value.ToString().Length).ToList());

    public static IReadOnlyList<WritingStroke> Strokes((double X, double Y)[][] glyph, int seed = 1, double jitter = 0.002, bool reverseOrder = false)
    {
        var maxX = glyph.SelectMany(s => s).Max(p => p.X);
        var scale = 0.8 / Math.Max(maxX, 1.0);
        var b = new SyntheticTrajectoryBuilder { Jitter = jitter, Seed = seed };
        foreach (var s in reverseOrder ? glyph.Reverse() : glyph)
            b.Stroke(s.Select(p => (0.1 + p.X * scale, 0.3 + p.Y * scale)).ToArray());
        return new StrokeReconstructor().Reconstruct(b.BuildRaw());
    }

    public static RecognitionResult Assemble((double X, double Y)[][] glyph, IReadOnlyList<ScriptDefinition>? scripts = null, int seed = 1) =>
        Assembler.Assemble(Strokes(glyph, seed), scripts ?? Both, Profile, 1);
}
