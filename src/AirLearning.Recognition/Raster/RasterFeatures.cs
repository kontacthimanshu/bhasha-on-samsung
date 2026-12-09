using Pxr.Core;

namespace AirLearning.Recognition.Raster;

/// <summary>Skeleton topology of a binary character.</summary>
public readonly record struct SkeletonTopology(int Endpoints, int Junctions, int Pixels);

/// <summary>
/// Raster evidence computed directly on PXR matrices (T097). Every function reads individual
/// pixel values of a Binary1 (0/1) or Gray8 matrix; nothing goes through an opaque image type.
/// </summary>
public static class RasterFeatures
{
    private static bool Ink(PxrMatrix m, int x, int y) =>
        x >= 0 && y >= 0 && x < m.Width && y < m.Height && (m.Format == PixelFormat.Binary1 ? m.GetValue(x, y) != 0 : m.GetValue(x, y) >= 128);

    /// <summary>Ink density per cell of a zones×zones grid (row-major), each 0..1.</summary>
    public static double[] Zoning(PxrMatrix m, int zones = 8)
    {
        var z = new double[zones * zones];
        var counts = new int[zones * zones];
        for (var y = 0; y < m.Height; y++)
            for (var x = 0; x < m.Width; x++)
            {
                var k = y * zones / m.Height * zones + x * zones / m.Width;
                counts[k]++;
                if (Ink(m, x, y)) z[k]++;
            }
        for (var i = 0; i < z.Length; i++) z[i] = counts[i] == 0 ? 0 : z[i] / counts[i];
        return z;
    }

    private static readonly (int Dx, int Dy)[] Dirs8 = { (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1), (0, 1), (1, 1) };

    /// <summary>
    /// Freeman chain-code direction histogram (8 bins, normalized to sum 1): for each pair of 8-adjacent
    /// boundary pixels, counts the direction between them. Direction is folded (d and d+4 are the same line).
    /// </summary>
    public static double[] ChainCodeHistogram(PxrMatrix m)
    {
        var h = new double[8];
        for (var y = 0; y < m.Height; y++)
            for (var x = 0; x < m.Width; x++)
            {
                if (!IsBoundary(m, x, y)) continue;
                for (var d = 0; d < 4; d++) // half the directions: each undirected pair once
                {
                    var (dx, dy) = Dirs8[d];
                    if (IsBoundary(m, x + dx, y + dy)) { h[d]++; h[d + 4]++; }
                }
            }
        var sum = h.Sum();
        if (sum > 0) for (var i = 0; i < 8; i++) h[i] /= sum;
        return h;
    }

    private static bool IsBoundary(PxrMatrix m, int x, int y) =>
        Ink(m, x, y) && (!Ink(m, x + 1, y) || !Ink(m, x - 1, y) || !Ink(m, x, y + 1) || !Ink(m, x, y - 1));

    /// <summary>Number of 8-connected ink components.</summary>
    public static int ConnectedComponents(PxrMatrix m) => Label(m, ink: true, eight: true, out _);

    /// <summary>Holes: 4-connected background regions not touching the border ("O" = 1, "8" = 2, "C" = 0).</summary>
    public static int Holes(PxrMatrix m)
    {
        var n = Label(m, ink: false, eight: false, out var labels);
        var touching = new HashSet<int>();
        for (var x = 0; x < m.Width; x++) { touching.Add(labels[x]); touching.Add(labels[(m.Height - 1) * m.Width + x]); }
        for (var y = 0; y < m.Height; y++) { touching.Add(labels[y * m.Width]); touching.Add(labels[y * m.Width + m.Width - 1]); }
        var holes = 0;
        for (var l = 1; l <= n; l++) if (!touching.Contains(l)) holes++;
        return holes;
    }

    private static int Label(PxrMatrix m, bool ink, bool eight, out int[] labels)
    {
        var w = m.Width; var h = m.Height;
        labels = new int[w * h];
        var next = 0;
        var stack = new Stack<int>();
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (Ink(m, x, y) != ink || labels[y * w + x] != 0) continue;
                next++;
                labels[y * w + x] = next;
                stack.Push(y * w + x);
                while (stack.Count > 0)
                {
                    var i = stack.Pop();
                    int cx = i % w, cy = i / w;
                    for (var dy = -1; dy <= 1; dy++)
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            if (!eight && dx != 0 && dy != 0) continue;
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            var j = ny * w + nx;
                            if (labels[j] == 0 && Ink(m, nx, ny) == ink) { labels[j] = next; stack.Push(j); }
                        }
                }
            }
        return next;
    }

    /// <summary>Zhang–Suen thinning. Returns a new Binary1 skeleton matrix (source untouched).</summary>
    public static PxrMatrix Skeletonize(PxrMatrix m)
    {
        var w = m.Width; var h = m.Height;
        var img = new byte[w * h];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) img[y * w + x] = Ink(m, x, y) ? (byte)1 : (byte)0;
        byte P(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? (byte)0 : img[y * w + x];
        var toClear = new List<int>();
        bool changed;
        do
        {
            changed = false;
            for (var pass = 0; pass < 2; pass++)
            {
                toClear.Clear();
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        if (img[y * w + x] == 0) continue;
                        int p2 = P(x, y - 1), p3 = P(x + 1, y - 1), p4 = P(x + 1, y), p5 = P(x + 1, y + 1),
                            p6 = P(x, y + 1), p7 = P(x - 1, y + 1), p8 = P(x - 1, y), p9 = P(x - 1, y - 1);
                        var b = p2 + p3 + p4 + p5 + p6 + p7 + p8 + p9;
                        if (b < 2 || b > 6) continue;
                        var seq = new[] { p2, p3, p4, p5, p6, p7, p8, p9, p2 };
                        var a = 0;
                        for (var k = 0; k < 8; k++) if (seq[k] == 0 && seq[k + 1] == 1) a++;
                        if (a != 1) continue;
                        if (pass == 0 ? (p2 * p4 * p6 != 0 || p4 * p6 * p8 != 0) : (p2 * p4 * p8 != 0 || p2 * p6 * p8 != 0)) continue;
                        toClear.Add(y * w + x);
                    }
                foreach (var i in toClear) img[i] = 0;
                if (toClear.Count > 0) changed = true;
            }
        } while (changed);
        var result = PxrMatrix.CopyFrom(img, w, h, PixelFormat.Binary1);
        result.Freeze();
        return result;
    }

    /// <summary>Endpoints (1 skeleton neighbour) and junctions (≥3 neighbour branches) of a skeleton.</summary>
    public static SkeletonTopology Topology(PxrMatrix skeleton)
    {
        int ends = 0, junctions = 0, pixels = 0;
        for (var y = 0; y < skeleton.Height; y++)
            for (var x = 0; x < skeleton.Width; x++)
            {
                if (!Ink(skeleton, x, y)) continue;
                pixels++;
                // crossing number on the 8-neighbour ring = number of branches
                var ring = new[] { Ink(skeleton, x, y - 1), Ink(skeleton, x + 1, y - 1), Ink(skeleton, x + 1, y), Ink(skeleton, x + 1, y + 1),
                                   Ink(skeleton, x, y + 1), Ink(skeleton, x - 1, y + 1), Ink(skeleton, x - 1, y), Ink(skeleton, x - 1, y - 1) };
                var transitions = 0;
                for (var k = 0; k < 8; k++) if (!ring[k] && ring[(k + 1) % 8]) transitions++;
                var neighbours = ring.Count(v => v);
                if (neighbours == 1) ends++;
                else if (transitions >= 3) junctions++;
            }
        return new SkeletonTopology(ends, junctions, pixels);
    }

    /// <summary>The feature vector used by <see cref="RasterKnnRecognizer"/>.</summary>
    public static double[] Vector(PxrMatrix binary)
    {
        var zoning = Zoning(binary, 8);
        var chain = ChainCodeHistogram(binary);
        var holes = Math.Min(Holes(binary), 3) / 3.0;
        var comps = Math.Min(ConnectedComponents(binary), 4) / 4.0;
        var v = new double[zoning.Length + chain.Length + 2];
        zoning.CopyTo(v, 0);
        for (var i = 0; i < chain.Length; i++) v[zoning.Length + i] = chain[i] * 2;
        v[^2] = holes * 1.5;
        v[^1] = comps;
        return v;
    }
}
