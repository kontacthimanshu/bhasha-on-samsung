using AirLearning.Core.Primitives;
using AirLearning.Core.Privacy;
using Pxr.Core;

namespace AirLearning.Writing.Model;

public enum PointProvenance { Raw, Filtered }

/// <summary>One fingertip sample in WritingCanvas space (writer's perspective, 0..1).</summary>
[DataLifetime(DataLifetime.TransientAttempt)]
public readonly record struct TrajectoryPoint(
    Point2 Position,
    MonotonicTimestamp Timestamp,
    double Confidence,
    bool DiscontinuityBefore,
    PointProvenance Provenance,
    long SourceFrameSequence);

/// <summary>Geometry computed from the filtered points (never authored).</summary>
public sealed record StrokeGeometry(
    double Length,
    TimeSpan Duration,
    double MeanSpeed,
    IReadOnlyList<double> DirectionHistogram,
    RectF BoundingBox,
    bool Closed,
    int SelfIntersections);

/// <summary>
/// One pen-down … pen-up stroke. Raw and filtered points are both kept during active recognition
/// (FR-037). <see cref="SegmentStarts"/> marks tracking discontinuities; nothing is interpolated across them.
/// </summary>
[DataLifetime(DataLifetime.TransientAttempt)]
public sealed class WritingStroke
{
    public WritingStroke(int index, IReadOnlyList<TrajectoryPoint> rawPoints, IReadOnlyList<TrajectoryPoint> filteredPoints,
        IReadOnlyList<int> segmentStarts, StrokeGeometry geometry)
    {
        Index = index;
        RawPoints = rawPoints;
        FilteredPoints = filteredPoints;
        SegmentStarts = segmentStarts;
        Geometry = geometry;
    }

    public int Index { get; }
    public IReadOnlyList<TrajectoryPoint> RawPoints { get; }
    public IReadOnlyList<TrajectoryPoint> FilteredPoints { get; }
    /// <summary>Indices into <see cref="FilteredPoints"/> where a new continuous segment starts (always contains 0).</summary>
    public IReadOnlyList<int> SegmentStarts { get; }
    public StrokeGeometry Geometry { get; }
    public MonotonicTimestamp Start => FilteredPoints.Count > 0 ? FilteredPoints[0].Timestamp : default;
    public MonotonicTimestamp End => FilteredPoints.Count > 0 ? FilteredPoints[FilteredPoints.Count - 1].Timestamp : default;

    /// <summary>The continuous segments of filtered points.</summary>
    public IEnumerable<IReadOnlyList<Point2>> Segments()
    {
        for (var s = 0; s < SegmentStarts.Count; s++)
        {
            var from = SegmentStarts[s];
            var to = s + 1 < SegmentStarts.Count ? SegmentStarts[s + 1] : FilteredPoints.Count;
            var seg = new List<Point2>(to - from);
            for (var i = from; i < to; i++) seg.Add(FilteredPoints[i].Position);
            if (seg.Count > 0) yield return seg;
        }
    }
}

/// <summary>How strokes were normalized onto the canvas.</summary>
public sealed record CanvasNormalization(double Scale, Point2 Offset, bool AspectPreserved, double StrokeThickness);

/// <summary>
/// The rasterized PXR representation of an attempt (FR-006): a Gray8 anti-aliased matrix, a Binary1
/// thresholded matrix and per-component masks. Built from the child's filtered strokes only.
/// </summary>
[DataLifetime(DataLifetime.TransientAttempt)]
public sealed class CharacterCanvas : IDisposable
{
    public CharacterCanvas(PxrMatrix gray, PxrMatrix binary, IReadOnlyList<PxrMatrix> componentMasks, CanvasNormalization normalization, IReadOnlyList<int> strokeRefs)
    {
        Gray = gray;
        Binary = binary;
        ComponentMasks = componentMasks;
        Normalization = normalization;
        StrokeRefs = strokeRefs;
    }

    public PxrMatrix Gray { get; }
    public PxrMatrix Binary { get; }
    public IReadOnlyList<PxrMatrix> ComponentMasks { get; }
    public CanvasNormalization Normalization { get; }
    public IReadOnlyList<int> StrokeRefs { get; }
    public int Size => Binary.Width;

    public void Dispose()
    {
        Gray.Dispose();
        Binary.Dispose();
        foreach (var m in ComponentMasks) m.Dispose();
    }
}
