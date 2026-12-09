using AirLearning.Core.Primitives;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Writing.Tests;

/// <summary>T172: a camera disconnect mid-stroke stops writing, adds nothing afterwards, and never bridges on recovery.</summary>
public class DisconnectMidStrokeTests
{
    private long _t;
    private FingertipInput F(double x, double y, PenInput pen) { _t += 33_000; return new FingertipInput(new MonotonicTimestamp(_t), new Point2(x, y), 0.9, pen, LearnerInput.Locked, _t); }

    private static AirWritingStateMachine Ready()
    {
        var sm = new AirWritingStateMachine();
        sm.Start(authorized: true);
        sm.CameraStarted();
        sm.LearnerSelected();
        sm.RegionConfirmed();
        return sm;
    }

    [Fact]
    public void Disconnect_DuringStroke_GoesToRecoverableError_AndAppendsNothing()
    {
        var sm = Ready();
        sm.Observe(F(0.2, 0.2, PenInput.Down));
        sm.Observe(F(0.3, 0.3, PenInput.Down));
        Assert.Equal(WritingState.StrokeInProgress, sm.State);
        var appended = 0;
        sm.PointAppended += (_, _) => appended++;
        var generation = sm.Generation;

        sm.CameraLost();
        Assert.Equal(WritingState.RecoverableError, sm.State);
        Assert.True(sm.Generation > generation); // any in-flight recognition of the broken attempt is stale
        sm.Observe(F(0.4, 0.4, PenInput.Down));
        sm.Observe(F(0.5, 0.5, PenInput.Down));
        Assert.Equal(0, appended);
        Assert.Empty(sm.Strokes);
    }

    [Fact]
    public void Recovery_StartsFresh_WithoutBridgingAcrossTheGap()
    {
        var sm = Ready();
        sm.Observe(F(0.2, 0.2, PenInput.Down));
        sm.Observe(F(0.3, 0.3, PenInput.Down));
        sm.CameraLost();
        sm.Recovered();
        Assert.Equal(WritingState.WaitingForPen, sm.State);

        sm.Observe(F(0.8, 0.8, PenInput.Down));
        sm.Observe(F(0.85, 0.8, PenInput.Down));
        var stroke = Assert.Single(sm.Strokes);
        Assert.All(stroke, p => Assert.True(p.Position.X >= 0.8)); // no point from before the disconnect, no connecting line
    }

    [Fact]
    public void CameraFailure_BeforeWriting_IsRecoverable()
    {
        var sm = new AirWritingStateMachine();
        sm.Start(authorized: true);
        sm.CameraFailed();
        Assert.Equal(WritingState.RecoverableError, sm.State);
        sm.Recovered();
        Assert.Equal(WritingState.WaitingForLearner, sm.State);
    }
}
