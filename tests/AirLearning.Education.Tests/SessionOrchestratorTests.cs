using AirLearning.Core.Primitives;
using AirLearning.Core.Session;
using AirLearning.Education.Contracts;
using AirLearning.Education.Feedback;
using AirLearning.Education.Knowledge;
using AirLearning.Education.Modes;
using AirLearning.Education.Session;
using AirLearning.Education.Tests.Fakes;
using AirLearning.Languages.English;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Numbers;
using AirLearning.Recognition.Session;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Education.Tests;

/// <summary>TEST-ONLY recognizer that returns a scripted symbol after an optional delay.</summary>
internal sealed class ScriptedRecognizer : IRecognizer
{
    public string SymbolId { get; set; } = "latn.B";
    public TimeSpan Delay { get; set; }
    public int Calls;
    public string RecognizerId => "scripted";
    public RecognitionResult Recognize(RecognitionInput input, RecognitionProfile profile)
    {
        Interlocked.Increment(ref Calls);
        if (Delay > TimeSpan.Zero) Thread.Sleep(Delay);
        var sym = input.Script.Find(SymbolId)!;
        return new RecognitionResult(RecognitionOutcome.Accepted, new[] { new RecognitionCandidate(sym.SymbolId, sym.Unicode, 0.9, new Dictionary<string, double>()) },
            new RecognizedCharacter(input.Script.ScriptId, sym.SymbolId, sym.Unicode), null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration);
    }
}

/// <summary>TEST-ONLY targeted mode: it sees the result only after recognition and compares it to its target.</summary>
internal sealed class TargetMode : ILearningMode
{
    public LearningModeId Id => LearningModeId.Guided;
    public AttemptKind AttemptKind => AttemptKind.Character;
    public string? TargetSymbolId => "latn.A";
    public int? TargetValue => null;
    public RecognitionResult? Seen;
    public FeedbackPlan OnResult(RecognitionResult result, KnowledgeEngine knowledge, LearningContext context)
    {
        Seen = result;
        return knowledge.Plan(result, context);
    }
}

public class SessionOrchestratorTests
{
    private long _t;
    private readonly AirWritingStateMachine _machine = new();
    private readonly ScriptedRecognizer _recognizer = new();
    private readonly FakeSpeechProvider _speech = new();
    private readonly SessionOrchestrator _orchestrator;
    private readonly FeedbackSequencer _sequencer;

    public SessionOrchestratorTests()
    {
        var en = new EnglishScriptPack();
        var rasterizer = new CharacterRasterizer();
        var coordinator = new RecognitionCoordinator(_recognizer, rasterizer, new StrokeReconstructor(), () => _machine.Generation, new NumberAssembler(rasterizer));
        _sequencer = new FeedbackSequencer(new[] { _speech }, new SceneAnimationDirector(new RecordingSceneRenderer()));
        _orchestrator = new SessionOrchestrator(_machine, new KnowledgeEngine(Registries.ShippedPreview()), _sequencer,
            _ => new LanguageSetup("en", en.Definition, EnglishScriptPack.Profile, new[] { DigitScripts.Latn }, coordinator), new FreeWritingMode(), "en");
        _machine.Start(authorized: true);
        _machine.CameraStarted();
        _machine.LearnerSelected();
        _machine.RegionConfirmed();
    }

    private void Write()
    {
        foreach (var (x, y, pen) in new[] { (0.3, 0.3, PenInput.Down), (0.4, 0.5, PenInput.Down), (0.5, 0.7, PenInput.Down), (0.5, 0.7, PenInput.Up) })
        {
            _t += 33_000;
            _machine.Observe(new FingertipInput(new MonotonicTimestamp(_t), new Point2(x, y), 0.9, pen, LearnerInput.Locked, _t));
        }
        _machine.Done(new MonotonicTimestamp(_t));
    }

    [Fact]
    public async Task Completion_Recognition_Knowledge_Feedback()
    {
        FeedbackPlan? started = null;
        _orchestrator.FeedbackStarted += (_, p) => started = p;
        Write();
        await _orchestrator.Pending;
        Assert.Equal("latn.B", started!.SymbolId);
        Assert.Contains("en.B.name", _speech.Finished);
        Assert.Equal(WritingState.WaitingForNextInteraction, _machine.State);
    }

    [Fact]
    public async Task StaleResult_NeverReachesFeedback()
    {
        _recognizer.Delay = TimeSpan.FromMilliseconds(150);
        var plans = 0;
        _orchestrator.FeedbackStarted += (_, _) => plans++;
        Write();
        _machine.Clear();
        await _orchestrator.Pending;
        Assert.Equal(0, plans);
        Assert.Empty(_speech.Started);
    }

    [Fact]
    public async Task ModeChange_DuringFeedback_CancelsCleanly()
    {
        _speech.Duration = TimeSpan.FromMilliseconds(80);
        Write();
        await Task.Delay(120);
        _orchestrator.ChangeMode(new FreeWritingMode(AttemptKind.Number));
        await _orchestrator.Pending;
        Assert.True(_speech.Finished.Count < 4);
        Assert.Equal(AttemptKind.Number, _machine.Kind);
        Assert.Equal(1, _speech.MaxConcurrent);
    }

    [Fact]
    public async Task TargetedMode_SeesTheRecognizedResult_NotItsTarget()
    {
        var mode = new TargetMode();
        _orchestrator.ChangeMode(mode);
        Write();
        await _orchestrator.Pending;
        Assert.Equal("latn.B", mode.Seen!.Character!.SymbolId);
        Assert.Equal("latn.B", _orchestrator.LastPlan!.SymbolId);
    }
}
