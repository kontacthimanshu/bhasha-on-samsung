using AirLearning.Core.Primitives;
using AirLearning.Languages.English;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Session;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Recognition.Tests.English;

internal static class EnglishTestSupport
{
    public static readonly EnglishScriptPack Pack = new();
    public static readonly CharacterRasterizer Rasterizer = new();
    public static readonly FusionRecognizer Recognizer = Pack.CreateRecognizer(Rasterizer);

    public static RecognitionResult Recognize(IReadOnlyList<IReadOnlyList<TrajectoryPoint>> raw, ScriptDefinition? script = null)
    {
        var coord = new RecognitionCoordinator(Recognizer, Rasterizer, new StrokeReconstructor(), () => 1);
        return coord.Recognize(new AttemptSnapshot(1, AttemptKind.Character, raw), script ?? Pack.Definition, EnglishScriptPack.Profile);
    }

    /// <summary>
    /// SYNTHETIC distorted copies of a template: random scale, aspect, shear, rotation ±8°, jitter and
    /// placement inside the writing region. They are DERIVED FROM THE TEMPLATES, so they measure robustness
    /// to distortion only, never accuracy on real children's writing.
    /// </summary>
    public static IEnumerable<IReadOnlyList<IReadOnlyList<TrajectoryPoint>>> SyntheticVariants(SymbolTemplate t, int count, int seed)
    {
        var rng = new Random(seed);
        for (var i = 0; i < count; i++)
        {
            var scale = 0.55 + rng.NextDouble() * 0.4;
            var aspect = 0.85 + rng.NextDouble() * 0.3;
            var shear = (rng.NextDouble() - 0.5) * 0.2;
            var rot = (rng.NextDouble() - 0.5) * 16 * Math.PI / 180;
            var dx = (rng.NextDouble() - 0.5) * 0.1;
            var dy = (rng.NextDouble() - 0.5) * 0.1;
            var b = new SyntheticTrajectoryBuilder { Jitter = 0.006, Seed = seed * 100 + i };
            foreach (var s in t.Strokes)
                b.Stroke(s.Select(p =>
                {
                    double x = p.X - 0.5, y = p.Y - 0.5;
                    x = x * aspect + shear * y;
                    var rx = x * Math.Cos(rot) - y * Math.Sin(rot);
                    var ry = x * Math.Sin(rot) + y * Math.Cos(rot);
                    return (0.5 + rx * scale + dx, 0.5 + ry * scale + dy);
                }).ToArray());
            yield return b.BuildRaw();
        }
    }
}
