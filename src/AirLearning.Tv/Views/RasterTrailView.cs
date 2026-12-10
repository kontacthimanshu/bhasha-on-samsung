using AirLearning.Core.Primitives;
using AirLearning.Tv.Pipeline;
using AirLearning.Writing.Rendering;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using Timer = Tizen.NUI.Timer;

namespace AirLearning.Tv.Views;

/// <summary>
/// Trail overlay (T083), the primary renderer on Tizen API 8, which has no VectorGraphics.CanvasView
/// (research R8). The learner's actual path is rasterized incrementally on the CPU into a half-resolution
/// RGBA buffer and uploaded to a blended textured quad, only when something changed.
/// </summary>
internal sealed class RasterTrailView : View, ITrailSink
{
    private readonly RgbaSurfaceView _surface = new(blend: true);
    private readonly TrailRasterizer _raster;
    private readonly Timer _timer = new(16);

    public RasterTrailView(float width = 1920, float height = 1080, float thickness = 18f)
    {
        Size = new Size(width, height);
        _raster = new TrailRasterizer((int)(width / 2), (int)(height / 2), 0.5, thickness);
        _surface.Size = new Size(width, height);
        Add(_surface);
        _surface.Update(_raster.Pixels, _raster.Width, _raster.Height);
        _timer.Tick += (_, _) => { Flush(); return true; };
        _timer.Start();
    }

    private float _minX = float.MaxValue, _minY = float.MaxValue, _maxX = float.MinValue, _maxY = float.MinValue;

    public void SetColor(uint rgba) { _raster.Color = rgba; _raster.Redraw(); }

    /// <summary>
    /// Paints the trail straight into a camera frame (RGBA, already in display orientation): the scene's pixels under
    /// the letter are replaced by the ink. <paramref name="video"/> is where that frame is shown on screen.
    /// Only the area that has ink is scanned. UI thread only.
    /// </summary>
    public void PaintInto(byte[] rgba, int w, int h, RectF video)
    {
        if (_maxX < _minX || video.Width <= 0 || video.Height <= 0) return;
        var s = _raster.DisplayScale;
        var pad = _raster.Thickness;
        int rx0 = Math.Max(0, (int)((_minX - pad) * s)), ry0 = Math.Max(0, (int)((_minY - pad) * s));
        int rx1 = Math.Min(_raster.Width - 1, (int)((_maxX + pad) * s) + 1), ry1 = Math.Min(_raster.Height - 1, (int)((_maxY + pad) * s) + 1);
        var kx = w / video.Width;
        var ky = h / video.Height;
        var px = _raster.Pixels;
        for (var ry = ry0; ry <= ry1; ry++)
        {
            int fy0 = (int)((ry / s - video.Y) * ky), fy1 = Math.Max(fy0 + 1, (int)(((ry + 1) / s - video.Y) * ky));
            if (fy1 <= 0 || fy0 >= h) continue;
            for (var rx = rx0; rx <= rx1; rx++)
            {
                var ri = (ry * _raster.Width + rx) * 4;
                var a = px[ri + 3];
                if (a == 0) continue;
                int fx0 = (int)((rx / s - video.X) * kx), fx1 = Math.Max(fx0 + 1, (int)(((rx + 1) / s - video.X) * kx));
                if (fx1 <= 0 || fx0 >= w) continue;
                for (var fy = Math.Max(0, fy0); fy < Math.Min(h, fy1); fy++)
                    for (var fx = Math.Max(0, fx0); fx < Math.Min(w, fx1); fx++)
                    {
                        var i = (fy * w + fx) * 4;
                        rgba[i] = (byte)((px[ri] * a + rgba[i] * (255 - a)) / 255);
                        rgba[i + 1] = (byte)((px[ri + 1] * a + rgba[i + 1] * (255 - a)) / 255);
                        rgba[i + 2] = (byte)((px[ri + 2] * a + rgba[i + 2] * (255 - a)) / 255);
                    }
            }
        }
    }

    private void Flush()
    {
        if (_raster.TakeDirty() is null) return;
        _surface.Update(_raster.Pixels, _raster.Width, _raster.Height);
    }

    public void BeginStroke(int index) => _raster.BeginStroke(index);
    public void BreakSegment(int index) => _raster.BreakSegment(index);
    public void AddPoint(int index, Point2 display)
    {
        _raster.AddPoint(index, display);
        _minX = Math.Min(_minX, (float)display.X); _minY = Math.Min(_minY, (float)display.Y);
        _maxX = Math.Max(_maxX, (float)display.X); _maxY = Math.Max(_maxY, (float)display.Y);
    }

    public void RemoveStroke(int index) => _raster.RemoveStroke(index);

    public void Clear()
    {
        _raster.Clear();
        _minX = _minY = float.MaxValue;
        _maxX = _maxY = float.MinValue;
    }

    protected override void Dispose(DisposeTypes type)
    {
        _timer.Stop();
        _timer.Dispose();
        base.Dispose(type);
    }
}
