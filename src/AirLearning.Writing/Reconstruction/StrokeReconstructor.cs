using AirLearning.Core.Filtering;
using AirLearning.Core.Primitives;
using AirLearning.Writing.Model;

namespace AirLearning.Writing.Reconstruction;

/// <summary>
/// Raw points → <see cref="WritingStroke"/> (T080). It filters with a One-Euro filter that restarts at
/// every discontinuity, splits segments there, never interpolates across a gap, keeps the raw points,
/// and computes the derived geometry.
/// </summary>
public sealed class StrokeReconstructor
{
    private readonly Func<OneEuroFilter> _filterFactory;

    public StrokeReconstructor(Func<OneEuroFilter>? filterFactory = null) => _filterFactory = filterFactory ?? OneEuroFilter.ForCanvas;

    public IReadOnlyList<WritingStroke> Reconstruct(IReadOnlyList<IReadOnlyList<TrajectoryPoint>> rawStrokes) =>
        rawStrokes.Select((s, i) => Reconstruct(i, s)).Where(s => s.FilteredPoints.Count > 0).ToList();

    public WritingStroke Reconstruct(int index, IReadOnlyList<TrajectoryPoint> raw)
    {
        var filter = _filterFactory();
        var filtered = new List<TrajectoryPoint>(raw.Count);
        var segmentStarts = new List<int>();
        for (var i = 0; i < raw.Count; i++)
        {
            var p = raw[i];
            if (i == 0 || p.DiscontinuityBefore)
            {
                filter.Reset();
                segmentStarts.Add(filtered.Count);
            }
            filtered.Add(p with { Position = filter.Filter(p.Position, p.Timestamp), Provenance = PointProvenance.Filtered });
        }
        var stroke = new WritingStroke(index, raw.ToList(), filtered, segmentStarts, StrokeGeometry_Empty);
        return new WritingStroke(index, stroke.RawPoints, filtered, segmentStarts, Geometry(stroke));
    }

    private static readonly StrokeGeometry StrokeGeometry_Empty = new(0, TimeSpan.Zero, 0, new double[8], default, false, 0);

    public static StrokeGeometry Geometry(WritingStroke stroke)
    {
        var segments = stroke.Segments().ToList();
        var hist = new double[8];
        double length = 0;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var seg in segments)
        {
            for (var i = 0; i < seg.Count; i++)
            {
                var p = seg[i];
                minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
                if (i == 0) continue;
                var d = p - seg[i - 1];
                var len = d.Length;
                if (len <= 0) continue;
                length += len;
                var angle = Math.Atan2(d.Y, d.X);
                var bin = (int)Math.Floor((angle + Math.PI) / (2 * Math.PI) * 8) % 8;
                hist[bin] += len;
            }
        }
        if (length > 0) for (var i = 0; i < 8; i++) hist[i] /= length;
        var bbox = segments.Count == 0 ? default : new RectF(minX, minY, maxX - minX, maxY - minY);
        var duration = stroke.End - stroke.Start;
        var diag = Math.Sqrt(bbox.Width * bbox.Width + bbox.Height * bbox.Height);
        var first = stroke.FilteredPoints.Count > 0 ? stroke.FilteredPoints[0].Position : default;
        var last = stroke.FilteredPoints.Count > 0 ? stroke.FilteredPoints[stroke.FilteredPoints.Count - 1].Position : default;
        var closed = diag > 0.05 && length > 1.5 * diag && first.DistanceTo(last) < 0.2 * diag;
        return new StrokeGeometry(length, duration, duration.TotalSeconds > 0 ? length / duration.TotalSeconds : 0, hist, bbox, closed,
            CountSelfIntersections(segments));
    }

    /// <summary>Proper crossings between non-adjacent line pieces within and across segments of one stroke.</summary>
    public static int CountSelfIntersections(IReadOnlyList<IReadOnlyList<Point2>> segments)
    {
        var pieces = new List<(Point2 A, Point2 B, int Seg, int Idx)>();
        for (var s = 0; s < segments.Count; s++)
            for (var i = 1; i < segments[s].Count; i++)
                if (segments[s][i] != segments[s][i - 1]) pieces.Add((segments[s][i - 1], segments[s][i], s, i));
        var count = 0;
        for (var i = 0; i < pieces.Count; i++)
            for (var j = i + 2; j < pieces.Count; j++)
            {
                if (pieces[i].Seg == pieces[j].Seg && Math.Abs(pieces[i].Idx - pieces[j].Idx) < 2) continue;
                if (Intersects(pieces[i].A, pieces[i].B, pieces[j].A, pieces[j].B)) count++;
            }
        return count;
    }

    private static bool Intersects(Point2 p1, Point2 p2, Point2 p3, Point2 p4)
    {
        static double Cross(Point2 a, Point2 b, Point2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        var d1 = Cross(p3, p4, p1);
        var d2 = Cross(p3, p4, p2);
        var d3 = Cross(p1, p2, p3);
        var d4 = Cross(p1, p2, p4);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }
}
