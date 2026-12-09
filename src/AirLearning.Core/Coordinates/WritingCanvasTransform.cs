using AirLearning.Core.Primitives;

namespace AirLearning.Core.Coordinates;

/// <summary>
/// Maps NormalizedTracking (un-mirrored camera image, 0..1) into WritingCanvas space (0..1 of the
/// calibrated writing region, writer's perspective) (T024).
/// A camera facing the learner sees their writing reversed left-to-right, so when
/// <see cref="CameraFacesWriter"/> is true the x axis is flipped. Letters therefore keep their
/// orientation for recognition. Display mirroring never affects this transform.
/// </summary>
public sealed class WritingCanvasTransform
{
    public WritingCanvasTransform(RectF region, bool cameraFacesWriter = true)
    {
        if (region.IsEmpty) throw new ArgumentOutOfRangeException(nameof(region), "Writing region must not be empty.");
        Region = region;
        CameraFacesWriter = cameraFacesWriter;
    }

    /// <summary>Calibrated writing region in NormalizedTracking space.</summary>
    public RectF Region { get; }
    public bool CameraFacesWriter { get; }

    public static WritingCanvasTransform FullFrame(bool cameraFacesWriter = true) => new(RectF.Unit, cameraFacesWriter);

    public Point2 ToCanvas(Point2 normalized)
    {
        var u = (normalized.X - Region.X) / Region.Width;
        var v = (normalized.Y - Region.Y) / Region.Height;
        return new Point2(CameraFacesWriter ? 1 - u : u, v);
    }

    public Point2 ToNormalized(Point2 canvas)
    {
        var u = CameraFacesWriter ? 1 - canvas.X : canvas.X;
        return new Point2(Region.X + u * Region.Width, Region.Y + canvas.Y * Region.Height);
    }

    /// <summary>True when the point lies inside the calibrated region (0..1 on both canvas axes).</summary>
    public bool IsInside(Point2 normalized)
    {
        var c = ToCanvas(normalized);
        return c.X >= 0 && c.X <= 1 && c.Y >= 0 && c.Y <= 1;
    }
}
