using AirLearning.Core.Coordinates;
using AirLearning.Core.Primitives;

namespace AirLearning.Writing.Calibration;

/// <summary>
/// Calibrates the writing region (T081). By default the region is a comfortable square around the
/// learner's hand, within arm reach and never above the head. The parent can grow, shrink or move it
/// with the remote before confirming. The result is a <see cref="WritingCanvasTransform"/> that
/// includes writer's-perspective mirroring.
/// </summary>
public sealed class WritingRegionCalibrator
{
    public const double MinSize = 0.15;
    public const double MaxSize = 0.9;

    public WritingRegionCalibrator(double frameAspect = 16.0 / 9.0, bool cameraFacesWriter = true)
    {
        FrameAspect = frameAspect;
        CameraFacesWriter = cameraFacesWriter;
        Region = Square(new Point2(0.5, 0.5), 0.55);
    }

    public double FrameAspect { get; }
    public bool CameraFacesWriter { get; }
    /// <summary>Current region in NormalizedTracking space.</summary>
    public RectF Region { get; private set; }
    public bool Confirmed { get; private set; }

    /// <summary>A region that is square on screen: height h (normalized) and width h / aspect.</summary>
    private RectF Square(Point2 center, double height)
    {
        height = Math.Max(MinSize, Math.Min(MaxSize, height));
        var width = Math.Min(1, height / FrameAspect);
        return Clamp(new RectF(center.X - width / 2, center.Y - height / 2, width, height));
    }

    private static RectF Clamp(RectF r)
    {
        var x = Math.Max(0, Math.Min(1 - r.Width, r.X));
        var y = Math.Max(0, Math.Min(1 - r.Height, r.Y));
        return new RectF(x, y, r.Width, r.Height);
    }

    /// <summary>Proposes a region centred slightly above the hand, sized relative to the hand.</summary>
    public void ProposeAroundHand(Point2 handCenter, double handScale)
    {
        Confirmed = false;
        var size = Math.Max(MinSize, Math.Min(MaxSize, handScale * 5.0));
        Region = Square(new Point2(handCenter.X, handCenter.Y - size * 0.2), size);
    }

    /// <summary>Height of the centred region <see cref="CentreLarge"/> gives: large enough to write comfortably.</summary>
    public const double LargeSize = 0.8;

    /// <summary>Resets the region to a large square in the middle of the frame (the parent's one-key reset).</summary>
    public void CentreLarge() { Confirmed = false; Region = Square(new Point2(0.5, 0.5), LargeSize); }

    public void Grow(double factor = 1.1) { Confirmed = false; Region = Square(Center, Region.Height * factor); }
    public void Shrink(double factor = 1.1) { Confirmed = false; Region = Square(Center, Region.Height / factor); }

    public void Move(double dx, double dy)
    {
        Confirmed = false;
        Region = Clamp(new RectF(Region.X + dx, Region.Y + dy, Region.Width, Region.Height));
    }

    /// <summary>Restores a previously confirmed region (clamped like any other change, not yet confirmed).</summary>
    public void Restore(RectF region) { Confirmed = false; Region = Square(new Point2(region.X + region.Width / 2, region.Y + region.Height / 2), region.Height); }

    public Point2 Center => new(Region.X + Region.Width / 2, Region.Y + Region.Height / 2);

    public WritingCanvasTransform Confirm()
    {
        Confirmed = true;
        return new WritingCanvasTransform(Region, CameraFacesWriter);
    }
}
