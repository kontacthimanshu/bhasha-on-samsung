using AirLearning.Core.Session;
using AirLearning.Education.Contracts;
using AirLearning.Education.Knowledge;
using AirLearning.Education.Modes;
using AirLearning.Recognition.Contracts;
using AirLearning.Writing.StateMachine;
using static AirLearning.Education.Tests.KnowledgeEngineTests;

namespace AirLearning.Education.Tests;

public class LearningModeTests
{
    private static readonly AirLearning.Education.Content.ContentPackageRegistry Registry = Registries.ShippedPreview();
    private static readonly KnowledgeEngine Engine = new(Registry);
    private static readonly ExerciseCatalog Catalog = new(Registry);
    private static readonly LearningModeFactory Factory = new(Catalog);
    private static readonly LearningContext En = new(LearningModeId.Guided, "en");

    [Fact]
    public void Guided_ComparesOnlyAfterRecognition_AndFeedbackIsAboutWhatWasWritten()
    {
        var guided = (GuidedMode)Factory.Create(LearningModeId.Guided, "en");
        Assert.Equal("latn.A", guided.TargetSymbolId);
        var plan = guided.OnResult(Char("Latn", "latn.B", "B"), Engine, En);
        Assert.Equal("latn.B", plan.SymbolId); // never "A" because A was the target
        Assert.False(guided.LastMatched);
        Assert.Equal("latn.A", guided.TargetSymbolId);
        Assert.Contains(plan.Steps.OfType<SpeakStep>(), s => s.Speech.SpeechId == "en.almost");

        var ok = guided.OnResult(Char("Latn", "latn.A", "A"), Engine, En);
        Assert.True(guided.LastMatched);
        Assert.Contains(ok.Steps.OfType<SpeakStep>(), s => s.Speech.SpeechId == "en.well-done");
        Assert.NotEqual("latn.A", guided.TargetSymbolId); // moved on
    }

    [Fact]
    public void Guided_UncertainResult_GetsOnlyRetry_NoTargetAnnouncement()
    {
        var guided = Factory.Create(LearningModeId.Guided, "en");
        var plan = guided.OnResult(Char("Latn", "latn.A", "A", RecognitionOutcome.Uncertain), Engine, En);
        Assert.Equal(FeedbackKind.Retry, plan.Kind);
        Assert.DoesNotContain(plan.Steps, s => s is ShowGlyphStep);
    }

    [Fact]
    public void Tracing_OutlineIsSeparate_AndNeverEntersTheChildsStrokes()
    {
        var tracing = (TracingMode)Factory.Create(LearningModeId.Tracing, "en");
        var machine = new AirWritingStateMachine();
        machine.Start(true); machine.CameraStarted(); machine.LearnerSelected(); machine.RegionConfirmed();
        var outline = tracing.Outline!;
        Assert.Equal("A", outline.Text);
        Assert.True(outline.IsDemonstration);
        Assert.Empty(machine.Strokes); // showing an outline adds nothing to recognition input
        Assert.Equal(WritingState.WaitingForPen, machine.State);
    }

    [Fact]
    public void AlphabetAndNumberInventories_FollowTheLanguage()
    {
        var enLetters = Catalog.Letters("en");
        Assert.Equal(52, enLetters.Count);
        Assert.All(enLetters, e => Assert.StartsWith("latn.", e.SymbolId));
        var hiLetters = Catalog.Letters("hi");
        Assert.All(hiLetters, e => Assert.StartsWith("deva.", e.SymbolId));
        Assert.DoesNotContain(hiLetters, e => e.SymbolId!.Contains(".m."));
        Assert.Equal("अ", hiLetters[0].Text);

        var hiNumbers = (NumberMode)Factory.Create(LearningModeId.Number, "hi");
        Assert.Equal(AttemptKind.Number, hiNumbers.AttemptKind);
        Assert.Equal(101, hiNumbers.Exercises.Count);
        Assert.Equal("०", hiNumbers.Current!.Text);
        Assert.Equal("Latn", Catalog.Numbers("en")[0].ScriptId);
        Assert.Equal(100, Catalog.Numbers("en")[^1].Value);
    }

    [Fact]
    public void NumberMode_MatchesOnValue()
    {
        var mode = (NumberMode)Factory.Create(LearningModeId.Number, "en");
        var plan = mode.OnResult(Num(0, "0", "Latn"), Engine, En with { Mode = LearningModeId.Number });
        Assert.True(mode.LastMatched);
        Assert.Equal(1, mode.TargetValue);
        Assert.Equal(0, plan.NumberValue);
    }

    [Fact]
    public void ParentAssisted_ChoosingAnExercise_CreatesNoStrokes()
    {
        var mode = (ParentAssistedMode)Factory.Create(LearningModeId.ParentAssisted, "en");
        var machine = new AirWritingStateMachine();
        machine.Start(true); machine.CameraStarted(); machine.LearnerSelected(); machine.RegionConfirmed();
        var generation = machine.Generation;
        var target = mode.Exercises.First(e => e.SymbolId == "latn.D");
        mode.Choose(target);
        Assert.Equal("latn.D", mode.TargetSymbolId);
        Assert.Empty(machine.Strokes);
        Assert.Equal(generation, machine.Generation);
    }

    [Fact]
    public void Factory_CreatesAllSixModes()
    {
        foreach (var id in Enum.GetValues<LearningModeId>())
            Assert.Equal(id, Factory.Create(id, "en").Id);
    }
}
