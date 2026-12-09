using AirLearning.Education.Contracts;

namespace AirLearning.Education.Feedback;

/// <summary>
/// Plays feedback plans one at a time (T146, FR-068).
/// - A new plan or a replay cancels the running one and waits for it to stop, so two utterances never overlap.
/// - Steps run in order. A speech step completes only when the provider reports that playback ended.
/// - Speech goes to the first provider that can speak it: recorded audio first, then allowed TTS.
///   If none can, the step is skipped and reported, and the caption still shows.
/// - Events are raised on the caller's synchronization context (the UI thread on the TV).
/// </summary>
public sealed class FeedbackSequencer : IFeedbackSequencer
{
    private readonly IReadOnlyList<ISpeechProvider> _speech;
    private readonly IAnimationDirector _animation;
    private readonly Func<SpeechOptions> _options;
    private readonly object _lock = new();
    private CancellationTokenSource? _cts;
    private Task _running = Task.CompletedTask;

    public FeedbackSequencer(IReadOnlyList<ISpeechProvider> speechProviders, IAnimationDirector animation, Func<SpeechOptions>? options = null)
    {
        _speech = speechProviders;
        _animation = animation;
        _options = options ?? (() => new SpeechOptions());
    }

    public FeedbackPlan? Current { get; private set; }

    public event EventHandler<(FeedbackPlan Plan, FeedbackStep Step)>? StepStarted;
    public event EventHandler<(FeedbackPlan Plan, SpeechDefinition Speech)>? SpeechUnavailable;
    public event EventHandler<(FeedbackPlan Plan, int RenderedObjects)>? AnimationRendered;
    public event EventHandler<FeedbackPlan>? PlanCompleted;

    public Task PlayAsync(FeedbackPlan plan, CancellationToken ct)
    {
        Task previous;
        CancellationTokenSource cts;
        lock (_lock)
        {
            _cts?.Cancel();
            previous = _running;
            cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _cts = cts;
            Current = plan;
            _running = RunAfter(previous, plan, cts.Token);
            return _running;
        }
    }

    public Task ReplayAsync(CancellationToken ct) => Current is { } plan ? PlayAsync(plan, ct) : Task.CompletedTask;

    public void Stop()
    {
        lock (_lock) _cts?.Cancel();
    }

    private async Task RunAfter(Task previous, FeedbackPlan plan, CancellationToken ct)
    {
        try { await previous; } catch { /* the previous plan's cancellation is expected */ }
        ct.ThrowIfCancellationRequested();
        foreach (var step in plan.Steps)
        {
            ct.ThrowIfCancellationRequested();
            StepStarted?.Invoke(this, (plan, step));
            switch (step)
            {
                case SpeakStep s:
                    var provider = _speech.FirstOrDefault(p => p.CanSpeak(s.Speech));
                    if (provider is null) SpeechUnavailable?.Invoke(this, (plan, s.Speech));
                    else await provider.SpeakAsync(s.Speech, _options(), ct);
                    break;
                case AnimateStep a:
                    var rendered = await _animation.PlayAsync(a.Animation, a.Parameters, ct);
                    AnimationRendered?.Invoke(this, (plan, rendered));
                    break;
            }
        }
        PlanCompleted?.Invoke(this, plan);
    }
}
