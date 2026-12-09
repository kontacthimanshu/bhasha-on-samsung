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

    public void SetColor(uint rgba) { _raster.Color = rgba; _raster.Redraw(); }

    private void Flush()
    {
        if (_raster.TakeDirty() is null) return;
        _surface.Update(_raster.Pixels, _raster.Width, _raster.Height);
    }

    public void BeginStroke(int index) => _raster.BeginStroke(index);
    public void BreakSegment(int index) => _raster.BreakSegment(index);
    public void AddPoint(int index, Point2 display) => _raster.AddPoint(index, display);
    public void RemoveStroke(int index) => _raster.RemoveStroke(index);
    public void Clear() => _raster.Clear();

    protected override void Dispose(DisposeTypes type)
    {
        _timer.Stop();
        _timer.Dispose();
        base.Dispose(type);
    }
}
