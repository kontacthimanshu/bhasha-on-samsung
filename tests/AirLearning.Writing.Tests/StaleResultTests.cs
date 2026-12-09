using AirLearning.Core.Primitives;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Writing.Tests;

/// <summary>T094: results for an outdated attempt generation are discarded.</summary>
public class StaleResultTests
{
    private static MonotonicTimestamp T(int ms) => MonotonicTimestamp.FromMilliseconds(ms);

    private static (AirWritingStateMachine Sm, int Generation) Recognizing()
    {
        var sm = new AirWritingStateMachine();
        sm.Start(true); sm.CameraStarted(); sm.LearnerSelected(); sm.RegionConfirmed();
        AttemptSnapshot? requested = null;
        sm.RecognitionRequested += (_, a) => requested = a;
        for (var i = 0; i < 10; i++)
            sm.Observe(new FingertipInput(T(i * 33), new Point2(0.1 * i / 2, 0.5), 1, PenInput.Down, LearnerInput.Locked, i));
        sm.Observe(new FingertipInput(T(400), new Point2(0.5, 0.5), 1, PenInput.Up, LearnerInput.Locked, 11));
        sm.Done(T(450));
        Assert.NotNull(requested);
        Assert.Equal(WritingState.CharacterRecognition, sm.State);
        return (sm, requested!.Generation);
    }

    [Fact]
    public void UndoDuringRecognition_DiscardsTheResult()
    {
        var (sm, g) = Recognizing();
        sm.Undo(T(500));
        Assert.False(sm.RecognitionCompleted(g, accepted: true));
        Assert.NotEqual(WritingState.EducationalFeedback, sm.State);
    }

    [Fact]
    public void ClearDuringRecognition_DiscardsTheResult()
    {
        var (sm, g) = Recognizing();
        sm.Clear();
        Assert.False(sm.RecognitionCompleted(g, accepted: true));
        Assert.Equal(WritingState.WaitingForPen, sm.State);
    }

    [Fact]
    public void CancelDuringRecognition_DiscardsTheResult()
    {
        var (sm, g) = Recognizing();
        sm.Cancel();
        Assert.False(sm.RecognitionCompleted(g, accepted: false));
    }

    [Fact]
    public void CurrentGeneration_IsDelivered()
    {
        var (sm, g) = Recognizing();
        Assert.True(sm.RecognitionCompleted(g, accepted: true));
        Assert.Equal(WritingState.EducationalFeedback, sm.State);
    }
}
