using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;

namespace AirLearning.Vision.Pen;

/// <summary>
/// Pinch pen (T076): thumb-tip ↔ index-tip distance divided by hand scale, with hysteresis so the
/// state cannot flicker at the threshold. Down below <see cref="DownBelow"/>, Up above <see cref="UpAbove"/>.
/// </summary>
public sealed class PinchPenSource : IPenStateSource
{
    private PenState _state = PenState.Up;

    public PinchPenSource(double downBelow = 0.38, double upAbove = 0.55)
    {
        if (upAbove <= downBelow) throw new ArgumentException("upAbove must exceed downBelow (hysteresis).");
        DownBelow = downBelow;
        UpAbove = upAbove;
    }

    /// <summary>Maps the parent's gesture sensitivity (0..1, higher = easier pen-down) to thresholds.</summary>
    public static PinchPenSource FromSensitivity(double sensitivity)
    {
        var s = Math.Max(0, Math.Min(1, sensitivity));
        var down = 0.28 + 0.20 * s;
        return new PinchPenSource(down, down + 0.17);
    }

    public double DownBelow { get; }
    public double UpAbove { get; }
    public PenSource Source => PenSource.Pinch;

    public static double NormalizedPinch(HandObservation hand)
    {
        var scale = hand.Scale;
        if (scale <= 1e-6) return double.PositiveInfinity;
        return hand.Landmarks[HandObservation.ThumbTip].XY.DistanceTo(hand.Landmarks[HandObservation.IndexTip].XY) / scale;
    }

    public PenSignal Evaluate(HandObservation? hand, RemoteKeyState keys, TimeSpan now)
    {
        if (hand is null) return new PenSignal(PenState.Unknown, Source);
        var d = NormalizedPinch(hand);
        if (_state != PenState.Down && d < DownBelow) _state = PenState.Down;
        else if (_state == PenState.Down && d > UpAbove) _state = PenState.Up;
        return new PenSignal(_state, Source);
    }

    public void Reset() => _state = PenState.Up;
}

/// <summary>
/// Dwell pen (T076) for children who cannot pinch: holding the fingertip still inside the writing
/// region for <see cref="Dwell"/> puts the pen down; leaving the region, or holding still again after
/// writing, lifts it. Outside the region nothing ever triggers.
/// </summary>
public sealed class DwellPenSource : IPenStateSource
{
    private readonly Func<Point2, bool> _insideRegion;
    private PenState _state = PenState.Up;
    private Point2 _anchor;
    private TimeSpan _anchorSince;
    private bool _hasAnchor;
    private bool _movedSinceDown;

    /// <param name="insideRegion">True when a NormalizedTracking point is inside the calibrated writing region.</param>
    public DwellPenSource(Func<Point2, bool> insideRegion, TimeSpan dwell, double stillRadius = 0.015)
    {
        _insideRegion = insideRegion;
        Dwell = dwell;
        StillRadius = stillRadius;
    }

    public TimeSpan Dwell { get; }
    public double StillRadius { get; }
    public PenSource Source => PenSource.Dwell;

    public PenSignal Evaluate(HandObservation? hand, RemoteKeyState keys, TimeSpan now)
    {
        if (hand is null) { _hasAnchor = false; return new PenSignal(PenState.Unknown, Source); }
        var p = hand.IndexFingertip;
        if (!_insideRegion(p))
        {
            _hasAnchor = false;
            _state = PenState.Up;
            return new PenSignal(_state, Source);
        }
        if (!_hasAnchor || p.DistanceTo(_anchor) > StillRadius)
        {
            if (_hasAnchor && _state == PenState.Down) _movedSinceDown = true;
            _anchor = p;
            _anchorSince = now;
            _hasAnchor = true;
        }
        else if (now - _anchorSince >= Dwell)
        {
            if (_state != PenState.Down) { _state = PenState.Down; _movedSinceDown = false; _anchorSince = now; }
            else if (_movedSinceDown) { _state = PenState.Up; _anchorSince = now; }
        }
        return new PenSignal(_state, Source);
    }

    public void Reset() { _state = PenState.Up; _hasAnchor = false; }
}

/// <summary>
/// Remote pen (T076): OK held for at least <see cref="Hold"/> (default 250 ms) is pen-down; release
/// is pen-up. A shorter press yields no Down at all, so a tap can never become a tiny stroke.
/// </summary>
public sealed class RemotePenSource : IPenStateSource
{
    public RemotePenSource(TimeSpan? hold = null) => Hold = hold ?? TimeSpan.FromMilliseconds(250);

    public TimeSpan Hold { get; }
    public PenSource Source => PenSource.Remote;

    public PenSignal Evaluate(HandObservation? hand, RemoteKeyState keys, TimeSpan now) =>
        new(keys.OkHeld && now - keys.OkPressedAt >= Hold ? PenState.Down : PenState.Up, Source);

    public void Reset() { }
}

/// <summary>
/// Finger-fold pen ("dot over dot"). The palm is a circle (yellow on screen) around the palm centre; the index
/// fingertip is the red dot. Index finger pointing up, tip outside the circle: the pen writes. Index finger folded
/// down, tip inside the circle: the pen is lifted and the hand can move to the next stroke without drawing.
/// Everything is measured relative to the hand's own size, so the hand may move anywhere on screen and at any
/// distance from the camera: only folding the finger changes the pen.
/// </summary>
public sealed class FingerFoldPenSource : IPenStateSource
{
    public const int RingMcp = 13;
    private static readonly int[] PalmPoints = { HandObservation.Wrist, HandObservation.IndexMcp, HandObservation.MiddleMcp, RingMcp, HandObservation.PinkyMcp };

    private PenState _state = PenState.Up;
    private int _outsideFrames;
    private double _extended;

    /// <param name="aspect">Frame width / height. Landmarks are normalized per axis, so x is scaled by this before measuring.</param>
    /// <param name="palmRadius">Radius of the palm circle in hand-scale units. Tip closer than this: pen lifted.</param>
    /// <param name="downAbove">Tip farther than this (hand-scale units) for <paramref name="downFrames"/> frames: pen writes.</param>
    /// <param name="liftRatio">While writing, the pen also lifts as soon as the tip has come this fraction of the way
    /// in from its extended distance: the fold is caught early, so the fold movement itself leaves almost no ink.</param>
    public FingerFoldPenSource(double aspect = 16.0 / 9.0, double palmRadius = 0.6, double downAbove = 0.7, int downFrames = 2, double liftRatio = 0.55)
    {
        if (downAbove <= palmRadius) throw new ArgumentException("downAbove must exceed palmRadius (hysteresis).");
        Aspect = aspect > 0 ? aspect : 16.0 / 9.0;
        PalmRadius = palmRadius;
        DownAbove = downAbove;
        DownFrames = Math.Max(1, downFrames);
        LiftRatio = liftRatio;
    }

    /// <summary>Maps the parent's gesture sensitivity (0..1, higher = easier pen-down) to thresholds.</summary>
    public static FingerFoldPenSource FromSensitivity(double sensitivity, double aspect)
    {
        var s = Math.Max(0, Math.Min(1, sensitivity));
        var radius = 0.5 + 0.2 * s;           // a bigger circle is easier to drop the tip into
        return new FingerFoldPenSource(aspect, radius, radius + 0.1);
    }

    public double Aspect { get; }
    public double PalmRadius { get; }
    public double DownAbove { get; }
    public int DownFrames { get; }
    public double LiftRatio { get; }
    public PenSource Source => PenSource.FingerFold;

    /// <summary>Palm centre: mean of the wrist and the four knuckles (the fingers do not move it).</summary>
    public static Point2 PalmCenter(HandObservation hand)
    {
        double x = 0, y = 0;
        foreach (var i in PalmPoints) { x += hand.Landmarks[i].X; y += hand.Landmarks[i].Y; }
        return new Point2(x / PalmPoints.Length, y / PalmPoints.Length);
    }

    /// <summary>Hand scale (wrist → middle knuckle) in normalized-height units.</summary>
    public double HandScale(HandObservation hand) => Distance(hand.Landmarks[HandObservation.Wrist].XY, hand.Landmarks[HandObservation.MiddleMcp].XY);

    /// <summary>Fingertip → palm centre in hand-scale units (the quantity the pen decides on).</summary>
    public double TipToPalm(HandObservation hand)
    {
        var scale = HandScale(hand);
        return scale <= 1e-6 ? double.PositiveInfinity : Distance(hand.IndexFingertip, PalmCenter(hand)) / scale;
    }

    /// <summary>The palm circle to draw: centre (NormalizedTracking) and radius in normalized-height units.</summary>
    public (Point2 Center, double RadiusY) PalmCircle(HandObservation hand) => (PalmCenter(hand), PalmRadius * HandScale(hand));

    private double Distance(Point2 a, Point2 b)
    {
        var dx = (a.X - b.X) * Aspect;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public PenSignal Evaluate(HandObservation? hand, RemoteKeyState keys, TimeSpan now)
    {
        if (hand is null) { _outsideFrames = 0; return new PenSignal(PenState.Unknown, Source); }
        var d = TipToPalm(hand);
        if (_state == PenState.Down)
        {
            if (d < PalmRadius || d < LiftRatio * _extended) { _state = PenState.Up; _outsideFrames = 0; }
            // Follow the extended distance: up quickly, down slowly, so a real fold is seen against it.
            else _extended = d > _extended ? d : _extended + 0.05 * (d - _extended);
        }
        else if (d > DownAbove)
        {
            if (++_outsideFrames >= DownFrames) { _state = PenState.Down; _extended = d; }
        }
        else _outsideFrames = 0;
        return new PenSignal(_state, Source);
    }

    public void Reset() { _state = PenState.Up; _outsideFrames = 0; _extended = 0; }
}
