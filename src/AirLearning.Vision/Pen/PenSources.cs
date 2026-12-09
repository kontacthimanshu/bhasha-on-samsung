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
