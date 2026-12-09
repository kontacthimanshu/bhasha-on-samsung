using AirLearning.Core.Primitives;
using AirLearning.Writing.Calibration;

namespace AirLearning.Writing.Tests;

public class WritingRegionCalibratorTests
{
    [Fact]
    public void Region_StaysInsideFrame_AndConfirmProducesMirroredCanvasTransform()
    {
        var c = new WritingRegionCalibrator();
        c.ProposeAroundHand(new Point2(0.95, 0.05), 0.1);
        Assert.True(c.Region.X >= 0 && c.Region.Right <= 1 + 1e-9 && c.Region.Y >= 0 && c.Region.Bottom <= 1 + 1e-9);
        for (var i = 0; i < 30; i++) c.Grow();
        Assert.True(c.Region.Height <= WritingRegionCalibrator.MaxSize + 1e-9);
        for (var i = 0; i < 60; i++) c.Shrink();
        Assert.True(c.Region.Height >= WritingRegionCalibrator.MinSize - 1e-9);
        c.Move(-5, -5);
        Assert.Equal(0, c.Region.X, 9);
        var t = c.Confirm();
        Assert.True(c.Confirmed);
        Assert.True(t.CameraFacesWriter);
        // Region's right edge in the camera image = the writer's left edge of the canvas.
        Assert.Equal(0, t.ToCanvas(new Point2(c.Region.Right, c.Region.Y)).X, 9);
    }

    [Fact]
    public void CentreLarge_ReplacesASmallOffCentreRegion_WithALargeCentredSquare()
    {
        var c = new WritingRegionCalibrator();
        c.Restore(new RectF(0.658, 0.146, 0.212, 0.376)); // the small, right-hand region saved on the test TV
        c.CentreLarge();
        Assert.Equal(WritingRegionCalibrator.LargeSize, c.Region.Height, 9);
        Assert.Equal(WritingRegionCalibrator.LargeSize / (16.0 / 9.0), c.Region.Width, 9); // square on screen
        Assert.Equal(0.5, c.Center.X, 9);
        Assert.Equal(0.5, c.Center.Y, 9);
        Assert.False(c.Confirmed);
    }
}
