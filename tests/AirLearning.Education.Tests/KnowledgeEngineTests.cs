using AirLearning.Core.Session;
using AirLearning.Education.Contracts;
using AirLearning.Education.Knowledge;
using AirLearning.Recognition.Contracts;

namespace AirLearning.Education.Tests;

public class KnowledgeEngineTests
{
    private static readonly KnowledgeEngine Engine = new(Registries.ShippedPreview());
    private static readonly LearningContext En = new(LearningModeId.FreeWriting, "en");
    private static readonly LearningContext Hi = new(LearningModeId.FreeWriting, "hi");

    internal static RecognitionResult Char(string script, string id, string unicode, RecognitionOutcome o = RecognitionOutcome.Accepted, string? reason = null) =>
        new(o, new[] { new RecognitionCandidate(id, unicode, 0.9, new Dictionary<string, double>()) },
            o == RecognitionOutcome.Accepted ? new RecognizedCharacter(script, id, unicode) : null, null, 0.5, 0.1, 1, reason);

    internal static RecognitionResult Num(int value, string text, string script, RecognitionOutcome o = RecognitionOutcome.Accepted) =>
        new(o, Array.Empty<RecognitionCandidate>(), null, new RecognizedNumber(value, text, script, Array.Empty<string>()), 0.5, 0.1, 1);

    [Fact]
    public void LetterPlan_EveryStepRefersToTheSameIdentity()
    {
        var plan = Engine.Plan(Char("Latn", "latn.A", "A"), En);
        Assert.Equal(FeedbackKind.Success, plan.Kind);
        Assert.Equal("latn.A", plan.SymbolId);
        Assert.Equal("A", Assert.IsType<ShowGlyphStep>(plan.Steps[0]).Unicode);
        Assert.All(plan.Steps.OfType<SpeakStep>(), s => Assert.StartsWith("en.A.", s.Speech.SpeechId));
        var anim = Assert.Single(plan.Steps.OfType<AnimateStep>());
        Assert.Equal("Apple", anim.Parameters.Label);
        Assert.True(plan.IsDraftContent);
    }

    [Fact]
    public void LowercaseKeepsItsOwnIdentity() =>
        Assert.Equal("latn.a", Engine.Plan(Char("Latn", "latn.a", "a"), En).SymbolId);

    [Fact]
    public void ChoosingAnotherAssociation_KeepsTheIdentity()
    {
        var plan = Engine.Plan(Char("Latn", "latn.A", "A"), En with { PreferredAssociationId = "en.A.ant" });
        Assert.Equal("latn.A", plan.SymbolId);
        Assert.Contains(plan.Steps.OfType<SpeakStep>(), s => s.Speech.Text == "A for Ant");
    }

    [Fact]
    public void LetterNameAndSound_AreDistinctUtterances()
    {
        var speech = Engine.Plan(Char("Latn", "latn.A", "A"), En).Steps.OfType<SpeakStep>().Select(s => s.Speech.SpeechId).ToList();
        Assert.Contains("en.A.name", speech);
        Assert.Contains("en.A.sound", speech);
    }

    [Fact]
    public void Hindi_Letter_And_Combination()
    {
        var a = Engine.Plan(Char("Deva", "deva.a", "अ"), Hi);
        Assert.Contains(a.Steps.OfType<SpeakStep>(), s => s.Speech.Text == "अ से अनार।");
        var ki = Engine.Plan(Char("Deva", "deva.ka+i", "कि"), Hi);
        Assert.Equal("deva.ka+i", ki.SymbolId);
        Assert.Equal("कि", Assert.IsType<ShowGlyphStep>(ki.Steps[0]).Unicode);
        Assert.Contains(ki.Steps.OfType<SpeakStep>(), s => s.Speech.SpeechId == "hi.m.i.name");
    }

    [Fact]
    public void UncertainUnknownIncomplete_OnlyReviewedRetryPhrases()
    {
        foreach (var o in new[] { RecognitionOutcome.Uncertain, RecognitionOutcome.Unknown, RecognitionOutcome.Incomplete })
        {
            var plan = Engine.Plan(Char("Latn", "latn.B", "B", o), En);
            Assert.Equal(FeedbackKind.Retry, plan.Kind);
            Assert.Null(plan.SymbolId);
            Assert.DoesNotContain(plan.Steps, s => s is ShowGlyphStep or AnimateStep);
            Assert.All(plan.Steps.OfType<SpeakStep>(), s => Assert.Matches("^en\\.(not-sure|try-again)$", s.Speech.SpeechId));
        }
    }

    [Theory]
    [InlineData(5, "5", "Latn", "Five.")]
    [InlineData(15, "१५", "Deva", "पंद्रह।")]
    [InlineData(100, "100", "Latn", "One hundred.")]
    public void NumberPlan_CountsExactlyTheValue(int value, string text, string script, string name)
    {
        var plan = Engine.Plan(Num(value, text, script), En);
        Assert.Equal(value, plan.NumberValue);
        Assert.Equal(text, Assert.IsType<ShowGlyphStep>(plan.Steps[0]).Unicode);
        Assert.Contains(plan.Steps.OfType<SpeakStep>(), s => s.Speech.Text == name);
        var counting = plan.Steps.OfType<AnimateStep>().First(a => a.Animation.Kind == AnimationKind.Counting);
        Assert.Equal(value, counting.Parameters.Count);
    }

    [Fact]
    public void Zero_ExplainsInsteadOfCounting()
    {
        var plan = Engine.Plan(Num(0, "0", "Latn"), En);
        Assert.Contains(plan.Steps.OfType<SpeakStep>(), s => s.Speech.SpeechId == "num.en.zero.explain");
        Assert.All(plan.Steps.OfType<AnimateStep>(), a => Assert.Equal(0, a.Parameters.Count));
    }

    [Fact]
    public void OutOfRange_ExplainsTheRange_WithoutClipping()
    {
        var plan = Engine.Plan(Num(105, "105", "Latn", RecognitionOutcome.OutOfRange), En);
        Assert.Equal(FeedbackKind.Explanation, plan.Kind);
        Assert.Null(plan.NumberValue);
        Assert.Equal("105", Assert.IsType<ShowGlyphStep>(plan.Steps[0]).Unicode);
        Assert.Contains(plan.Steps.OfType<SpeakStep>(), s => s.Speech.SpeechId == "num.en.out-of-range");
    }
}
