using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Pen;

namespace AirLearning.Vision.Tests;

/// <summary>Finger-fold pen: the red dot (index tip) inside the yellow palm circle lifts the pen.</summary>
public class FingerFoldPenSourceTests
{
    private static readonly RemoteKeyState NoKeys = default;

    /// <summary>An upright hand at (cx, cy) with palm length <paramref name="s"/> (height units, square frame);
    /// the index tip sits <paramref name="tipFromMcp"/>×s above the knuckles (negative = folded into the palm).</summary>
    private static HandObservation Hand(double cx, double cy, double s, double tipFromMcp)
    {
        var lm = new Point3[21];
        var mcpY = cy - 0.5 * s;
        for (var i = 0; i < 21; i++) lm[i] = new Point3(cx, cy, 0);
        lm[HandObservation.Wrist] = new Point3(cx, cy + 0.5 * s, 0);
        lm[HandObservation.IndexMcp] = new Point3(cx - 0.25 * s, mcpY, 0);
        lm[HandObservation.MiddleMcp] = new Point3(cx, mcpY, 0);
        lm[FingerFoldPenSource.RingMcp] = new Point3(cx + 0.2 * s, mcpY, 0);
        lm[HandObservation.PinkyMcp] = new Point3(cx + 0.4 * s, mcpY, 0);
        lm[HandObservation.IndexTip] = new Point3(cx - 0.25 * s, mcpY - tipFromMcp * s, 0);
        return new HandObservation(0, default, lm, Handedness.Right, 0.9, 0.95, 1);
    }

    private static PenState Step(FingerFoldPenSource pen, HandObservation h) => pen.Evaluate(h, NoKeys, TimeSpan.Zero).State;

    [Fact]
    public void FingerUp_Writes_FoldedIntoPalm_Lifts()
    {
        var pen = new FingerFoldPenSource(aspect: 1.0);
        Assert.Equal(PenState.Up, Step(pen, Hand(0.5, 0.5, 0.2, 0.9)));   // needs 2 frames outside
        Assert.Equal(PenState.Down, Step(pen, Hand(0.5, 0.5, 0.2, 0.9)));
        Assert.Equal(PenState.Up, Step(pen, Hand(0.5, 0.5, 0.2, -0.2)));  // tip dropped into the palm
        Assert.Equal(PenState.Up, Step(pen, Hand(0.5, 0.5, 0.2, -0.2)));
    }

    [Fact]
    public void MovingTheWholeHand_DoesNotChangeThePen()
    {
        var pen = new FingerFoldPenSource(aspect: 1.0);
        Step(pen, Hand(0.2, 0.3, 0.15, 0.9));
        foreach (var (x, y, s) in new[] { (0.3, 0.35, 0.15), (0.6, 0.6, 0.18), (0.8, 0.4, 0.12), (0.5, 0.7, 0.25) })
            Assert.Equal(PenState.Down, Step(pen, Hand(x, y, s, 0.9)));
    }

    [Fact]
    public void StartingToFold_LiftsBeforeTheTipReachesThePalm()
    {
        var pen = new FingerFoldPenSource(aspect: 1.0);
        Step(pen, Hand(0.5, 0.5, 0.2, 0.9));
        Assert.Equal(PenState.Down, Step(pen, Hand(0.5, 0.5, 0.2, 0.9)));
        // Halfway through the fold the tip is still outside the circle, but well in from its extended distance.
        Assert.True(pen.TipToPalm(Hand(0.5, 0.5, 0.2, 0.33)) > pen.PalmRadius);
        Assert.Equal(PenState.Up, Step(pen, Hand(0.5, 0.5, 0.2, 0.33)));
    }

    [Fact]
    public void Hysteresis_NoFlickerAtTheCircleEdge()
    {
        var pen = new FingerFoldPenSource(aspect: 1.0);
        // Hovering between lift and down thresholds after a lift: stays lifted.
        var states = new[] { 0.35, 0.40, 0.38, 0.42 }.Select(t => Step(pen, Hand(0.5, 0.5, 0.2, t))).ToList();
        Assert.All(states, s => Assert.Equal(PenState.Up, s));
        Assert.Equal(PenState.Unknown, pen.Evaluate(null, NoKeys, TimeSpan.Zero).State);
    }

    [Fact]
    public void AspectCorrection_MakesTheSameHandMeasureTheSame()
    {
        var square = new FingerFoldPenSource(aspect: 1.0);
        var wide = new FingerFoldPenSource(aspect: 16.0 / 9.0);
        var h = Hand(0.5, 0.5, 0.2, 0.9);
        // Same physical hand in a 16:9 frame: x shrinks by the aspect in normalized units.
        var squeezed = h with { Landmarks = h.Landmarks.Select(p => new Point3(0.5 + (p.X - 0.5) * 9 / 16.0, p.Y, p.Z)).ToArray() };
        Assert.Equal(square.TipToPalm(h), wide.TipToPalm(squeezed), 6);
    }
}
