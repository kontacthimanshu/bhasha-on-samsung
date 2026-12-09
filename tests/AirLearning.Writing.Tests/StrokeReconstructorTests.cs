using AirLearning.Core.Primitives;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Model;
using AirLearning.Writing.Reconstruction;

namespace AirLearning.Writing.Tests;

/// <summary>T068.</summary>
public class StrokeReconstructorTests
{
    private readonly StrokeReconstructor _r = new();

    private static double MinDistanceTo(IEnumerable<Point2> pts, Point2 target) => pts.Min(p => p.DistanceTo(target));

    [Fact]
    public void RawAndFilteredAreBothRetained()
    {
        var raw = new SyntheticTrajectoryBuilder { Jitter = 0.01 }.Stroke((0.1, 0.1), (0.9, 0.1)).BuildRaw();
        var s = _r.Reconstruct(0, raw[0]);
        Assert.Equal(raw[0].Count, s.RawPoints.Count);
        Assert.Equal(raw[0].Count, s.FilteredPoints.Count);
        Assert.All(s.RawPoints, p => Assert.Equal(PointProvenance.Raw, p.Provenance));
        Assert.All(s.FilteredPoints, p => Assert.Equal(PointProvenance.Filtered, p.Provenance));
    }

    [Fact]
    public void Discontinuity_StartsNewSegment_WithNoPointsAcrossTheGap()
    {
        var a = new SyntheticTrajectoryBuilder().Stroke((0.1, 0.5), (0.3, 0.5)).BuildRaw()[0];
        var b = new SyntheticTrajectoryBuilder().Stroke((0.7, 0.5), (0.9, 0.5)).BuildRaw()[0];
        var raw = a.Concat(b.Select((p, i) => p with { DiscontinuityBefore = i == 0, Timestamp = p.Timestamp + TimeSpan.FromSeconds(1) })).ToList();
        var s = _r.Reconstruct(0, raw);
        Assert.Equal(new[] { 0, a.Count }, s.SegmentStarts);
        var segs = s.Segments().ToList();
        Assert.Equal(2, segs.Count);
        Assert.DoesNotContain(s.FilteredPoints, p => p.Position.X > 0.32 && p.Position.X < 0.68);
        Assert.Equal(0.7, segs[1][0].X, 6); // filter restarted at the new segment: no pull towards the old one
        // Length excludes the gap.
        Assert.InRange(s.Geometry.Length, 0.3, 0.42);
    }

    [Theory]
    [InlineData("L")]
    [InlineData("V")]
    public void Smoothing_PreservesCorners(string shape)
    {
        var b = new SyntheticTrajectoryBuilder { Jitter = 0.004, Seed = 3 };
        (double, double) corner;
        if (shape == "L") { b.Stroke((0.3, 0.1), (0.3, 0.9), (0.8, 0.9)); corner = (0.3, 0.9); }
        else { b.Stroke((0.1, 0.1), (0.5, 0.9), (0.9, 0.1)); corner = (0.5, 0.9); }
        var s = _r.Reconstruct(0, b.BuildRaw()[0]);
        var d = MinDistanceTo(s.FilteredPoints.Select(p => p.Position), new Point2(corner.Item1, corner.Item2));
        Assert.True(d < 0.05, $"{shape}: corner rounded off by {d:0.000}");
    }

    [Fact]
    public void Geometry_LengthDurationBboxClosedIntersections()
    {
        var circle = _r.Reconstruct(0, new SyntheticTrajectoryBuilder().Arc(0.5, 0.5, 0.3, 0.3, 0, 360, 48).BuildRaw()[0]);
        Assert.True(circle.Geometry.Closed);
        Assert.InRange(circle.Geometry.Length, 1.7, 1.95); // 2π·0.3 ≈ 1.885
        Assert.InRange(circle.Geometry.BoundingBox.Width, 0.5, 0.62);
        Assert.True(circle.Geometry.Duration > TimeSpan.Zero);
        Assert.InRange(circle.Geometry.DirectionHistogram.Sum(), 0.999, 1.001);

        var line = _r.Reconstruct(0, new SyntheticTrajectoryBuilder().Stroke((0.1, 0.5), (0.9, 0.5)).BuildRaw()[0]);
        Assert.False(line.Geometry.Closed);
        Assert.Equal(0, line.Geometry.SelfIntersections);

        var alpha = _r.Reconstruct(0, new SyntheticTrajectoryBuilder().Stroke((0.1, 0.1), (0.9, 0.9), (0.9, 0.1), (0.1, 0.9)).BuildRaw()[0]);
        Assert.True(alpha.Geometry.SelfIntersections >= 1);
    }
}
