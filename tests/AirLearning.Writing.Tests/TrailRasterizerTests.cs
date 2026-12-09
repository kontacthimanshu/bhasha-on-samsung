using AirLearning.Core.Primitives;
using AirLearning.Writing.Rendering;

namespace AirLearning.Writing.Tests;

public class TrailRasterizerTests
{
    [Fact]
    public void Segment_IsDrawn_AlongThePath_AndNotElsewhere()
    {
        var r = new TrailRasterizer(200, 100, 1.0, thickness: 6);
        r.AddPoint(0, new Point2(20, 50));
        r.AddPoint(0, new Point2(180, 50));
        Assert.Equal(255, r.AlphaAt(100, 50));
        Assert.Equal(0, r.AlphaAt(100, 60));
        Assert.NotNull(r.TakeDirty());
        Assert.Null(r.TakeDirty());
    }

    [Fact]
    public void Discontinuity_IsNotBridged()
    {
        var r = new TrailRasterizer(200, 100, 1.0, thickness: 4);
        r.AddPoint(0, new Point2(10, 50));
        r.AddPoint(0, new Point2(50, 50));
        r.BreakSegment(0);
        r.AddPoint(0, new Point2(150, 50));
        r.AddPoint(0, new Point2(190, 50));
        Assert.Equal(0, r.AlphaAt(100, 50));
    }

    [Fact]
    public void RemoveStroke_ErasesOnlyThatStroke()
    {
        var r = new TrailRasterizer(200, 100, 1.0, thickness: 4);
        r.AddPoint(0, new Point2(10, 20)); r.AddPoint(0, new Point2(190, 20));
        r.AddPoint(1, new Point2(10, 80)); r.AddPoint(1, new Point2(190, 80));
        r.RemoveStroke(1);
        Assert.Equal(255, r.AlphaAt(100, 20));
        Assert.Equal(0, r.AlphaAt(100, 80));
        Assert.Equal(1, r.StrokeCount);
    }

    [Fact]
    public void DisplayScale_MapsDisplayPixelsIntoBuffer()
    {
        var r = new TrailRasterizer(960, 540, 0.5, thickness: 10);
        r.AddPoint(0, new Point2(1000, 600));
        Assert.Equal(255, r.AlphaAt(500, 300));
    }
}
