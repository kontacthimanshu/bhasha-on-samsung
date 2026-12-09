using System.Buffers;
using Pxr.Core;

namespace AirLearning.Capture;

/// <summary>Exact conversions from decoder output into PXR source matrices (Principle I: no value changes).</summary>
public static class FrameConversion
{
    /// <summary>Reorders BGR24 decoder output into an Rgb24 PXR matrix. Values are copied exactly.</summary>
    public static PxrMatrix FromBgr24(ReadOnlySpan<byte> bgr, int width, int height, int sourceStride, ArrayPool<byte>? pool = null)
    {
        if (sourceStride < width * 3) throw new ArgumentOutOfRangeException(nameof(sourceStride));
        if (bgr.Length < (height - 1) * sourceStride + width * 3) throw new ArgumentException("Source buffer too small.", nameof(bgr));
        var m = PxrMatrix.Allocate(width, height, PixelFormat.Rgb24, pool: pool,
            provenance: new Provenance(Guid.Empty, new TransformDescriptor("decode", "bgr24->rgb24")));
        for (var y = 0; y < height; y++)
        {
            var src = bgr.Slice(y * sourceStride, width * 3);
            var dst = m.GetWritableRow(y);
            for (var x = 0; x < width * 3; x += 3)
            {
                dst[x] = src[x + 2];
                dst[x + 1] = src[x + 1];
                dst[x + 2] = src[x];
            }
        }
        m.Freeze();
        return m;
    }
}
