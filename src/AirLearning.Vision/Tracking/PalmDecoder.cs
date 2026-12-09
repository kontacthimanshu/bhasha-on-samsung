using AirLearning.Core.Primitives;

namespace AirLearning.Vision.Tracking;

/// <summary>A palm detection in tensor-normalized coordinates (0..1 of the square input).</summary>
public readonly record struct PalmDetection(double Score, RectF Box, Point2[] Keypoints);

/// <summary>
/// Decodes the MediaPipe palm detector (192×192 input, 2016 SSD anchors, 18 regressors: box + 7
/// keypoints). Anchors: strides 8,16,16,16, 2 anchors per stride entry, offset 0.5, fixed size.
/// </summary>
public static class PalmDecoder
{
    public const int InputSize = 192;
    public const int AnchorCount = 2016;
    public const int Regressors = 18;

    private static readonly Point2[] s_anchors = BuildAnchors();
    public static IReadOnlyList<Point2> Anchors => s_anchors;

    private static Point2[] BuildAnchors()
    {
        var strides = new[] { 8, 16, 16, 16 };
        var list = new List<Point2>(AnchorCount);
        var layer = 0;
        while (layer < strides.Length)
        {
            var perCell = 0;
            var last = layer;
            while (last < strides.Length && strides[last] == strides[layer]) { perCell += 2; last++; }
            var n = (int)Math.Ceiling((double)InputSize / strides[layer]);
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                    for (var a = 0; a < perCell; a++)
                        list.Add(new Point2((x + 0.5) / n, (y + 0.5) / n));
            layer = last;
        }
        return list.ToArray();
    }

    private static double Sigmoid(double x) => 1 / (1 + Math.Exp(-Math.Max(-100, Math.Min(100, x))));

    public static List<PalmDetection> Decode(ReadOnlySpan<float> regressors, ReadOnlySpan<float> scores, double threshold, double nmsIou = 0.3, int maxResults = 4)
    {
        var found = new List<PalmDetection>();
        for (var i = 0; i < AnchorCount; i++)
        {
            var score = Sigmoid(scores[i]);
            if (score < threshold) continue;
            var r = regressors.Slice(i * Regressors, Regressors);
            var a = s_anchors[i];
            var cx = r[0] / InputSize + a.X;
            var cy = r[1] / InputSize + a.Y;
            var w = r[2] / InputSize;
            var h = r[3] / InputSize;
            var kps = new Point2[7];
            for (var k = 0; k < 7; k++) kps[k] = new Point2(r[4 + 2 * k] / InputSize + a.X, r[5 + 2 * k] / InputSize + a.Y);
            found.Add(new PalmDetection(score, new RectF(cx - w / 2, cy - h / 2, w, h), kps));
        }
        found.Sort((x, y) => y.Score.CompareTo(x.Score));
        var kept = new List<PalmDetection>();
        foreach (var d in found)
        {
            if (kept.Any(k => Iou(k.Box, d.Box) > nmsIou)) continue;
            kept.Add(d);
            if (kept.Count >= maxResults) break;
        }
        return kept;
    }

    public static double Iou(RectF a, RectF b)
    {
        var x1 = Math.Max(a.X, b.X); var y1 = Math.Max(a.Y, b.Y);
        var x2 = Math.Min(a.Right, b.Right); var y2 = Math.Min(a.Bottom, b.Bottom);
        var inter = Math.Max(0, x2 - x1) * Math.Max(0, y2 - y1);
        var union = a.Width * a.Height + b.Width * b.Height - inter;
        return union <= 0 ? 0 : inter / union;
    }
}
