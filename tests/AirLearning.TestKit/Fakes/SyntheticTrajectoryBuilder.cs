using AirLearning.Core.Primitives;
using AirLearning.Writing.Model;

namespace AirLearning.TestKit.Fakes;

/// <summary>
/// TEST-ONLY builder for SYNTHETIC trajectories (T034). Every trajectory it builds is labelled
/// synthetic and must never be reported as recorded evidence (§4.4/§4.5).
/// </summary>
public sealed class SyntheticTrajectoryBuilder
{
    private readonly List<List<TrajectoryPoint>> _strokes = new();
    private long _timeUs;
    private long _seq;

    public double SampleHz { get; init; } = 30;
    public double SpeedUnitsPerSecond { get; init; } = 0.8;
    public double Jitter { get; init; }
    public int Seed { get; init; } = 1;
    private Random? _rng;

    /// <summary>Adds a stroke along a polyline (canvas units 0..1), sampled at <see cref="SampleHz"/>.</summary>
    public SyntheticTrajectoryBuilder Stroke(params (double X, double Y)[] polyline)
    {
        _rng ??= new Random(Seed);
        var pts = new List<TrajectoryPoint>();
        var step = SpeedUnitsPerSecond / SampleHz;
        var dtUs = (long)(1_000_000 / SampleHz);
        for (var i = 0; i < polyline.Length - 1; i++)
        {
            var a = new Point2(polyline[i].X, polyline[i].Y);
            var b = new Point2(polyline[i + 1].X, polyline[i + 1].Y);
            var n = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / step));
            for (var k = 0; k < n; k++)
            {
                var p = a + (b - a) * (k / (double)n);
                pts.Add(Point(p, dtUs));
            }
        }
        pts.Add(Point(new Point2(polyline[^1].X, polyline[^1].Y), dtUs));
        _strokes.Add(pts);
        _timeUs += 300_000; // pen-up gap between strokes
        return this;
    }

    /// <summary>Adds a stroke along a circle/arc (angles in degrees, 0 = +x, clockwise on screen).</summary>
    public SyntheticTrajectoryBuilder Arc(double cx, double cy, double rx, double ry, double fromDeg, double toDeg, int samples = 24)
    {
        var poly = new (double, double)[samples + 1];
        for (var i = 0; i <= samples; i++)
        {
            var t = (fromDeg + (toDeg - fromDeg) * i / samples) * Math.PI / 180;
            poly[i] = (cx + rx * Math.Cos(t), cy + ry * Math.Sin(t));
        }
        return Stroke(poly);
    }

    private TrajectoryPoint Point(Point2 p, long dtUs)
    {
        if (Jitter > 0) p = new Point2(p.X + (_rng!.NextDouble() - 0.5) * Jitter, p.Y + (_rng.NextDouble() - 0.5) * Jitter);
        _timeUs += dtUs;
        return new TrajectoryPoint(p, new MonotonicTimestamp(_timeUs), 1.0, false, PointProvenance.Raw, ++_seq);
    }

    public IReadOnlyList<IReadOnlyList<TrajectoryPoint>> BuildRaw() => _strokes.Select(s => (IReadOnlyList<TrajectoryPoint>)s.ToList()).ToList();
}
