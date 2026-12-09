using AirLearning.Core.Privacy;

namespace AirLearning.Core.Session;

/// <summary>What the always-visible camera indicator shows (icon + text, never colour only).</summary>
public readonly record struct CameraIndicatorState(bool IsOn, string Label);

public enum SessionState { Idle, Active, Paused, Terminated }

/// <summary>
/// Session-level state (data-model.md → LearningSession, T053). It owns the camera lifecycle:
/// no capture before the parent authorizes it, hiding the preview never stops capture, and
/// stopping capture releases the capture handle (frames and buffers) immediately (FR-019/083/086).
/// </summary>
[DataLifetime(DataLifetime.Session)]
public sealed class LearningSession : ICameraAuthorization
{
    private IAsyncDisposable? _capture;
    private readonly object _gate = new();

    public Guid SessionId { get; } = Guid.NewGuid();
    public bool CameraAuthorized { get; private set; }
    public bool CaptureActive { get; private set; }
    public bool PreviewVisible { get; private set; } = true;
    public SessionState State { get; private set; } = SessionState.Idle;
    public LearningModeId Mode { get; private set; } = LearningModeId.FreeWriting;
    public string LanguageId { get; private set; } = "en";
    public DateTimeOffset? StartedAt { get; private set; }

    bool ICameraAuthorization.IsAuthorized => CameraAuthorized;

    public CameraIndicatorState CameraIndicator => CaptureActive
        ? new CameraIndicatorState(true, PreviewVisible ? "Camera on" : "Camera on (preview hidden)")
        : new CameraIndicatorState(false, "Camera off");

    public event EventHandler? StateChanged;

    // ---------------------------------------------------------------- duration limit (T189, FR-083)
    private TimeSpan _activeElapsed;
    private DateTimeOffset? _activeSince;
    private bool _durationRaised;

    /// <summary>The parent's session-length limit (null = none). Only ACTIVE time counts, not paused time.</summary>
    public TimeSpan? DurationLimit { get; set; }

    /// <summary>Raised once when the limit is reached. The session pauses; the camera stays as it is (FR-086).</summary>
    public event EventHandler? DurationReached;

    public TimeSpan ActiveTime(DateTimeOffset now) => _activeElapsed + (_activeSince is { } since ? now - since : TimeSpan.Zero);

    /// <summary>Call periodically (e.g. once a second) with the current time.</summary>
    public void CheckDuration(DateTimeOffset now)
    {
        if (_durationRaised || DurationLimit is not { } limit || State != SessionState.Active) return;
        if (ActiveTime(now) < limit) return;
        _durationRaised = true;
        Pause(now);
        DurationReached?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The parent grants more time after a break.</summary>
    public void ExtendDuration(TimeSpan extra)
    {
        if (DurationLimit is { } l) DurationLimit = l + extra;
        _durationRaised = false;
    }

    public void Authorize()
    {
        CameraAuthorized = true;
        Raise();
    }

    public async Task RevokeAuthorizationAsync()
    {
        CameraAuthorized = false;
        await StopCaptureAsync().ConfigureAwait(false);
    }

    /// <summary>Registers the running capture. Throws unless the parent authorized the camera.</summary>
    public void MarkCaptureStarted(IAsyncDisposable capture)
    {
        if (capture is null) throw new ArgumentNullException(nameof(capture));
        lock (_gate)
        {
            if (!CameraAuthorized) throw new InvalidOperationException("Camera capture requires parent authorization (FR-086).");
            if (State == SessionState.Terminated) throw new InvalidOperationException("The session has ended.");
            _capture = capture;
            CaptureActive = true;
            if (State == SessionState.Idle) { State = SessionState.Active; StartedAt = DateTimeOffset.UtcNow; _activeSince = StartedAt; }
        }
        Raise();
    }

    /// <summary>Stops capture immediately and releases its resources.</summary>
    public async Task StopCaptureAsync()
    {
        IAsyncDisposable? capture;
        lock (_gate)
        {
            capture = _capture;
            _capture = null;
            CaptureActive = false;
        }
        if (capture is not null) await capture.DisposeAsync().ConfigureAwait(false);
        Raise();
    }

    public void HidePreview() { PreviewVisible = false; Raise(); }
    public void ShowPreview() { PreviewVisible = true; Raise(); }

    public void SetMode(LearningModeId mode) { Mode = mode; Raise(); }
    public void SetLanguage(string languageId) { LanguageId = languageId; Raise(); }

    /// <summary>Pause keeps the camera state unchanged; it only suspends interaction (distinct from camera stop).</summary>
    public void Pause() => Pause(DateTimeOffset.UtcNow);
    public void Resume() => Resume(DateTimeOffset.UtcNow);

    public void Pause(DateTimeOffset now)
    {
        if (State != SessionState.Active) return;
        if (_activeSince is { } since) _activeElapsed += now - since;
        _activeSince = null;
        State = SessionState.Paused;
        Raise();
    }

    public void Resume(DateTimeOffset now)
    {
        if (State != SessionState.Paused) return;
        _activeSince = now;
        State = SessionState.Active;
        Raise();
    }

    public async Task TerminateAsync()
    {
        if (_activeSince is { } since) _activeElapsed += DateTimeOffset.UtcNow - since;
        _activeSince = null;
        await StopCaptureAsync().ConfigureAwait(false);
        State = SessionState.Terminated;
        Raise();
    }

    private void Raise() => StateChanged?.Invoke(this, EventArgs.Empty);
}
