using AirLearning.Capture;
using Pxr.Core;

namespace AirLearning.Capture.Tests;

public class FrameConversionTests
{
    [Fact]
    public void Bgr24_ToRgb24_PreservesEveryValueExactly_WithPaddedStride()
    {
        const int w = 5, h = 3, stride = 20;
        var bgr = new byte[stride * h];
        new Random(3).NextBytes(bgr);
        using var m = FrameConversion.FromBgr24(bgr, w, h, stride);
        Assert.Equal(PixelFormat.Rgb24, m.Format);
        Assert.True(m.IsReadOnly);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                Assert.Equal(bgr[y * stride + x * 3 + 2], m.GetValue(x, y, 0));
                Assert.Equal(bgr[y * stride + x * 3 + 1], m.GetValue(x, y, 1));
                Assert.Equal(bgr[y * stride + x * 3 + 0], m.GetValue(x, y, 2));
            }
    }
}
