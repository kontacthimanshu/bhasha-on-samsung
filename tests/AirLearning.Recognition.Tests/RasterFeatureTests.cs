using AirLearning.Recognition.Raster;
using Pxr.Core;

namespace AirLearning.Recognition.Tests;

public class RasterFeatureTests
{
    private static PxrMatrix Bitmap(params string[] rows)
    {
        var m = PxrMatrix.Allocate(rows[0].Length, rows.Length, PixelFormat.Binary1);
        for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++) m.GetWritableRow(y)[x] = rows[y][x] == '#' ? (byte)1 : (byte)0;
        m.Freeze();
        return m;
    }

    [Fact]
    public void Holes_O_Is1_Eight_Is2_C_Is0()
    {
        using var o = Bitmap(".....", ".###.", ".#.#.", ".###.", ".....");
        using var eight = Bitmap(".....", ".###.", ".#.#.", ".###.", ".#.#.", ".###.", ".....");
        using var c = Bitmap(".....", ".###.", ".#...", ".###.", ".....");
        Assert.Equal(1, RasterFeatures.Holes(o));
        Assert.Equal(2, RasterFeatures.Holes(eight));
        Assert.Equal(0, RasterFeatures.Holes(c));
    }

    [Fact]
    public void ConnectedComponents_CountsSeparateInk()
    {
        using var m = Bitmap("#...#", "#...#", ".....", "..#..");
        Assert.Equal(3, RasterFeatures.ConnectedComponents(m));
    }

    [Fact]
    public void Zoning_MeasuresDensityPerCell()
    {
        using var m = Bitmap("##..", "##..", "....", "....");
        var z = RasterFeatures.Zoning(m, 2);
        Assert.Equal(new[] { 1.0, 0, 0, 0 }, z);
    }

    [Fact]
    public void ChainCode_HorizontalLine_IsHorizontal()
    {
        using var m = Bitmap("......", ".####.", "......");
        var h = RasterFeatures.ChainCodeHistogram(m);
        Assert.Equal(0.5, h[0], 6);
        Assert.Equal(0.5, h[4], 6);
        Assert.Equal(1.0, h.Sum(), 6);
    }

    [Fact]
    public void Skeleton_OfAThickPlus_HasFourEndpointsAndAJunction()
    {
        var rows = new string[15];
        for (var y = 0; y < 15; y++)
            rows[y] = new string(Enumerable.Range(0, 15).Select(x => (x >= 6 && x <= 8) || (y >= 6 && y <= 8) ? (x is > 0 and < 14 && y is > 0 and < 14 ? '#' : '.') : '.').ToArray());
        using var plus = Bitmap(rows);
        using var sk = RasterFeatures.Skeletonize(plus);
        var t = RasterFeatures.Topology(sk);
        Assert.Equal(4, t.Endpoints);
        Assert.True(t.Junctions >= 1);
        Assert.True(t.Pixels < 60);
    }

    [Fact]
    public void Skeleton_OfAThickBar_IsAThinLine()
    {
        using var bar = Bitmap("..........", ".########.", ".########.", ".########.", "..........");
        using var sk = RasterFeatures.Skeletonize(bar);
        var t = RasterFeatures.Topology(sk);
        Assert.Equal(2, t.Endpoints);
        Assert.Equal(0, t.Junctions);
    }
}
