using AirLearning.Core.Primitives;

namespace AirLearning.Recognition.Stroke;

/// <summary>
/// The $P point-cloud recognizer (Vatavu, Anthony and Wobbrock 2012), used for T096. Strokes become an
/// unordered cloud of N resampled points, so stroke ORDER and DIRECTION do not matter. Translation
/// and scale are normalized and aspect ratio is preserved. Rotation is searched only within
/// ±tolerance, so orientation remains evidence (FR-041).
/// </summary>
public sealed class PointCloudRecognizer
{
    public const int N = 32;
    private readonly List<(string SymbolId, Point2[] Cloud)> _templates = new();

    public void AddTemplate(string symbolId, IReadOnlyList<IReadOnlyList<Point2>> strokes)
    {
        var cloud = Normalize(strokes);
        if (cloud is not null) _templates.Add((symbolId, cloud));
    }

    public int TemplateCount => _templates.Count;

    /// <summary>How many of the closest templates get the rotation search.</summary>
    public int RefineCount { get; set; } = 16;

    /// <summary>Per-symbol similarity in 0..1 (best template variant), highest first.</summary>
    public IReadOnlyList<(string SymbolId, double Score)> Score(IReadOnlyList<IReadOnlyList<Point2>> strokes, double toleranceDeg)
    {
        var cloud = Normalize(strokes);
        if (cloud is null) return Array.Empty<(string, double)>();
        // Unrotated pass over every template, then the rotation search only for the closest templates
        // (bounded by the tolerance). Same result for the leaders, much less work.
        var d0 = _templates.Select(t => CloudDistance(cloud, t.Cloud)).ToArray();
        var refine = Enumerable.Range(0, _templates.Count).OrderBy(i => d0[i]).Take(RefineCount).ToHashSet();
        var rotated = Angles(toleranceDeg).Where(a => a != 0).Select(a => Rotate(cloud, a)).ToList();
        var best = new Dictionary<string, double>();
        for (var i = 0; i < _templates.Count; i++)
        {
            var (id, t) = _templates[i];
            var d = d0[i];
            if (refine.Contains(i)) foreach (var c in rotated) d = Math.Min(d, CloudDistance(c, t));
            var s = Similarity(d);
            if (!best.TryGetValue(id, out var cur) || s > cur) best[id] = s;
        }
        return best.Select(kv => (kv.Key, kv.Value)).OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>Maps the $P distance (mean matched distance × N-weighted) to 0..1.</summary>
    public static double Similarity(double distance) => Math.Max(0, 1 - distance / (N * 0.30));

    private static double[] Angles(double tol)
    {
        if (tol <= 0) return new[] { 0.0 };
        var steps = (int)Math.Ceiling(tol / 5);
        return Enumerable.Range(-steps, 2 * steps + 1).Select(i => i * tol / steps * Math.PI / 180).ToArray();
    }

    private static Point2[] Rotate(Point2[] c, double a)
    {
        if (a == 0) return c;
        var cos = Math.Cos(a); var sin = Math.Sin(a);
        return c.Select(p => new Point2(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos)).ToArray();
    }

    public static Point2[]? Normalize(IReadOnlyList<IReadOnlyList<Point2>> strokes)
    {
        var pts = Resample(strokes, N);
        if (pts is null) return null;
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
        var size = Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6);
        var scaled = pts.Select(p => new Point2((p.X - minX) / size, (p.Y - minY) / size)).ToArray();
        var cx = scaled.Average(p => p.X); var cy = scaled.Average(p => p.Y);
        return scaled.Select(p => new Point2(p.X - cx, p.Y - cy)).ToArray();
    }

    private static Point2[]? Resample(IReadOnlyList<IReadOnlyList<Point2>> strokes, int n)
    {
        var total = 0.0;
        var count = 0;
        foreach (var s in strokes)
        {
            count += s.Count;
            for (var i = 1; i < s.Count; i++) total += s[i].DistanceTo(s[i - 1]);
        }
        if (count == 0) return null;
        if (total < 1e-9) return Enumerable.Repeat(strokes.First(s => s.Count > 0)[0], n).ToArray();
        var interval = total / (n - 1);
        var result = new List<Point2>(n) { strokes.First(s => s.Count > 0)[0] };
        var acc = 0.0;
        foreach (var s in strokes)
        {
            if (s.Count == 0) continue;
            var prev = s[0];
            for (var i = 1; i < s.Count; i++)
            {
                var cur = s[i];
                var d = prev.DistanceTo(cur);
                while (acc + d >= interval && d > 0 && result.Count < n)
                {
                    var t = (interval - acc) / d;
                    var q = new Point2(prev.X + t * (cur.X - prev.X), prev.Y + t * (cur.Y - prev.Y));
                    result.Add(q);
                    d -= interval - acc;
                    prev = q;
                    acc = 0;
                }
                acc += d;
                prev = cur;
            }
        }
        var last = strokes.Last(s => s.Count > 0);
        while (result.Count < n) result.Add(last[^1]);
        return result.ToArray();
    }

    private static double CloudDistance(Point2[] a, Point2[] b)
    {
        var step = (int)Math.Floor(Math.Pow(N, 0.5));
        var min = double.MaxValue;
        for (var i = 0; i < N; i += step)
        {
            min = Math.Min(min, Greedy(a, b, i));
            min = Math.Min(min, Greedy(b, a, i));
        }
        return min;
    }

    private static double Greedy(Point2[] a, Point2[] b, int start)
    {
        var matched = new bool[N];
        var sum = 0.0;
        var i = start;
        do
        {
            var best = double.MaxValue; var index = -1;
            for (var j = 0; j < N; j++)
            {
                if (matched[j]) continue;
                var d = a[i].DistanceTo(b[j]);
                if (d < best) { best = d; index = j; }
            }
            matched[index] = true;
            var weight = 1 - ((i - start + N) % N) / (double)N;
            sum += weight * best;
            i = (i + 1) % N;
        } while (i != start);
        return sum;
    }
}
