using AirLearning.Education.Contracts;
using AirLearning.Education.Feedback;
using AirLearning.Education.Tests.Fakes;

namespace AirLearning.Education.Tests;

public class FeedbackSequencerTests
{
    private static FeedbackPlan Plan(string id, int utterances = 3) =>
        new(FeedbackKind.Success, id, null,
            Enumerable.Range(0, utterances).Select(i => (FeedbackStep)new SpeakStep(new SpeechDefinition($"{id}.{i}", "x", "en"))).ToList(), 1);

    private static (FeedbackSequencer, FakeSpeechProvider, RecordingSceneRenderer) Make()
    {
        var speech = new FakeSpeechProvider();
        var renderer = new RecordingSceneRenderer();
        return (new FeedbackSequencer(new[] { speech }, new SceneAnimationDirector(renderer)), speech, renderer);
    }

    [Fact]
    public async Task NewPlan_CancelsThePrevious_AndNothingOverlaps()
    {
        var (seq, speech, _) = Make();
        speech.Duration = TimeSpan.FromMilliseconds(60);
        var first = seq.PlayAsync(Plan("one", 5), CancellationToken.None);
        await Task.Delay(30);
        var second = seq.PlayAsync(Plan("two"), CancellationToken.None);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await second;
        Assert.Equal(1, speech.MaxConcurrent);
        Assert.DoesNotContain("one.4", speech.Finished);
        Assert.Equal(new[] { "two.0", "two.1", "two.2" }, speech.Finished.Where(s => s.StartsWith("two")));
    }

    [Fact]
    public async Task Replay_RestartsCleanly()
    {
        var (seq, speech, _) = Make();
        await seq.PlayAsync(Plan("p", 2), CancellationToken.None);
        await seq.ReplayAsync(CancellationToken.None);
        Assert.Equal(new[] { "p.0", "p.1", "p.0", "p.1" }, speech.Finished);
        Assert.Equal(1, speech.MaxConcurrent);
    }

    [Fact]
    public async Task Completion_IsReportedOnlyAfterPlaybackEnds()
    {
        var (seq, speech, _) = Make();
        speech.Duration = TimeSpan.FromMilliseconds(40);
        FeedbackPlan? completed = null;
        var finishedAtCompletion = -1;
        seq.PlanCompleted += (_, p) => { completed = p; finishedAtCompletion = speech.Finished.Count; };
        await seq.PlayAsync(Plan("c", 3), CancellationToken.None);
        Assert.NotNull(completed);
        Assert.Equal(3, finishedAtCompletion);
    }

    [Fact]
    public async Task UnavailableSpeech_IsReported_NotFaked()
    {
        var (seq, speech, _) = Make();
        speech.Can = _ => false;
        var missing = 0;
        seq.SpeechUnavailable += (_, _) => missing++;
        await seq.PlayAsync(Plan("m", 2), CancellationToken.None);
        Assert.Equal(2, missing);
        Assert.Empty(speech.Finished);
    }
}
