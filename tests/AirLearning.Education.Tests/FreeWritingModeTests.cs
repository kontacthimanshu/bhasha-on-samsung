using AirLearning.Core.Session;
using AirLearning.Education.Contracts;
using AirLearning.Education.Knowledge;
using AirLearning.Education.Modes;
using AirLearning.Recognition.Contracts;

namespace AirLearning.Education.Tests;

public class FreeWritingModeTests
{
    private static readonly KnowledgeEngine Engine = new(Registries.ShippedPreview());
    private static readonly LearningContext Ctx = new(LearningModeId.FreeWriting, "en");

    [Fact]
    public void HasNoTarget()
    {
        var m = new FreeWritingMode();
        Assert.Null(m.TargetSymbolId);
        Assert.Null(m.TargetValue);
        Assert.Equal(LearningModeId.FreeWriting, m.Id);
    }

    [Fact]
    public void Accepted_GetsItsOwnFeedback()
    {
        var plan = new FreeWritingMode().OnResult(KnowledgeEngineTests.Char("Latn", "latn.C", "C"), Engine, Ctx);
        Assert.Equal(FeedbackKind.Success, plan.Kind);
        Assert.Equal("latn.C", plan.SymbolId);
    }

    [Theory]
    [InlineData(RecognitionOutcome.Uncertain)]
    [InlineData(RecognitionOutcome.Unknown)]
    [InlineData(RecognitionOutcome.Incomplete)]
    public void NonAccepted_GetsOnlyRetryPhrases(RecognitionOutcome o)
    {
        var plan = new FreeWritingMode().OnResult(KnowledgeEngineTests.Char("Latn", "latn.C", "C", o), Engine, Ctx);
        Assert.Equal(FeedbackKind.Retry, plan.Kind);
        Assert.All(plan.Steps, s => Assert.IsType<SpeakStep>(s));
    }

    [Fact]
    public void OutOfRange_GetsAnExplanation()
    {
        var plan = new FreeWritingMode(Writing.StateMachine.AttemptKind.Number).OnResult(KnowledgeEngineTests.Num(250, "250", "Latn", RecognitionOutcome.OutOfRange), Engine, Ctx);
        Assert.Equal(FeedbackKind.Explanation, plan.Kind);
    }
}
