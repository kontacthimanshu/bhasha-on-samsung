using AirLearning.Core.Primitives;
using AirLearning.Writing.Model;

namespace AirLearning.Writing.StateMachine;

/// <summary>States of data-model.md §7.</summary>
public enum WritingState
{
    Uninitialized, CameraInitializing, CameraReady, WaitingForLearner, LearnerCalibration, WaitingForPen,
    TrackingFingertip, StrokeInProgress, StrokeCompleted, StrokeSuspended, WaitingForAdditionalStrokes,
    CompletionEvaluation, CharacterRecognition, NumberRecognition, RecognitionSuccessful, RecognitionUncertain,
    EducationalFeedback, WaitingForNextInteraction, Paused, RecoverableError, SessionTerminated,
}

public enum PenInput { Unknown, Up, Down }

/// <summary>Whether the learner's hand is usable this frame (from ActiveLearnerTracker).</summary>
public enum LearnerInput { Locked, Lost, Ambiguous, None }

/// <summary>One processed frame for the state machine: the fingertip in WritingCanvas space (or null).</summary>
public readonly record struct FingertipInput(
    MonotonicTimestamp Timestamp,
    Point2? CanvasPosition,
    double Confidence,
    PenInput Pen,
    LearnerInput Learner,
    long FrameSequence);

public enum ContextChange { Mode, Language, Camera, Learner, WritingRegion }

public enum AttemptKind { Character, Number }

public sealed record WritingTimings(TimeSpan CharacterCompletion, TimeSpan NumberCompletion, TimeSpan SuspendTimeout)
{
    public static WritingTimings Default { get; } = new(TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(1500), TimeSpan.FromSeconds(1));
}

/// <summary>Decides at completion time whether the attempt is still incomplete (e.g. a Devanagari headline missing).</summary>
public interface ICompletionPolicy
{
    bool IsIncomplete(IReadOnlyList<IReadOnlyList<TrajectoryPoint>> strokes, AttemptKind kind);
}

public sealed class NeverIncomplete : ICompletionPolicy
{
    public static readonly NeverIncomplete Instance = new();
    public bool IsIncomplete(IReadOnlyList<IReadOnlyList<TrajectoryPoint>> strokes, AttemptKind kind) => false;
}

/// <summary>A finished attempt handed to recognition. The generation lets stale results be discarded.</summary>
public sealed record AttemptSnapshot(int Generation, AttemptKind Kind, IReadOnlyList<IReadOnlyList<TrajectoryPoint>> RawStrokes);

/// <summary>
/// The air-writing state machine (T079, data-model.md §7). It only orchestrates: raw points are kept
/// per stroke with explicit discontinuities (never bridged), recognition is requested only from
/// CompletionEvaluation, and undo/clear/cancel/context changes bump <see cref="Generation"/> so any
/// in-flight result for an older attempt is ignored (FR-033).
/// </summary>
public sealed class AirWritingStateMachine
{
    private readonly List<List<TrajectoryPoint>> _strokes = new();
    private readonly ICompletionPolicy _completion;
    private WritingState _resumeState = WritingState.WaitingForPen;
    private MonotonicTimestamp _lastPenUp;
    private MonotonicTimestamp _suspendedAt;
    private bool _learnerSelected;
    private bool _regionCalibrated;

    public AirWritingStateMachine(WritingTimings? timings = null, ICompletionPolicy? completion = null)
    {
        Timings = timings ?? WritingTimings.Default;
        _completion = completion ?? NeverIncomplete.Instance;
    }

    public WritingTimings Timings { get; set; }
    public WritingState State { get; private set; } = WritingState.Uninitialized;
    public int Generation { get; private set; }
    public AttemptKind Kind { get; set; } = AttemptKind.Character;
    public IReadOnlyList<IReadOnlyList<TrajectoryPoint>> Strokes => _strokes;
    public bool HasStrokes => _strokes.Count > 0;

    public event EventHandler<WritingState>? StateChanged;
    public event EventHandler<int>? StrokeStarted;
    /// <summary>(strokeIndex, point) — point.DiscontinuityBefore marks a new segment that must not be joined.</summary>
    public event EventHandler<(int Stroke, TrajectoryPoint Point)>? PointAppended;
    public event EventHandler<int>? StrokeFinished;
    public event EventHandler<int>? StrokeRemoved;
    public event EventHandler<int>? AttemptCleared;
    public event EventHandler<AttemptSnapshot>? RecognitionRequested;
    /// <summary>Raised on SessionTerminated and camera stop: transient data has been released.</summary>
    public event EventHandler? ResourcesReleased;

    private static bool IsActive(WritingState s) => s is not (WritingState.Uninitialized or WritingState.SessionTerminated);

    private void Go(WritingState s)
    {
        if (State == s) return;
        State = s;
        StateChanged?.Invoke(this, s);
    }

    // ------------------------------------------------------------------ camera & learner lifecycle
    public void Start(bool authorized)
    {
        if (State != WritingState.Uninitialized && State != WritingState.SessionTerminated) return;
        if (!authorized) throw new InvalidOperationException("Camera capture requires parent authorization.");
        Go(WritingState.CameraInitializing);
    }

    public void CameraStarted()
    {
        if (State is not (WritingState.CameraInitializing or WritingState.RecoverableError)) return;
        Go(WritingState.CameraReady);
        Go(_learnerSelected ? (_regionCalibrated ? WritingState.WaitingForPen : WritingState.LearnerCalibration) : WritingState.WaitingForLearner);
    }

    public void CameraFailed()
    {
        if (State == WritingState.CameraInitializing) Go(WritingState.RecoverableError);
    }

    public void LearnerSelected()
    {
        _learnerSelected = true;
        if (State == WritingState.WaitingForLearner) Go(WritingState.LearnerCalibration);
    }

    public void RegionConfirmed()
    {
        _regionCalibrated = true;
        if (State == WritingState.LearnerCalibration) Go(WritingState.WaitingForPen);
    }

    /// <summary>Camera lost or companion authentication lost.</summary>
    public void CameraLost()
    {
        if (!IsActive(State)) return;
        CancelAttemptData();
        Go(WritingState.RecoverableError);
    }

    public void Recovered() => CameraStarted();

    public void Terminate()
    {
        _strokes.Clear();
        Generation++;
        Go(WritingState.SessionTerminated);
        ResourcesReleased?.Invoke(this, EventArgs.Empty);
    }

    // ------------------------------------------------------------------ frames
    public void Observe(FingertipInput input)
    {
        var tracked = input.CanvasPosition is not null && input.Learner == LearnerInput.Locked;
        switch (State)
        {
            case WritingState.WaitingForPen:
                if (tracked) Go(WritingState.TrackingFingertip);
                if (tracked && input.Pen == PenInput.Down) BeginStroke(input);
                break;

            case WritingState.TrackingFingertip:
                if (!tracked) { Go(WritingState.WaitingForPen); break; }
                if (input.Pen == PenInput.Down) BeginStroke(input);
                break;

            case WritingState.StrokeInProgress:
                if (!tracked)
                {
                    _suspendedAt = input.Timestamp;
                    Go(WritingState.StrokeSuspended);
                }
                else if (input.Pen == PenInput.Up) EndStroke(input.Timestamp);
                else Append(input, discontinuity: false);
                break;

            case WritingState.StrokeSuspended:
                if (tracked && input.Pen == PenInput.Down)
                {
                    Append(input, discontinuity: true); // new segment, never bridged
                    Go(WritingState.StrokeInProgress);
                }
                else if (tracked && input.Pen == PenInput.Up) EndStroke(input.Timestamp);
                else Tick(input.Timestamp);
                break;

            case WritingState.WaitingForAdditionalStrokes:
                if (tracked && input.Pen == PenInput.Down) BeginStroke(input);
                else Tick(input.Timestamp);
                break;

            case WritingState.WaitingForNextInteraction:
                if (tracked && input.Pen == PenInput.Down)
                {
                    CancelAttemptData(); // new attempt; any late feedback for the old one is stale
                    BeginStroke(input);
                }
                break;
        }
    }

    /// <summary>Advances timeouts (call regularly, e.g. every frame or UI tick).</summary>
    public void Tick(MonotonicTimestamp now)
    {
        if (State == WritingState.StrokeSuspended && now - _suspendedAt >= Timings.SuspendTimeout)
            EndStroke(now);
        else if (State == WritingState.WaitingForAdditionalStrokes && _strokes.Count > 0 &&
                 now - _lastPenUp >= (Kind == AttemptKind.Number ? Timings.NumberCompletion : Timings.CharacterCompletion))
            EvaluateCompletion(now);
    }

    private void BeginStroke(FingertipInput input)
    {
        _strokes.Add(new List<TrajectoryPoint>());
        StrokeStarted?.Invoke(this, _strokes.Count - 1);
        Go(WritingState.StrokeInProgress);
        Append(input, discontinuity: false);
    }

    private void Append(FingertipInput input, bool discontinuity)
    {
        var stroke = _strokes[_strokes.Count - 1];
        var p = new TrajectoryPoint(input.CanvasPosition!.Value, input.Timestamp, input.Confidence,
            discontinuity && stroke.Count > 0, PointProvenance.Raw, input.FrameSequence);
        stroke.Add(p);
        PointAppended?.Invoke(this, (_strokes.Count - 1, p));
    }

    private void EndStroke(MonotonicTimestamp t)
    {
        var index = _strokes.Count - 1;
        if (index >= 0 && _strokes[index].Count == 0) _strokes.RemoveAt(index);
        else if (index >= 0) StrokeFinished?.Invoke(this, index);
        _lastPenUp = t;
        Go(WritingState.StrokeCompleted);
        Go(_strokes.Count > 0 ? WritingState.WaitingForAdditionalStrokes : WritingState.WaitingForPen);
    }

    // ------------------------------------------------------------------ completion & recognition
    /// <summary>Remote Play/Pause or the on-screen Done button.</summary>
    public void Done(MonotonicTimestamp now)
    {
        if (State == WritingState.StrokeInProgress || State == WritingState.StrokeSuspended) EndStroke(now);
        if (State == WritingState.WaitingForAdditionalStrokes && _strokes.Count > 0) EvaluateCompletion(now);
    }

    private void EvaluateCompletion(MonotonicTimestamp now)
    {
        Go(WritingState.CompletionEvaluation);
        var snapshot = _strokes.Select(s => (IReadOnlyList<TrajectoryPoint>)s.ToList()).ToList();
        if (_completion.IsIncomplete(snapshot, Kind))
        {
            _lastPenUp = now;
            Go(WritingState.WaitingForAdditionalStrokes);
            return;
        }
        Go(Kind == AttemptKind.Number ? WritingState.NumberRecognition : WritingState.CharacterRecognition);
        RecognitionRequested?.Invoke(this, new AttemptSnapshot(Generation, Kind, snapshot));
    }

    /// <summary>Delivers a recognition outcome. Results from an older generation are ignored (stale).</summary>
    public bool RecognitionCompleted(int generation, bool accepted)
    {
        if (generation != Generation) return false;
        if (State is not (WritingState.CharacterRecognition or WritingState.NumberRecognition)) return false;
        if (accepted)
        {
            Go(WritingState.RecognitionSuccessful);
            Go(WritingState.EducationalFeedback);
        }
        else
        {
            Go(WritingState.RecognitionUncertain);
            Go(WritingState.WaitingForNextInteraction);
        }
        return true;
    }

    public void FeedbackFinished(int generation)
    {
        if (generation == Generation && State == WritingState.EducationalFeedback) Go(WritingState.WaitingForNextInteraction);
    }

    // ------------------------------------------------------------------ undo / clear / cancel / context
    private bool InAttemptScope => State is WritingState.TrackingFingertip or WritingState.StrokeInProgress or WritingState.StrokeSuspended
        or WritingState.WaitingForAdditionalStrokes or WritingState.CompletionEvaluation or WritingState.CharacterRecognition
        or WritingState.NumberRecognition or WritingState.RecognitionSuccessful or WritingState.RecognitionUncertain
        or WritingState.EducationalFeedback or WritingState.WaitingForNextInteraction or WritingState.WaitingForPen;

    public void Undo(MonotonicTimestamp now)
    {
        if (!InAttemptScope || _strokes.Count == 0) return;
        var index = _strokes.Count - 1;
        _strokes.RemoveAt(index);
        Generation++;
        StrokeRemoved?.Invoke(this, index);
        _lastPenUp = now;
        Go(_strokes.Count > 0 ? WritingState.WaitingForAdditionalStrokes : WritingState.WaitingForPen);
    }

    public void Clear()
    {
        if (!InAttemptScope) return;
        CancelAttemptData();
        Go(WritingState.WaitingForPen);
    }

    public void Cancel() => Clear();

    public void ContextChanged(ContextChange change)
    {
        if (!IsActive(State)) return;
        CancelAttemptData();
        if (change == ContextChange.Learner)
        {
            _learnerSelected = false;
            _regionCalibrated = false;
            if (State != WritingState.Paused && State != WritingState.RecoverableError && State != WritingState.CameraInitializing)
                Go(WritingState.WaitingForLearner);
        }
        else if (InAttemptScope) Go(WritingState.WaitingForPen);
    }

    private void CancelAttemptData()
    {
        _strokes.Clear();
        Generation++;
        AttemptCleared?.Invoke(this, Generation);
    }

    // ------------------------------------------------------------------ pause
    public void Pause(MonotonicTimestamp now)
    {
        if (!IsActive(State) || State == WritingState.Paused) return;
        if (State is WritingState.StrokeInProgress or WritingState.StrokeSuspended) EndStroke(now);
        _resumeState = State switch
        {
            WritingState.TrackingFingertip => WritingState.WaitingForPen,
            WritingState.CompletionEvaluation => WritingState.WaitingForAdditionalStrokes,
            WritingState.RecognitionSuccessful => WritingState.EducationalFeedback,
            WritingState.RecognitionUncertain => WritingState.WaitingForNextInteraction,
            var s => s,
        };
        Go(WritingState.Paused);
    }

    public void Resume(MonotonicTimestamp now)
    {
        if (State != WritingState.Paused) return;
        _lastPenUp = now; // completion timers restart after a pause
        Go(_resumeState);
    }
}
