using AirLearning.Core.Primitives;
using AirLearning.Writing.StateMachine;
using static AirLearning.Writing.StateMachine.WritingState;

namespace AirLearning.Writing.Tests;

/// <summary>T067 — every transition of data-model.md §7.</summary>
public class AirWritingStateMachineTests
{
    private long _t;
    private long _seq;

    private FingertipInput F(double x, double y, PenInput pen, LearnerInput learner = LearnerInput.Locked, int advanceMs = 33)
    {
        _t += advanceMs * 1000;
        return new FingertipInput(new MonotonicTimestamp(_t), new Point2(x, y), 0.9, pen, learner, ++_seq);
    }

    private FingertipInput Lost(int advanceMs = 33)
    {
        _t += advanceMs * 1000;
        return new FingertipInput(new MonotonicTimestamp(_t), null, 0, PenInput.Unknown, LearnerInput.Lost, ++_seq);
    }

    private MonotonicTimestamp Now => new(_t);

    private AirWritingStateMachine Ready()
    {
        var sm = new AirWritingStateMachine();
        sm.Start(authorized: true);
        Assert.Equal(CameraInitializing, sm.State);
        sm.CameraStarted();
        Assert.Equal(WaitingForLearner, sm.State);
        sm.LearnerSelected();
        Assert.Equal(LearnerCalibration, sm.State);
        sm.RegionConfirmed();
        Assert.Equal(WaitingForPen, sm.State);
        return sm;
    }

    private void Draw(AirWritingStateMachine sm, params (double X, double Y)[] pts)
    {
        foreach (var p in pts) sm.Observe(F(p.X, p.Y, PenInput.Down));
        sm.Observe(F(pts[^1].X, pts[^1].Y, PenInput.Up));
    }

    [Fact]
    public void Start_RequiresAuthorization_AndCameraFailureIsRecoverable()
    {
        var sm = new AirWritingStateMachine();
        Assert.Throws<InvalidOperationException>(() => sm.Start(false));
        sm.Start(true);
        sm.CameraFailed();
        Assert.Equal(RecoverableError, sm.State);
        sm.Recovered();
        Assert.Equal(WaitingForLearner, sm.State);
    }

    [Fact]
    public void PenDown_StartsStroke_PenUpCompletesStroke_NotCharacter()
    {
        var sm = Ready();
        var states = new List<WritingState>();
        sm.StateChanged += (_, s) => states.Add(s);
        sm.Observe(F(0.2, 0.2, PenInput.Up));
        Assert.Equal(TrackingFingertip, sm.State);
        Draw(sm, (0.2, 0.2), (0.3, 0.3), (0.4, 0.4));
        Assert.Contains(StrokeInProgress, states);
        Assert.Contains(StrokeCompleted, states);
        Assert.Equal(WaitingForAdditionalStrokes, sm.State);
        Assert.Single(sm.Strokes);
        Assert.Equal(3, sm.Strokes[0].Count);
    }

    [Fact]
    public void TrackingLoss_Suspends_AndResumesAsNewSegmentWithoutBridging()
    {
        var sm = Ready();
        sm.Observe(F(0.2, 0.2, PenInput.Down));
        sm.Observe(F(0.3, 0.2, PenInput.Down));
        sm.Observe(Lost());
        Assert.Equal(StrokeSuspended, sm.State);
        sm.Observe(F(0.7, 0.7, PenInput.Down));
        Assert.Equal(StrokeInProgress, sm.State);
        var pts = sm.Strokes[0];
        Assert.Equal(3, pts.Count); // no interpolated points were added across the gap
        Assert.True(pts[2].DiscontinuityBefore);
        Assert.False(pts[1].DiscontinuityBefore);
    }

    [Fact]
    public void LearnerAmbiguity_AlsoSuspends()
    {
        var sm = Ready();
        sm.Observe(F(0.2, 0.2, PenInput.Down));
        sm.Observe(F(0.25, 0.2, PenInput.Down, LearnerInput.Ambiguous));
        Assert.Equal(StrokeSuspended, sm.State);
    }

    [Fact]
    public void SuspendTimeout_EndsStroke()
    {
        var sm = Ready();
        sm.Observe(F(0.2, 0.2, PenInput.Down));
        sm.Observe(Lost());
        sm.Observe(Lost(advanceMs: 1100));
        Assert.Equal(WaitingForAdditionalStrokes, sm.State);
    }

    [Fact]
    public void CompletionTimeout_RequestsRecognition_OnlyFromCompletionEvaluation()
    {
        var sm = Ready();
        AttemptSnapshot? req = null;
        var states = new List<WritingState>();
        sm.StateChanged += (_, s) => states.Add(s);
        sm.RecognitionRequested += (_, a) => req = a;
        Draw(sm, (0.2, 0.2), (0.4, 0.4));
        sm.Tick(new MonotonicTimestamp(_t + 1_100_000));
        Assert.Null(req);
        sm.Tick(new MonotonicTimestamp(_t + 1_250_000));
        Assert.NotNull(req);
        Assert.Equal(CharacterRecognition, sm.State);
        Assert.True(states.IndexOf(CompletionEvaluation) < states.IndexOf(CharacterRecognition));
    }

    [Fact]
    public void NumberMode_UsesNumberTimeout_AndNumberRecognition()
    {
        var sm = Ready();
        sm.Kind = AttemptKind.Number;
        Draw(sm, (0.2, 0.2), (0.2, 0.6));            // "1"
        sm.Tick(new MonotonicTimestamp(_t + 1_300_000)); // longer than the character timeout, shorter than the number one
        Assert.Equal(WaitingForAdditionalStrokes, sm.State);
        Draw(sm, (0.6, 0.2), (0.5, 0.4), (0.6, 0.6));  // "5" continues the same number
        Assert.Equal(2, sm.Strokes.Count);
        sm.Done(Now);
        Assert.Equal(NumberRecognition, sm.State);
    }

    [Fact]
    public void Done_CommitsImmediately_AndIncompletePolicyWaitsForMore()
    {
        var policy = new IncompleteOnce();
        var sm = new AirWritingStateMachine(completion: policy);
        sm.Start(true); sm.CameraStarted(); sm.LearnerSelected(); sm.RegionConfirmed();
        Draw(sm, (0.2, 0.2), (0.4, 0.4));
        sm.Done(Now);
        Assert.Equal(WaitingForAdditionalStrokes, sm.State);
        sm.Done(Now);
        Assert.Equal(CharacterRecognition, sm.State);
    }

    private sealed class IncompleteOnce : ICompletionPolicy
    {
        private int _calls;
        public bool IsIncomplete(IReadOnlyList<IReadOnlyList<Model.TrajectoryPoint>> strokes, AttemptKind kind) => _calls++ == 0;
    }

    [Fact]
    public void Accepted_LeadsToFeedback_ThenNextInteraction_UncertainSkipsFeedback()
    {
        var sm = Ready();
        Draw(sm, (0.2, 0.2), (0.4, 0.4));
        sm.Done(Now);
        Assert.True(sm.RecognitionCompleted(sm.Generation, accepted: true));
        Assert.Equal(EducationalFeedback, sm.State);
        sm.FeedbackFinished(sm.Generation);
        Assert.Equal(WaitingForNextInteraction, sm.State);

        sm.Observe(F(0.5, 0.5, PenInput.Down)); // new attempt
        Assert.Equal(StrokeInProgress, sm.State);
        Assert.Single(sm.Strokes);
        sm.Observe(F(0.6, 0.6, PenInput.Up));
        sm.Done(Now);
        Assert.True(sm.RecognitionCompleted(sm.Generation, accepted: false));
        Assert.Equal(WaitingForNextInteraction, sm.State);
    }

    [Fact]
    public void UndoClearCancel_IncrementGeneration_AndStaleResultsAreIgnored()
    {
        var sm = Ready();
        Draw(sm, (0.1, 0.1), (0.2, 0.2));
        Draw(sm, (0.5, 0.5), (0.6, 0.6));
        var g0 = sm.Generation;
        sm.Undo(Now);
        Assert.Equal(g0 + 1, sm.Generation);
        Assert.Single(sm.Strokes);
        Assert.Equal(WaitingForAdditionalStrokes, sm.State);

        sm.Done(Now);
        var requested = sm.Generation;
        sm.Clear();
        Assert.Equal(WaitingForPen, sm.State);
        Assert.False(sm.RecognitionCompleted(requested, true)); // stale
        Assert.Empty(sm.Strokes);

        Draw(sm, (0.1, 0.1), (0.2, 0.2));
        var g1 = sm.Generation;
        sm.Cancel();
        Assert.Equal(g1 + 1, sm.Generation);
        Assert.Empty(sm.Strokes);
    }

    [Fact]
    public void Undo_OfOnlyStroke_ReturnsToWaitingForPen()
    {
        var sm = Ready();
        Draw(sm, (0.1, 0.1), (0.2, 0.2));
        sm.Undo(Now);
        Assert.Equal(WaitingForPen, sm.State);
    }

    [Theory]
    [InlineData(ContextChange.Mode)]
    [InlineData(ContextChange.Language)]
    [InlineData(ContextChange.Camera)]
    [InlineData(ContextChange.Learner)]
    public void ContextChange_CancelsAttempt(ContextChange change)
    {
        var sm = Ready();
        sm.Observe(F(0.1, 0.1, PenInput.Down));
        var g = sm.Generation;
        sm.ContextChanged(change);
        Assert.Empty(sm.Strokes);
        Assert.Equal(g + 1, sm.Generation);
        Assert.Equal(change == ContextChange.Learner ? WaitingForLearner : WaitingForPen, sm.State);
    }

    [Fact]
    public void PauseResume_ReturnsToStableState_AndRestartsCompletionTimer()
    {
        var sm = Ready();
        sm.Observe(F(0.1, 0.1, PenInput.Down));
        sm.Pause(Now);
        Assert.Equal(Paused, sm.State);
        sm.Observe(F(0.2, 0.2, PenInput.Down)); // ignored while paused
        Assert.Single(sm.Strokes);
        _t += 5_000_000;
        sm.Resume(Now);
        Assert.Equal(WaitingForAdditionalStrokes, sm.State);
        sm.Tick(new MonotonicTimestamp(_t + 500_000));
        Assert.Equal(WaitingForAdditionalStrokes, sm.State);
    }

    [Fact]
    public void CameraLost_GoesToRecoverableError_AndRecovers()
    {
        var sm = Ready();
        sm.Observe(F(0.1, 0.1, PenInput.Down));
        sm.CameraLost();
        Assert.Equal(RecoverableError, sm.State);
        Assert.Empty(sm.Strokes);
        sm.Recovered();
        Assert.Equal(WaitingForPen, sm.State);
    }

    [Fact]
    public void Terminate_ReleasesResources()
    {
        var sm = Ready();
        var released = false;
        sm.ResourcesReleased += (_, _) => released = true;
        sm.Observe(F(0.1, 0.1, PenInput.Down));
        sm.Terminate();
        Assert.Equal(SessionTerminated, sm.State);
        Assert.Empty(sm.Strokes);
        Assert.True(released);
    }
}
