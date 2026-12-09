using AirLearning.Core.Primitives;
using Pxr.Core;

namespace AirLearning.Vision.Preprocessing;

/// <summary>2-D affine map: (x, y) → (A·x + B·y + C, D·x + E·y + F).</summary>
public readonly record struct Affine2D(double A, double B, double C, double D, double E, double F)
{
    public Point2 Apply(Point2 p) => new(A * p.X + B * p.Y + C, D * p.X + E * p.Y + F);

    public Affine2D Inverse()
    {
        var det = A * E - B * D;
        if (Math.Abs(det) < 1e-12) throw new InvalidOperationException("Affine map is not invertible.");
        var ia = E / det; var ib = -B / det; var id = -D / det; var ie = A / det;
        return new Affine2D(ia, ib, -(ia * C + ib * F), id, ie, -(id * C + ie * F));
    }

    /// <summary>Square crop of side <paramref name="size"/> frame pixels centred at <paramref name="center"/>, rotated by
    /// <paramref name="rotation"/> radians, sampled into a <paramref name="tensorSize"/>² tensor. Maps tensor px → frame px.</summary>
    public static Affine2D CropToFrame(Point2 center, double size, double rotation, int tensorSize)
    {
        var s = size / tensorSize;
        var cos = Math.Cos(rotation) * s;
        var sin = Math.Sin(rotation) * s;
        var h = tensorSize / 2.0;
        // frame = center + R(r)·s·(u − h, v − h)
        return new Affine2D(cos, -sin, center.X - cos * h + sin * h, sin, cos, center.Y - sin * h - cos * h);
    }

    /// <summary>Letterboxes the whole frame into a square tensor. Maps tensor px → frame px.</summary>
    public static Affine2D LetterboxToFrame(int frameWidth, int frameHeight, int tensorSize)
    {
        var scale = (double)tensorSize / Math.Max(frameWidth, frameHeight);
        var padX = (tensorSize - frameWidth * scale) / 2;
        var padY = (tensorSize - frameHeight * scale) / 2;
        return new Affine2D(1 / scale, 0, -padX / scale, 0, 1 / scale, -padY / scale);
    }
}

/// <summary>
/// Samples a PXR source matrix into a model input tensor (T072): NHWC float RGB in [0, 1], bilinear,
/// zero outside the frame. Allocation-free: writes into the caller's buffer. The affine map is the
/// inverse mapping (tensor → frame), so model outputs map back to frame coordinates exactly.
/// </summary>
public static class FramePreprocessor
{
    public static void WarpToTensor(PxrMatrix source, Affine2D tensorToFrame, Span<float> tensor, int size)
    {
        if (source.Format is not (PixelFormat.Rgb24 or PixelFormat.Rgba32))
            throw new ArgumentException("Expected an Rgb24 or Rgba32 source matrix.", nameof(source));
        if (tensor.Length < size * size * 3) throw new ArgumentException("Tensor buffer too small.", nameof(tensor));
        var bpp = source.BytesPerPixel;
        var w = source.Width;
        var h = source.Height;
        const float inv = 1f / 255f;
        var o = 0;
        for (var v = 0; v < size; v++)
        {
            for (var u = 0; u < size; u++)
            {
                var p = tensorToFrame.Apply(new Point2(u + 0.5, v + 0.5));
                var fx = p.X - 0.5;
                var fy = p.Y - 0.5;
                var x0 = (int)Math.Floor(fx);
                var y0 = (int)Math.Floor(fy);
                if (x0 < -1 || y0 < -1 || x0 >= w || y0 >= h)
                {
                    tensor[o] = tensor[o + 1] = tensor[o + 2] = 0;
                    o += 3;
                    continue;
                }
                var ax = (float)(fx - x0);
                var ay = (float)(fy - y0);
                // T200: fetch each source row once per pixel (was 12 GetRow calls through a closure). Same math, same result.
                var hasTop = y0 >= 0;
                var hasBottom = y0 + 1 < h;
                var rowTop = hasTop ? source.GetRow(y0) : default;
                var rowBottom = hasBottom ? source.GetRow(y0 + 1) : default;
                var hasLeft = x0 >= 0;
                var hasRight = x0 + 1 < w;
                var il = x0 * bpp;
                var ir = il + bpp;
                for (var c = 0; c < 3; c++)
                {
                    float s00 = hasTop && hasLeft ? rowTop[il + c] : 0f;
                    float s10 = hasTop && hasRight ? rowTop[ir + c] : 0f;
                    float s01 = hasBottom && hasLeft ? rowBottom[il + c] : 0f;
                    float s11 = hasBottom && hasRight ? rowBottom[ir + c] : 0f;
                    var top = s00 * (1 - ax) + s10 * ax;
                    var bottom = s01 * (1 - ax) + s11 * ax;
                    tensor[o + c] = (top * (1 - ay) + bottom * ay) * inv;
                }
                o += 3;
            }
        }
    }
}
