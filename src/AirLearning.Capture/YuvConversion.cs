using Pxr.Core;

namespace AirLearning.Capture;

/// <summary>
/// Decodes camera YUV preview buffers into Rgb24 PXR source matrices (direct TV path). This is the
/// decode step: the resulting RGB values are the decoded source pixels that PXR preserves exactly.
/// BT.601 limited-range integer coefficients.
/// </summary>
public static class YuvConversion
{
    public static PxrMatrix FromNv12(ReadOnlySpan<byte> y, ReadOnlySpan<byte> uv, int width, int height, bool nv21 = false)
    {
        var m = PxrMatrix.Allocate(width, height, PixelFormat.Rgb24,
            provenance: new Provenance(Guid.Empty, new TransformDescriptor("decode", nv21 ? "nv21->rgb24" : "nv12->rgb24")));
        for (var row = 0; row < height; row++)
        {
            var dst = m.GetWritableRow(row);
            var uvRow = (row >> 1) * width;
            for (var x = 0; x < width; x++)
            {
                var i = uvRow + (x & ~1);
                int u = uv[nv21 ? i + 1 : i], v = uv[nv21 ? i : i + 1];
                Store(dst, x, y[row * width + x], u, v);
            }
        }
        m.Freeze();
        return m;
    }

    public static PxrMatrix FromI420(ReadOnlySpan<byte> y, ReadOnlySpan<byte> u, ReadOnlySpan<byte> v, int width, int height)
    {
        var m = PxrMatrix.Allocate(width, height, PixelFormat.Rgb24,
            provenance: new Provenance(Guid.Empty, new TransformDescriptor("decode", "i420->rgb24")));
        var cw = (width + 1) / 2;
        for (var row = 0; row < height; row++)
        {
            var dst = m.GetWritableRow(row);
            for (var x = 0; x < width; x++)
            {
                var ci = (row >> 1) * cw + (x >> 1);
                Store(dst, x, y[row * width + x], u[ci], v[ci]);
            }
        }
        m.Freeze();
        return m;
    }

    private static void Store(Span<byte> dst, int x, int yv, int u, int v)
    {
        var c = yv - 16;
        var d = u - 128;
        var e = v - 128;
        dst[x * 3] = Clamp((298 * c + 409 * e + 128) >> 8);
        dst[x * 3 + 1] = Clamp((298 * c - 100 * d - 208 * e + 128) >> 8);
        dst[x * 3 + 2] = Clamp((298 * c + 516 * d + 128) >> 8);
    }

    private static byte Clamp(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
}
