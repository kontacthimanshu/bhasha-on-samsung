using AirLearning.Core.Primitives;

namespace AirLearning.Core.Coordinates;

public enum FitMode
{
    /// <summary>Show the whole cropped image; pad with bars (letterbox / pillarbox).</summary>
    Letterbox,
    /// <summary>Fill the viewport; overflow is clipped.</summary>
    Fill,
}

/// <summary>
/// Maps decoded-frame pixels to NUI display pixels: crop → scale → letterbox/fill → optional mirror (T024).
/// One instance is shared by the camera preview and the trail overlay so they always align (FR-021).
/// Mirroring is a display concern only; recognition uses <see cref="WritingCanvasTransform"/>.
/// </summary>
public sealed class DisplayTransform
{
    public DisplayTransform(int frameWidth, int frameHeight, RectF viewport, IntRect? crop = null,
        FitMode fit = FitMode.Letterbox, bool mirror = false)
    {
        if (frameWidth <= 0 || frameHeight <= 0) throw new ArgumentOutOfRangeException(nameof(frameWidth));
        if (viewport.IsEmpty) throw new ArgumentOutOfRangeException(nameof(viewport));
        var c = crop ?? new IntRect(0, 0, frameWidth, frameHeight);
        if (c.Width <= 0 || c.Height <= 0 || c.X < 0 || c.Y < 0 || c.Right > frameWidth || c.Bottom > frameHeight)
            throw new ArgumentOutOfRangeException(nameof(crop), "Crop must lie inside the frame.");

        FrameWidth = frameWidth;
        FrameHeight = frameHeight;
        Viewport = viewport;
        Crop = c;
        Fit = fit;
        Mirror = mirror;

        var sx = viewport.Width / c.Width;
        var sy = viewport.Height / c.Height;
        Scale = fit == FitMode.Letterbox ? Math.Min(sx, sy) : Math.Max(sx, sy);
        var w = c.Width * Scale;
        var h = c.Height * Scale;
        VideoRect = new RectF(viewport.X + (viewport.Width - w) / 2, viewport.Y + (viewport.Height - h) / 2, w, h);
    }

    public int FrameWidth { get; }
    public int FrameHeight { get; }
    public RectF Viewport { get; }
    public IntRect Crop { get; }
    public FitMode Fit { get; }
    public bool Mirror { get; }
    public double Scale { get; }

    /// <summary>Where the (cropped, scaled) video image is drawn in display pixels.</summary>
    public RectF VideoRect { get; }

    public DisplayTransform WithMirror(bool mirror) => new(FrameWidth, FrameHeight, Viewport, Crop, Fit, mirror);
    public DisplayTransform WithViewport(RectF viewport) => new(FrameWidth, FrameHeight, viewport, Crop, Fit, Mirror);

    public Point2 FrameToDisplay(Point2 framePx)
    {
        var x = (framePx.X - Crop.X) * Scale;
        var y = (framePx.Y - Crop.Y) * Scale;
        if (Mirror) x = VideoRect.Width - x;
        return new Point2(VideoRect.X + x, VideoRect.Y + y);
    }

    public Point2 DisplayToFrame(Point2 displayPx)
    {
        var x = displayPx.X - VideoRect.X;
        var y = displayPx.Y - VideoRect.Y;
        if (Mirror) x = VideoRect.Width - x;
        return new Point2(x / Scale + Crop.X, y / Scale + Crop.Y);
    }

    public Point2 NormalizedToDisplay(Point2 normalized) => FrameToDisplay(NormalizedToFrame(normalized));
    public Point2 DisplayToNormalized(Point2 displayPx) => FrameToNormalized(DisplayToFrame(displayPx));

    public Point2 NormalizedToFrame(Point2 n) => new(n.X * FrameWidth, n.Y * FrameHeight);
    public Point2 FrameToNormalized(Point2 f) => new(f.X / FrameWidth, f.Y / FrameHeight);

    /// <summary>True when the display point is on the visible video image (not on a letterbox bar).</summary>
    public bool IsOnVideo(Point2 displayPx) => VideoRect.Contains(displayPx) && Viewport.Contains(displayPx);
}
