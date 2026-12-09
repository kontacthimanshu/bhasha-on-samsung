using AirLearning.Core.Session;
using AirLearning.Education.Contracts;
using AirLearning.Education.Feedback;
using AirLearning.Education.Knowledge;
using AirLearning.Education.Modes;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Session;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Education.Session;

/// <summary>What the learner is writing in: a language's script, its recognizer profile and digit scripts.</summary>
public sealed record LanguageSetup(string LanguageId, ScriptDefinition Script, RecognitionProfile Profile, IReadOnlyList<ScriptDefinition> DigitScripts, RecognitionCoordinator Recognition);

public sealed record OrchestratorEvent(string Kind, string Detail);

/// <summary>
/// The single owner of the learning loop (T154). The pipeline is:
/// state machine → recognition coordinator → active learning mode → knowledge engine → feedback sequencer.
/// Stale results (after undo, clear, cancel or a context change) never reach feedback. Changing the
/// mode or language cancels the attempt and any running feedback.
/// Continuations resume on the caller's synchronization context (the NUI main loop on the TV). The
/// state machine and the UI are touched only there. Recognition itself runs on a worker thread.
/// </summary>
public sealed class SessionOrchestrator : IDisposable
{
    private readonly AirWritingStateMachine _machine;
    private readonly KnowledgeEngine _knowledge;
    private readonly IFeedbackSequencer _feedback;
    private readonly Func<string, LanguageSetup> _languages;
    private CancellationTokenSource _cts = new();

    public SessionOrchestrator(AirWritingStateMachine machine, KnowledgeEngine knowledge, IFeedbackSequencer feedback,
        Func<string, LanguageSetup> languages, ILearningMode mode, string languageId, bool reducedMotion = false)
    {
        _machine = machine;
        _knowledge = knowledge;
        _feedback = feedback;
        _languages = languages;
        Mode = mode;
        Language = languages(languageId);
        ReducedMotion = reducedMotion;
        _machine.Kind = mode.AttemptKind;
        _machine.RecognitionRequested += OnRecognitionRequested;
    }

    public ILearningMode Mode { get; private set; }
    public LanguageSetup Language { get; private set; }
    public bool ReducedMotion { get; set; }
    public string? PreferredAssociationId { get; set; }
    public RecognitionResult? LastResult { get; private set; }
    public FeedbackPlan? LastPlan { get; private set; }

    public event EventHandler<RecognitionResult>? Recognized;
    public event EventHandler<FeedbackPlan>? FeedbackStarted;
    public event EventHandler<OrchestratorEvent>? Diagnostic;

    /// <summary>Awaitable for tests: the in-flight recognition and feedback for the latest attempt.</summary>
    public Task Pending { get; private set; } = Task.CompletedTask;

    private void OnRecognitionRequested(object? sender, AttemptSnapshot attempt) => Pending = HandleAsync(attempt, _cts.Token);

    private async Task HandleAsync(AttemptSnapshot attempt, CancellationToken ct)
    {
        var lang = Language;
        var mode = Mode;
        RecognitionResult? result;
        try
        {
            result = await lang.Recognition.RecognizeAsync(attempt, lang.Script, lang.Profile, lang.DigitScripts, ct);
        }
        catch (OperationCanceledException) { return; }
        if (result is null || ct.IsCancellationRequested || attempt.Generation != _machine.Generation)
        {
            Diagnostic?.Invoke(this, new OrchestratorEvent("stale-result-dropped", $"generation {attempt.Generation}"));
            return;
        }
        LastResult = result;
        Recognized?.Invoke(this, result);
        var feedbackWillPlay = _machine.RecognitionCompleted(result.AttemptGeneration, result.Outcome == RecognitionOutcome.Accepted);
        var plan = mode.OnResult(result, _knowledge, new LearningContext(mode.Id, lang.LanguageId, ReducedMotion, PreferredAssociationId));
        LastPlan = plan;
        Diagnostic?.Invoke(this, new OrchestratorEvent("recognized", $"{result.Outcome} {result.Character?.SymbolId ?? result.Number?.Text} → {plan.Kind}"));
        FeedbackStarted?.Invoke(this, plan);
        try { await _feedback.PlayAsync(plan, ct); }
        catch (OperationCanceledException) { return; }
        if (feedbackWillPlay) _machine.FeedbackFinished(result.AttemptGeneration);
    }

    public Task ReplayAsync() => _feedback.ReplayAsync(_cts.Token);

    public void ChangeMode(ILearningMode mode)
    {
        CancelAll();
        Mode = mode;
        _machine.Kind = mode.AttemptKind;
        _machine.ContextChanged(ContextChange.Mode);
    }

    public void ChangeLanguage(string languageId)
    {
        CancelAll();
        Language = _languages(languageId);
        _machine.ContextChanged(ContextChange.Language);
    }

    private void CancelAll()
    {
        _cts.Cancel();
        _cts.Dispose();
        _cts = new CancellationTokenSource();
    }

    public void Dispose()
    {
        _machine.RecognitionRequested -= OnRecognitionRequested;
        _cts.Cancel();
        _cts.Dispose();
    }
}
