using AirLearning.Core.Primitives;

namespace AirLearning.Core.Filtering;

/// <summary>
/// One-Euro filter (Casiez et al., CHI 2012) for 2-D points (T073): strong smoothing when the
/// fingertip is slow, low lag when it is fast. Deterministic. Reset at every tracking discontinuity
/// so that nothing is smoothed across a gap.
/// </summary>
public sealed class OneEuroFilter
{
    private readonly double _minCutoff;
    private readonly double _beta;
    private readonly double _dCutoff;
    private Point2 _x;
    private Point2 _dx;
    private MonotonicTimestamp _last;
    private bool _initialized;

    /// <param name="minCutoff">Hz; lower = smoother at rest.</param>
    /// <param name="beta">Speed coefficient; higher = less lag when moving (units: 1/(canvas units/s)).</param>
    /// <param name="dCutoff">Hz cutoff for the derivative.</param>
    public OneEuroFilter(double minCutoff = 1.5, double beta = 4.0, double dCutoff = 1.0)
    {
        _minCutoff = minCutoff;
        _beta = beta;
        _dCutoff = dCutoff;
    }

    public static OneEuroFilter ForCanvas() => new();

    public void Reset() => _initialized = false;

    public Point2 Filter(Point2 value, MonotonicTimestamp t)
    {
        if (!_initialized)
        {
            _initialized = true;
            _x = value;
            _dx = default;
            _last = t;
            return value;
        }
        var dt = (t - _last).TotalSeconds;
        if (dt <= 0) dt = 1.0 / 120; // identical timestamps: treat as a very short step
        _last = t;

        var rawD = (value - _x) * (1.0 / dt);
        var aD = Alpha(dt, _dCutoff);
        _dx = _dx + (rawD - _dx) * aD;

        var cutoff = _minCutoff + _beta * _dx.Length;
        var a = Alpha(dt, cutoff);
        _x = _x + (value - _x) * a;
        return _x;
    }

    private static double Alpha(double dt, double cutoff)
    {
        var tau = 1.0 / (2 * Math.PI * cutoff);
        return 1.0 / (1.0 + tau / dt);
    }
}
