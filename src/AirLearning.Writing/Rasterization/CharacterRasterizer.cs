using AirLearning.Core.Primitives;
using AirLearning.Writing.Model;
using Pxr.Core;

namespace AirLearning.Writing.Rasterization;

/// <summary>
/// Rasterizes the FILTERED strokes of an attempt into a normalized PXR character canvas (T095):
/// - translation and scale normalized into a square of <see cref="Size"/>² with padding;
/// - aspect ratio preserved (a tall "l" stays tall);
/// - fixed stroke thickness in canvas pixels (thickness normalization);
/// - Gray8 anti-aliased ink, thresholded Binary1, and one Binary1 mask per connected component.
/// Gaps between segments (tracking discontinuities) are not bridged. The output is deterministic.
/// </summary>
public sealed class CharacterRasterizer
{
    public CharacterRasterizer(int size = 64, int padding = 4, double thickness = 3.0)
    {
        if (size < 16) throw new ArgumentOutOfRangeException(nameof(size));
        Size = size;
        Padding = padding;
        Thickness = thickness;
    }

    public int Size { get; }
    public int Padding { get; }
    public double Thickness { get; }

    public CharacterCanvas Rasterize(IReadOnlyList<WritingStroke> strokes) =>
        Rasterize(strokes.Select(s => (IReadOnlyList<IReadOnlyList<Point2>>)s.Segments().ToList()).ToList(), strokes.Select(s => s.Index).ToList());

    /// <summary>Rasterizes strokes given as segments of points (used for templates too).</summary>
    public CharacterCanvas Rasterize(IReadOnlyList<IReadOnlyList<IReadOnlyList<Point2>>> strokes, IReadOnlyList<int>? strokeRefs = null)
    {
        var all = strokes.SelectMany(s => s).SelectMany(p => p).ToList();
        var norm = Normalization(all);
        var gray = PxrMatrix.Allocate(Size, Size, PixelFormat.Gray8);
        var r = Thickness / 2;
        foreach (var stroke in strokes)
            foreach (var seg in stroke)
            {
                if (seg.Count == 0) continue;
                var prev = Map(seg[0], norm);
                DrawCapsule(gray, prev, prev, r);
                for (var i = 1; i < seg.Count; i++)
                {
                    var p = Map(seg[i], norm);
                    DrawCapsule(gray, prev, p, r);
                    prev = p;
                }
            }
        var binary = PxrMatrix.Allocate(Size, Size, PixelFormat.Binary1);
        for (var y = 0; y < Size; y++)
        {
            var g = gray.GetRow(y);
            var b = binary.GetWritableRow(y);
            for (var x = 0; x < Size; x++) b[x] = g[x] >= 128 ? (byte)1 : (byte)0;
        }
        var masks = ComponentMasks(binary);
        gray.Freeze();
        binary.Freeze();
        return new CharacterCanvas(gray, binary, masks, norm, strokeRefs ?? Enumerable.Range(0, strokes.Count).ToList());
    }

    private CanvasNormalization Normalization(IReadOnlyList<Point2> pts)
    {
        if (pts.Count == 0) return new CanvasNormalization(1, new Point2(0, 0), true, Thickness);
        double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
        var extent = Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6);
        var scale = (Size - 2 * Padding - Thickness) / extent;
        // centre the drawing in the canvas
        var ox = (Size - (maxX - minX) * scale) / 2 - minX * scale;
        var oy = (Size - (maxY - minY) * scale) / 2 - minY * scale;
        return new CanvasNormalization(scale, new Point2(ox, oy), true, Thickness);
    }

    private static Point2 Map(Point2 p, CanvasNormalization n) => new(p.X * n.Scale + n.Offset.X, p.Y * n.Scale + n.Offset.Y);

    private void DrawCapsule(PxrMatrix gray, Point2 a, Point2 b, double r)
    {
        var x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.X, b.X) - r - 1));
        var y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, b.Y) - r - 1));
        var x1 = Math.Min(Size - 1, (int)Math.Ceiling(Math.Max(a.X, b.X) + r + 1));
        var y1 = Math.Min(Size - 1, (int)Math.Ceiling(Math.Max(a.Y, b.Y) + r + 1));
        var dx = b.X - a.X; var dy = b.Y - a.Y; var len2 = dx * dx + dy * dy;
        for (var y = y0; y <= y1; y++)
        {
            var row = gray.GetWritableRow(y);
            for (var x = x0; x <= x1; x++)
            {
                var px = x + 0.5 - a.X; var py = y + 0.5 - a.Y;
                var t = len2 > 0 ? Math.Max(0, Math.Min(1, (px * dx + py * dy) / len2)) : 0;
                var ex = px - t * dx; var ey = py - t * dy;
                var cover = Math.Max(0, Math.Min(1, r + 0.5 - Math.Sqrt(ex * ex + ey * ey)));
                var v = (byte)Math.Round(cover * 255);
                if (v > row[x]) row[x] = v;
            }
        }
    }

    /// <summary>8-connected components of a Binary1 matrix, as one Binary1 mask each (top-to-bottom, left-to-right order).</summary>
    public static IReadOnlyList<PxrMatrix> ComponentMasks(PxrMatrix binary)
    {
        var w = binary.Width; var h = binary.Height;
        var labels = new int[w * h];
        var next = 0;
        var masks = new List<PxrMatrix>();
        var stack = new Stack<int>();
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (binary.GetValue(x, y) == 0 || labels[y * w + x] != 0) continue;
                next++;
                var mask = PxrMatrix.Allocate(w, h, PixelFormat.Binary1);
                stack.Push(y * w + x);
                labels[y * w + x] = next;
                while (stack.Count > 0)
                {
                    var i = stack.Pop();
                    int cx = i % w, cy = i / w;
                    mask.GetWritableRow(cy)[cx] = 1;
                    for (var ny = Math.Max(0, cy - 1); ny <= Math.Min(h - 1, cy + 1); ny++)
                        for (var nx = Math.Max(0, cx - 1); nx <= Math.Min(w - 1, cx + 1); nx++)
                        {
                            var j = ny * w + nx;
                            if (labels[j] == 0 && binary.GetValue(nx, ny) != 0) { labels[j] = next; stack.Push(j); }
                        }
                }
                mask.Freeze();
                masks.Add(mask);
            }
        return masks;
    }
}
