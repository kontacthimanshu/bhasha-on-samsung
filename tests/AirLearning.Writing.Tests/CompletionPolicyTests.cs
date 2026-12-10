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
        var t = CompletionPolicy.TimingsFrom(new ParentConfiguration { PenMechanism = PenMechanism.Pinch, CharacterCompletionMs = 900, NumberCompletionMs = 2000 });
        Assert.Equal(TimeSpan.FromMilliseconds(900), t.CharacterCompletion);
        Assert.Equal(TimeSpan.FromMilliseconds(2000), t.NumberCompletion);
        var d = CompletionPolicy.TimingsFrom(new ParentConfiguration { PenMechanism = PenMechanism.Pinch });
        Assert.Equal(1200, d.CharacterCompletion.TotalMilliseconds);
        Assert.Equal(1500, d.NumberCompletion.TotalMilliseconds);
    }

    [Fact]
    public void FingerFold_KeepsAllStrokesWhileThePenIsUp_UntilDone()
    {
        var m = CompletionPolicy.CreateMachine(new ParentConfiguration { PenMechanism = PenMechanism.FingerFold });
        m.Start(authorized: true); m.CameraStarted(); m.LearnerSelected(); m.RegionConfirmed();
        FingertipInput At(long ms, double x, PenInput pen) =>
            new(new MonotonicTimestamp(ms * 1000), new Point2(x, 0.5), 0.9, pen, LearnerInput.Locked, ms);
        // Stroke 1, lift, a long move with the finger folded, stroke 2 over the same place.
        for (var t = 0; t <= 300; t += 100) m.Observe(At(t, 0.2 + t / 1000.0, PenInput.Down));
        m.Observe(At(400, 0.5, PenInput.Up));
        for (var t = 500; t <= 30_000; t += 500) { m.Observe(At(t, 0.3, PenInput.Up)); m.Tick(new MonotonicTimestamp(t * 1000L)); }
        Assert.Equal(WritingState.WaitingForAdditionalStrokes, m.State);
        for (var t = 30_100; t <= 30_400; t += 100) m.Observe(At(t, 0.2 + (t - 30_000) / 1000.0, PenInput.Down));
        Assert.Equal(2, m.Strokes.Count);
        AttemptSnapshot? asked = null;
        m.RecognitionRequested += (_, a) => asked = a;
        m.Done(new MonotonicTimestamp(30_500_000));
        Assert.Equal(2, asked!.RawStrokes.Count);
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
