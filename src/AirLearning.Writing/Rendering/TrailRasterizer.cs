using AirLearning.Core.Primitives;

namespace AirLearning.Writing.Rendering;

/// <summary>
/// Incrementally rasterizes the learner's ACTUAL trail into a premultiplied RGBA8888 overlay (T083).
/// Each new point draws one anti-aliased capsule (round caps and joins) from the previous point, so
/// the cost per frame is proportional to the new segment, not the whole drawing. Undo and clear redraw
/// from the retained display-space polylines. Gaps between segments (tracking discontinuities) are
/// never bridged.
/// </summary>
public sealed class TrailRasterizer
{
    private readonly List<List<List<Point2>>> _strokes = new(); // stroke → segments → points
    private IntRect _dirty;
    private bool _hasDirty;

    public TrailRasterizer(int width, int height, double displayScale, float thickness = 14f, uint rgba = 0xFF3B30FF)
    {
        Width = width;
        Height = height;
        DisplayScale = displayScale;
        Thickness = thickness;
        Color = rgba;
        Pixels = new byte[width * height * 4];
    }

    public int Width { get; }
    public int Height { get; }
    /// <summary>Buffer pixels per display pixel (e.g. 0.5 for a 960×540 overlay on a 1920×1080 screen).</summary>
    public double DisplayScale { get; }
    public float Thickness { get; set; }
    public uint Color { get; set; }
    public byte[] Pixels { get; }
    public int StrokeCount => _strokes.Count;

    /// <summary>The rectangle changed since the last <see cref="TakeDirty"/>, or null.</summary>
    public IntRect? TakeDirty()
    {
        if (!_hasDirty) return null;
        _hasDirty = false;
        return _dirty;
    }

    public void BeginStroke(int index)
    {
        while (_strokes.Count <= index) _strokes.Add(new List<List<Point2>>());
        _strokes[index].Add(new List<Point2>());
    }

    /// <summary>Starts a new segment in the current stroke (after a tracking discontinuity).</summary>
    public void BreakSegment(int index)
    {
        if (index < _strokes.Count && _strokes[index].Count > 0 && _strokes[index][^1].Count > 0)
            _strokes[index].Add(new List<Point2>());
    }

    public void AddPoint(int index, Point2 display)
    {
        if (index >= _strokes.Count || _strokes[index].Count == 0) BeginStroke(index);
        var seg = _strokes[index][^1];
        var p = new Point2(display.X * DisplayScale, display.Y * DisplayScale);
        DrawCapsule(seg.Count > 0 ? seg[^1] : p, p);
        seg.Add(p);
    }

    public void RemoveStroke(int index)
    {
        if (index < _strokes.Count) _strokes.RemoveAt(index);
        Redraw();
    }

    public void Clear()
    {
        _strokes.Clear();
        Array.Clear(Pixels, 0, Pixels.Length);
        MarkDirty(new IntRect(0, 0, Width, Height));
    }

    public void Redraw()
    {
        Array.Clear(Pixels, 0, Pixels.Length);
        foreach (var stroke in _strokes)
            foreach (var seg in stroke)
                for (var i = 0; i < seg.Count; i++) DrawCapsule(i == 0 ? seg[0] : seg[i - 1], seg[i]);
        MarkDirty(new IntRect(0, 0, Width, Height));
    }

    /// <summary>Alpha (0..255) at a buffer pixel; for tests and diagnostics.</summary>
    public byte AlphaAt(int x, int y) => Pixels[(y * Width + x) * 4 + 3];

    private void DrawCapsule(Point2 a, Point2 b)
    {
        var r = Thickness * DisplayScale / 2;
        var x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.X, b.X) - r - 1));
        var y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, b.Y) - r - 1));
        var x1 = Math.Min(Width - 1, (int)Math.Ceiling(Math.Max(a.X, b.X) + r + 1));
        var y1 = Math.Min(Height - 1, (int)Math.Ceiling(Math.Max(a.Y, b.Y) + r + 1));
        if (x0 > x1 || y0 > y1) return;
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var len2 = dx * dx + dy * dy;
        var cr = (byte)(Color >> 24); var cg = (byte)(Color >> 16); var cb = (byte)(Color >> 8); var ca = (byte)Color;
        for (var y = y0; y <= y1; y++)
        {
            var row = y * Width * 4;
            for (var x = x0; x <= x1; x++)
            {
                var px = x + 0.5 - a.X;
                var py = y + 0.5 - a.Y;
                var t = len2 > 0 ? Math.Max(0, Math.Min(1, (px * dx + py * dy) / len2)) : 0;
                var ex = px - t * dx;
                var ey = py - t * dy;
                var d = Math.Sqrt(ex * ex + ey * ey);
                var cover = Math.Max(0, Math.Min(1, r + 0.5 - d));
                if (cover <= 0) continue;
                var alpha = (byte)Math.Round(cover * ca);
                var o = row + x * 4;
                if (alpha <= Pixels[o + 3]) continue; // max-blend: the same colour, so keep the strongest coverage
                Pixels[o] = (byte)(cr * alpha / 255);
                Pixels[o + 1] = (byte)(cg * alpha / 255);
                Pixels[o + 2] = (byte)(cb * alpha / 255);
                Pixels[o + 3] = alpha;
            }
        }
        MarkDirty(new IntRect(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
    }

    private void MarkDirty(IntRect r)
    {
        if (!_hasDirty) { _dirty = r; _hasDirty = true; return; }
        var x0 = Math.Min(_dirty.X, r.X); var y0 = Math.Min(_dirty.Y, r.Y);
        var x1 = Math.Max(_dirty.Right, r.Right); var y1 = Math.Max(_dirty.Bottom, r.Bottom);
        _dirty = new IntRect(x0, y0, x1 - x0, y1 - y0);
    }
}
