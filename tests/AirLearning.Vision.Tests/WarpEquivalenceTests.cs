using AirLearning.Core.Primitives;
using AirLearning.Vision.Preprocessing;
using Pxr.Core;

namespace AirLearning.Vision.Tests;

/// <summary>T200: the optimized warp gives exactly the reference bilinear result, including at borders.</summary>
public class WarpEquivalenceTests
{
    private static float[] Reference(PxrMatrix src, Affine2D map, int size)
    {
        var t = new float[size * size * 3];
        int w = src.Width, h = src.Height, bpp = src.BytesPerPixel, o = 0;
        for (var v = 0; v < size; v++)
            for (var u = 0; u < size; u++, o += 3)
            {
                var p = map.Apply(new Point2(u + 0.5, v + 0.5));
                double fx = p.X - 0.5, fy = p.Y - 0.5;
                int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
                if (x0 < -1 || y0 < -1 || x0 >= w || y0 >= h) continue;
                float ax = (float)(fx - x0), ay = (float)(fy - y0);
                for (var c = 0; c < 3; c++)
                {
                    float S(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0f : src.GetRow(y)[x * bpp + c];
                    var top = S(x0, y0) * (1 - ax) + S(x0 + 1, y0) * ax;
                    var bottom = S(x0, y0 + 1) * (1 - ax) + S(x0 + 1, y0 + 1) * ax;
                    t[o + c] = (top * (1 - ay) + bottom * ay) * (1f / 255f);
                }
            }
        return t;
    }

    [Theory]
    [InlineData(PixelFormat.Rgb24)]
    [InlineData(PixelFormat.Rgba32)]
    public void OptimizedWarp_EqualsReference(PixelFormat format)
    {
        using var src = PxrMatrix.Allocate(97, 61, format);
        var rng = new Random(9);
        for (var y = 0; y < src.Height; y++) rng.NextBytes(src.GetWritableRow(y));
        foreach (var map in new[]
        {
            Affine2D.LetterboxToFrame(97, 61, 64),
            Affine2D.CropToFrame(new Point2(10, 8), 50, 0.7, 48),   // runs off the top-left edge
            Affine2D.CropToFrame(new Point2(90, 58), 40, -1.2, 48), // runs off the bottom-right edge
        })
        {
            var size = map == Affine2D.LetterboxToFrame(97, 61, 64) ? 64 : 48;
            var actual = new float[size * size * 3];
            FramePreprocessor.WarpToTensor(src, map, actual, size);
            Assert.Equal(Reference(src, map, size), actual);
        }
    }
}
