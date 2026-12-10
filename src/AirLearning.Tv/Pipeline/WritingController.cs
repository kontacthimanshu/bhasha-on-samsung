using AirLearning.Core.Coordinates;
using AirLearning.Core.Diagnostics;
using AirLearning.Core.Filtering;
using AirLearning.Core.Primitives;
using AirLearning.Core.Settings;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Pen;
using AirLearning.Vision.Pipeline;
using AirLearning.Vision.Tracking;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Tv.Pipeline;

/// <summary>Where the visible trail for the current attempt is drawn.</summary>
internal interface ITrailSink
{
    void BeginStroke(int index);
    void BreakSegment(int index);
    void AddPoint(int index, Point2 display);
    void RemoveStroke(int index);
    void Clear();
}

/// <summary>
/// Connects the hand feed to the air-writing state machine and the visible trail (UI thread only).
/// Trail points are the learner's real fingertip positions, smoothed only for display, and mapped
/// through <see cref="DisplayMapping"/>, the same transform that places the video.
/// </summary>
internal sealed class WritingController
{
    private readonly ITrailSink _trail;
    private readonly LatencyTracker _latency;
    private readonly OneEuroFilter _displayFilter = OneEuroFilter.ForCanvas();
    private FingertipFrame? _last;
    private bool _discontinuity;

    /// <param name="frameAspect">Camera frame width / height, so the finger-fold pen measures the hand without stretching.</param>
    public WritingController(ParentConfiguration config, ActiveLearnerTracker learner, WritingCanvasTransform canvas, ITrailSink trail, LatencyTracker latency,
        double frameAspect = 16.0 / 9.0)
    {
        _trail = trail;
        _latency = latency;
        Canvas = canvas;
        Pipeline = new FingertipPipeline(learner, CreatePen(config, canvas, frameAspect));
        Machine = CompletionPolicy.CreateMachine(config);
        Machine.StrokeStarted += (_, i) => { _displayFilter.Reset(); _trail.BeginStroke(i); };
        Machine.PointAppended += (_, e) => OnPoint(e.Stroke);
        Machine.StrokeRemoved += (_, i) => _trail.RemoveStroke(i);
        Machine.AttemptCleared += (_, _) => _trail.Clear();
    }

    public AirWritingStateMachine Machine { get; }
    public FingertipPipeline Pipeline { get; }
    public WritingCanvasTransform Canvas { get; }
    public RemoteKeyState Keys { get; set; }
    public bool SameClock { get; set; }
    /// <summary>Maps NormalizedTracking → display pixels for the current preview mode.</summary>
    public Func<Point2, Point2> DisplayMapping { get; set; } = p => p;
    public FingertipFrame? Last => _last;

    public static IPenStateSource CreatePen(ParentConfiguration c, WritingCanvasTransform canvas, double frameAspect = 16.0 / 9.0) => c.PenMechanism switch
    {
        PenMechanism.FingerFold => FingerFoldPenSource.FromSensitivity(c.GestureSensitivity, frameAspect),
        PenMechanism.Dwell => new DwellPenSource(canvas.IsInside, TimeSpan.FromMilliseconds(c.DwellMs)),
        PenMechanism.Remote => new RemotePenSource(TimeSpan.FromMilliseconds(c.RemoteHoldMs)),
        _ => PinchPenSource.FromSensitivity(c.GestureSensitivity),
    };

    public void Start()
    {
        Machine.Start(authorized: true);
        Machine.CameraStarted();
        Machine.LearnerSelected();
        Machine.RegionConfirmed();
    }

    public void OnFrame(HandTrackingResult frame)
    {
        var f = Pipeline.Process(frame, Keys);
        _last = f;
        var learner = f.Learner.Status switch
        {
            LearnerStatus.Locked => LearnerInput.Locked,
            LearnerStatus.Ambiguous => LearnerInput.Ambiguous,
            LearnerStatus.None or LearnerStatus.NeedsSelection => LearnerInput.None,
            _ => LearnerInput.Lost,
        };
        if (learner != LearnerInput.Locked) _discontinuity = true;
        var tip = f.Fingertip;
        var pen = tip?.Pen.State switch { PenState.Down => PenInput.Down, PenState.Up => PenInput.Up, _ => PenInput.Unknown };
        Machine.Observe(new FingertipInput(frame.Timestamp, tip is null ? null : Canvas.ToCanvas(tip.Position),
            tip?.Confidence ?? 0, pen, learner, frame.FrameSequence));
        Machine.Tick(MonotonicTimestamp.Now);
    }

    private void OnPoint(int stroke)
    {
        if (_last?.Fingertip is not { } tip) return;
        if (_discontinuity)
        {
            _trail.BreakSegment(stroke);
            _displayFilter.Reset();
            _discontinuity = false;
        }
        var display = _displayFilter.Filter(DisplayMapping(tip.Position), tip.Timestamp);
        _trail.AddPoint(stroke, display);
        _latency.OnTrailVisible(tip.Timestamp.Microseconds, MonotonicTimestamp.Now, SameClock);
    }
}
