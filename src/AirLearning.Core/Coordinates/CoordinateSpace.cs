namespace AirLearning.Core.Coordinates;

/// <summary>Coordinate spaces of data-model.md §8 (T024). See docs/coordinate-systems.md.</summary>
public enum CoordinateSpace
{
    /// <summary>Sensor pixels.</summary>
    CameraSensor,
    /// <summary>Frame pixels, top-left origin, after the orientation fix.</summary>
    DecodedFrame,
    /// <summary>PXR matrix indices (identical to DecodedFrame unless cropped).</summary>
    PxrPixel,
    /// <summary>0..1 × 0..1 of the decoded frame, un-mirrored.</summary>
    NormalizedTracking,
    /// <summary>Calibrated writing region, 0..1, writer's perspective.</summary>
    WritingCanvas,
    /// <summary>NUI screen pixels (1920×1080).</summary>
    NuiDisplay,
}
