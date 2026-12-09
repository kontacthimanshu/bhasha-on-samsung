using AirLearning.Core.Primitives;
using AirLearning.Core.Settings;
using AirLearning.Writing.Model;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Writing.Tests;

/// <summary>T132: timeouts come from the parent configuration; a tiny mark is never committed by timeout alone.</summary>
public class CompletionPolicyTests
{
    private static IReadOnlyList<IReadOnlyList<TrajectoryPoint>> Ink(params (double X, double Y)[] pts) =>
        new[] { pts.Select((p, i) => new TrajectoryPoint(new Point2(p.X, p.Y), new MonotonicTimestamp(i * 33_000), 0.9, false, PointProvenance.Raw, i)).ToList() };

    [Fact]
    public void Timings_ComeFromParentConfiguration()
    {
        var t = CompletionPolicy.TimingsFrom(new ParentConfiguration { CharacterCompletionMs = 900, NumberCompletionMs = 2000 });
        Assert.Equal(TimeSpan.FromMilliseconds(900), t.CharacterCompletion);
        Assert.Equal(TimeSpan.FromMilliseconds(2000), t.NumberCompletion);
        var d = CompletionPolicy.TimingsFrom(new ParentConfiguration());
        Assert.Equal(1200, d.CharacterCompletion.TotalMilliseconds);
        Assert.Equal(1500, d.NumberCompletion.TotalMilliseconds);
    }

    [Fact]
    public void LoneDot_IsIncomplete_RealInkIsNot()
    {
        var p = new CompletionPolicy();
        Assert.True(p.IsIncomplete(Ink((0.5, 0.5), (0.505, 0.502)), AttemptKind.Character));
        Assert.False(p.IsIncomplete(Ink((0.4, 0.3), (0.4, 0.7)), AttemptKind.Number));
        Assert.True(p.IsIncomplete(Array.Empty<IReadOnlyList<TrajectoryPoint>>(), AttemptKind.Character));
    }
}
