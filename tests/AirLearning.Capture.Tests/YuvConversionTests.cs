using AirLearning.Capture;

namespace AirLearning.Capture.Tests;

public class YuvConversionTests
{
    [Theory]
    [InlineData(16, 128, 128, 0, 0, 0)]        // black
    [InlineData(235, 128, 128, 255, 255, 255)] // white
    [InlineData(81, 90, 240, 255, 0, 0)]       // red (BT.601)
    public void Nv12_DecodesReferenceColours(byte y, byte u, byte v, int r, int g, int b)
    {
        var yPlane = Enumerable.Repeat(y, 4 * 2).ToArray();
        var uv = new byte[] { u, v, u, v };
        using var m = YuvConversion.FromNv12(yPlane, uv, 4, 2);
        Assert.InRange(m.GetValue(1, 1, 0), r - 2, r + 2);
        Assert.InRange(m.GetValue(1, 1, 1), g - 2, g + 2);
        Assert.InRange(m.GetValue(1, 1, 2), b - 2, b + 2);
    }

    [Fact]
    public void I420_And_Nv12_Agree()
    {
        var rng = new Random(5);
        var y = new byte[8 * 4]; rng.NextBytes(y);
        var u = new byte[4 * 2]; rng.NextBytes(u);
        var v = new byte[4 * 2]; rng.NextBytes(v);
        var uv = new byte[u.Length * 2];
        for (var i = 0; i < u.Length; i++) { uv[2 * i] = u[i]; uv[2 * i + 1] = v[i]; }
        using var a = YuvConversion.FromI420(y, u, v, 8, 4);
        using var b = YuvConversion.FromNv12(y, uv, 8, 4);
        for (var row = 0; row < 4; row++) Assert.True(a.GetRow(row).SequenceEqual(b.GetRow(row)));
    }
}
