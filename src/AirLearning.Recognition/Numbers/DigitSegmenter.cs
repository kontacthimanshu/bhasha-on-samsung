using AirLearning.Core.Primitives;
using AirLearning.Writing.Model;

namespace AirLearning.Recognition.Numbers;

/// <summary>
/// Groups the strokes of a written number into digits (T130). Strokes whose horizontal extents
/// overlap substantially belong to one digit, e.g. the flag and stem of "1" or the parts of "४".
/// A group too wide to be one digit is split at the deepest column-projection valley, which handles
/// touching or overlapping digits such as "10". Groups are ordered left to right, whatever order
/// they were drawn in.
/// </summary>
public sealed class DigitSegmenter
{
    public double OverlapToMerge { get; init; } = 0.3;
    /// <summary>Boxes narrower than this × the writing height count as this wide (a vertical stem has ~0 width).</summary>
    public double MinWidthFraction { get; init; } = 0.15;
    /// <summary>A merged group splits into two full-height parts that overlap by at most this × height (touching digits).</summary>
    public double TouchOverlapFraction { get; init; } = 0.12;

    public IReadOnlyList<IReadOnlyList<WritingStroke>> Segment(IReadOnlyList<WritingStroke> strokes)
    {
        var live = strokes.Where(s => s.FilteredPoints.Count > 0).ToList();
        if (live.Count == 0) return Array.Empty<IReadOnlyList<WritingStroke>>();
        var height = Math.Max(live.Max(s => Box(new[] { s }).Height), 1e-6);
        var minW = MinWidthFraction * height;
        (double L, double R) Span(List<WritingStroke> g)
        {
            var b = Box(g);
            var pad = Math.Max(0, (minW - b.Width) / 2);
            return (b.X - pad, b.Right + pad);
        }

        var groups = live.Select(s => new List<WritingStroke> { s }).ToList();
        bool merged;
        do
        {
            merged = false;
            for (var i = 0; i < groups.Count && !merged; i++)
                for (var j = i + 1; j < groups.Count && !merged; j++)
                {
                    var a = Span(groups[i]); var b = Span(groups[j]);
                    var overlap = Math.Min(a.R, b.R) - Math.Max(a.L, b.L);
                    var narrow = Math.Min(a.R - a.L, b.R - b.L);
                    if (overlap / narrow >= OverlapToMerge)
                    {
                        groups[i].AddRange(groups[j]);
                        groups.RemoveAt(j);
                        merged = true;
                    }
                }
        } while (merged);

        var result = new List<List<WritingStroke>>();
        foreach (var g in groups) result.AddRange(SplitTouching(g, height));
        return result.OrderBy(g => Box(g).X).ToList();
    }

    /// <summary>
    /// Touching or overlapping digits (e.g. "10" written without a gap) merge above. Try every left/right
    /// partition of the strokes by centroid x. Keep the ones where BOTH sides are full-height digits that
    /// overlap only slightly. Among those, cut where the column projection is lowest (the valley between digits).
    /// </summary>
    private IEnumerable<List<WritingStroke>> SplitTouching(List<WritingStroke> g, double height)
    {
        if (g.Count < 2) { yield return g; yield break; }
        var ordered = g.OrderBy(s => Centroid(s).X).ToList();
        List<WritingStroke>? bestL = null, bestR = null;
        var bestDensity = int.MaxValue;
        for (var k = 1; k < ordered.Count; k++)
        {
            var left = ordered.Take(k).ToList();
            var right = ordered.Skip(k).ToList();
            var lb = Box(left); var rb = Box(right);
            if (lb.Height < 0.55 * height || rb.Height < 0.55 * height) continue;
            if (lb.Right - rb.X > TouchOverlapFraction * height) continue;
            var cut = (lb.Right + rb.X) / 2;
            var band = 0.03 * height;
            var density = g.SelectMany(s => s.FilteredPoints).Count(p => Math.Abs(p.Position.X - cut) < band);
            if (density < bestDensity) { bestDensity = density; bestL = left; bestR = right; }
        }
        if (bestL is null) { yield return g; yield break; }
        foreach (var part in SplitTouching(bestL, height)) yield return part;
        foreach (var part in SplitTouching(bestR!, height)) yield return part;
    }

    private static Point2 Centroid(WritingStroke s) =>
        new(s.FilteredPoints.Average(p => p.Position.X), s.FilteredPoints.Average(p => p.Position.Y));

    public static RectF Box(IEnumerable<WritingStroke> strokes)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in strokes.SelectMany(s => s.FilteredPoints))
        {
            minX = Math.Min(minX, p.Position.X); maxX = Math.Max(maxX, p.Position.X);
            minY = Math.Min(minY, p.Position.Y); maxY = Math.Max(maxY, p.Position.Y);
        }
        return new RectF(minX, minY, maxX - minX, maxY - minY);
    }
}
