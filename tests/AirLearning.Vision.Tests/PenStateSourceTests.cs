using AirLearning.Core.Primitives;
using AirLearning.TestKit.Fakes;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Pen;

namespace AirLearning.Vision.Tests;

/// <summary>T063.</summary>
public class PenStateSourceTests
{
    private static readonly RemoteKeyState NoKeys = default;
    private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    [Fact]
    public void Pinch_HysteresisPreventsFlickerAtThreshold()
    {
        var pen = new PinchPenSource(0.38, 0.55);
        var states = new List<PenState>();
        // Oscillate around the down threshold after going down once.
        foreach (var d in new[] { 1.0, 0.30, 0.40, 0.36, 0.45, 0.39, 0.50, 0.60, 0.50, 0.45 })
            states.Add(pen.Evaluate(SyntheticHands.Hand(1, new Point2(0.5, 0.5), pinch: d), NoKeys, TimeSpan.Zero).State);
        Assert.Equal(new[] { PenState.Up, PenState.Down, PenState.Down, PenState.Down, PenState.Down, PenState.Down, PenState.Down, PenState.Up, PenState.Up, PenState.Up }, states);
    }

    [Fact]
    public void Pinch_IsNormalizedByHandScale()
    {
        var near = new PinchPenSource();
        var far = new PinchPenSource();
        // Same gesture, hand twice as big (closer to the camera): same normalized pinch → same state.
        Assert.Equal(PenState.Down, near.Evaluate(SyntheticHands.Hand(1, new Point2(0.5, 0.5), scale: 0.10, pinch: 0.3), NoKeys, TimeSpan.Zero).State);
        Assert.Equal(PenState.Down, far.Evaluate(SyntheticHands.Hand(1, new Point2(0.5, 0.5), scale: 0.20, pinch: 0.3), NoKeys, TimeSpan.Zero).State);
        Assert.Equal(PenState.Unknown, near.Evaluate(null, NoKeys, TimeSpan.Zero).State);
    }

    [Fact]
    public void Dwell_TriggersAfterConfiguredTime_InsideRegionOnly()
    {
        var region = new RectF(0.25, 0.25, 0.5, 0.5);
        var pen = new DwellPenSource(region.Contains, Ms(600));
        var inside = SyntheticHands.Hand(1, new Point2(0.5, 0.5));
        Assert.Equal(PenState.Up, pen.Evaluate(inside, NoKeys, Ms(0)).State);
        Assert.Equal(PenState.Up, pen.Evaluate(inside, NoKeys, Ms(500)).State);
        Assert.Equal(PenState.Down, pen.Evaluate(inside, NoKeys, Ms(650)).State);

        var outsidePen = new DwellPenSource(region.Contains, Ms(600));
        var outside = SyntheticHands.Hand(1, new Point2(0.1, 0.1));
        for (var t = 0; t <= 3000; t += 100)
            Assert.Equal(PenState.Up, outsidePen.Evaluate(outside, NoKeys, Ms(t)).State);
    }

    [Fact]
    public void Remote_HoldAtLeastThreshold_IsDown_ReleaseIsUp()
    {
        var pen = new RemotePenSource(Ms(250));
        var pressedAt = Ms(1000);
        Assert.Equal(PenState.Up, pen.Evaluate(null, new RemoteKeyState(true, pressedAt), Ms(1100)).State);
        Assert.Equal(PenState.Down, pen.Evaluate(null, new RemoteKeyState(true, pressedAt), Ms(1250)).State);
        Assert.Equal(PenState.Up, pen.Evaluate(null, new RemoteKeyState(false, pressedAt), Ms(1400)).State);
    }

    [Fact]
    public void Remote_ShortPress_ProducesNoDownAtAll()
    {
        var pen = new RemotePenSource(Ms(250));
        var pressedAt = Ms(0);
        var states = new List<PenState>();
        for (var t = 0; t <= 200; t += 20) states.Add(pen.Evaluate(null, new RemoteKeyState(true, pressedAt), Ms(t)).State);
        states.Add(pen.Evaluate(null, new RemoteKeyState(false, pressedAt), Ms(220)).State);
        Assert.DoesNotContain(PenState.Down, states);
    }
}
