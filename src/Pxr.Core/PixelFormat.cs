namespace Pxr.Core;

/// <summary>Pixel formats of the runtime PXR matrix (T018, Principle I).</summary>
public enum PixelFormat
{
    /// <summary>8-bit R, G, B.</summary>
    Rgb24,
    /// <summary>8-bit R, G, B, A.</summary>
    Rgba32,
    /// <summary>8-bit luminance.</summary>
    Gray8,
    /// <summary>
    /// Binary mask. The runtime layout stores one byte per pixel holding 0 or 1, so masks can be
    /// indexed like the other formats. The on-wire PXR encoding of binary data is defined only by
    /// the authoritative PXR specification (Pxr.Codec, DEP-001).
    /// </summary>
    Binary1,
}

/// <summary>Pixel ordering. Only top-left origin, row-major is used at runtime.</summary>
public enum PixelOrder
{
    RowMajorTopLeft,
}

public static class PixelFormatInfo
{
    public static int BytesPerPixel(this PixelFormat format) => format switch
    {
        PixelFormat.Rgb24 => 3,
        PixelFormat.Rgba32 => 4,
        PixelFormat.Gray8 => 1,
        PixelFormat.Binary1 => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown pixel format."),
    };
}
