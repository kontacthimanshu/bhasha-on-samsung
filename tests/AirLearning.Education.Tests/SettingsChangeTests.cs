using AirLearning.Core.Primitives;
using AirLearning.Core.Session;
using AirLearning.Education.Feedback;
using AirLearning.Education.Knowledge;
using AirLearning.Education.Modes;
using AirLearning.Education.Session;
using AirLearning.Education.Tests.Fakes;
using AirLearning.Languages.English;
using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Numbers;
using AirLearning.Recognition.Session;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Education.Tests;

/// <summary>T182: a settings change mid-attempt cancels it (generation++); the new setting applies to the next attempt.</summary>
public class SettingsChangeTests
{
    private long _t;
    private readonly AirWritingStateMachine _machine = new();
    private readonly SessionOrchestrator _orchestrator;
    private readonly ScriptedRecognizer _recognizer = new();
    private readonly List<string> _languagesUsed = new();

    public SettingsChangeTests()
    {
        var en = new EnglishScriptPack();
        var hi = new DevanagariScriptPack();
        var rasterizer = new CharacterRasterizer();
        LanguageSetup Lang(string id)
        {
            _languagesUsed.Add(id);
            var coordinator = new RecognitionCoordinator(_recognizer, rasterizer, new StrokeReconstructor(), () => _machine.Generation, new NumberAssembler(rasterizer));
            return id == "hi"
                ? new LanguageSetup("hi", hi.Definition, DevanagariScriptPack.Profile, new[] { DigitScripts.Deva }, coordinator)
                : new LanguageSetup("en", en.Definition, EnglishScriptPack.Profile, new[] { DigitScripts.Latn }, coordinator);
        }
        _orchestrator = new SessionOrchestrator(_machine, new KnowledgeEngine(Registries.ShippedPreview()),
            new FeedbackSequencer(new[] { new FakeSpeechProvider() }, new SceneAnimationDirector(new RecordingSceneRenderer())), Lang, new FreeWritingMode(), "en");
        _machine.Start(true); _machine.CameraStarted(); _machine.LearnerSelected(); _machine.RegionConfirmed();
    }

    private void StartStroke()
    {
        foreach (var (x, y) in new[] { (0.3, 0.3), (0.4, 0.5) })
        {
            _t += 33_000;
            _machine.Observe(new FingertipInput(new MonotonicTimestamp(_t), new Point2(x, y), 0.9, PenInput.Down, LearnerInput.Locked, _t));
        }
        Assert.NotEmpty(_machine.Strokes);
    }

    public static IEnumerable<object[]> Changes() => new[]
    {
        new object[] { "language" }, new object[] { "mode" }, new object[] { "camera" }, new object[] { "learner" }, new object[] { "region" },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void MidAttemptChange_CancelsTheAttempt(string change)
    {
        StartStroke();
        var generation = _machine.Generation;
        switch (change)
        {
            case "language": _orchestrator.ChangeLanguage("hi"); break;
            case "mode": _orchestrator.ChangeMode(new FreeWritingMode(AttemptKind.Number)); break;
            case "camera": _machine.ContextChanged(ContextChange.Camera); break;
            case "learner": _machine.ContextChanged(ContextChange.Learner); break;
            case "region": _machine.ContextChanged(ContextChange.WritingRegion); break;
        }
        Assert.True(_machine.Generation > generation);
        Assert.Empty(_machine.Strokes);
    }

    [Fact]
    public async Task NewLanguageAndMode_ApplyToTheNextAttempt()
    {
        StartStroke();
        _orchestrator.ChangeLanguage("hi");
        _orchestrator.ChangeMode(new FreeWritingMode(AttemptKind.Character));
        _recognizer.SymbolId = "deva.ka";
        StartStroke();
        _t += 33_000;
        _machine.Observe(new FingertipInput(new MonotonicTimestamp(_t), new Point2(0.4, 0.5), 0.9, PenInput.Up, LearnerInput.Locked, _t));
        _machine.Done(new MonotonicTimestamp(_t));
        await _orchestrator.Pending;
        Assert.Equal("hi", _orchestrator.Language.LanguageId);
        Assert.Equal("deva.ka", _orchestrator.LastPlan!.SymbolId);
        Assert.Equal("क", _orchestrator.LastResult!.Character!.Unicode);
    }
}
