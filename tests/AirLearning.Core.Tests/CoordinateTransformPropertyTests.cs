using AirLearning.Core.Coordinates;
using AirLearning.Core.Primitives;
using FsCheck;
using FsCheck.Xunit;

namespace AirLearning.Core.Tests;

/// <summary>T016 — property tests for the coordinate transforms (data-model.md §8).</summary>
public class CoordinateTransformPropertyTests
{
    private const double Eps = 1e-6;

    private static double Unit(int v) => (Math.Abs(v % 10_000)) / 10_000.0;

    private static DisplayTransform MakeDisplay(int a, int b, int c, bool mirror, bool fill)
    {
        var fw = 160 + Math.Abs(a % 1800);
        var fh = 120 + Math.Abs(b % 1000);
        var cx = Math.Abs(c % (fw / 4));
        var cy = Math.Abs(c % (fh / 4));
        var crop = new IntRect(cx, cy, fw - 2 * cx, fh - 2 * cy);
        return new DisplayTransform(fw, fh, new RectF(0, 0, 1920, 1080), crop, fill ? FitMode.Fill : FitMode.Letterbox, mirror);
    }

    [Property(MaxTest = 300)]
    public bool FrameToNormalizedToCanvasAndBack_RoundTrips(int a, int b, int c, int px, int py, int rx, int ry, bool facesWriter, bool mirror, bool fill)
    {
        var display = MakeDisplay(a, b, c, mirror, fill);
        var region = new RectF(Unit(rx) * 0.5, Unit(ry) * 0.5, 0.25 + Unit(rx + 7) * 0.5, 0.25 + Unit(ry + 3) * 0.5);
        var canvasT = new WritingCanvasTransform(region, facesWriter);
        var frame = new Point2(Unit(px) * display.FrameWidth, Unit(py) * display.FrameHeight);

        var n = display.FrameToNormalized(frame);
        var canvas = canvasT.ToCanvas(n);
        var n2 = canvasT.ToNormalized(canvas);
        var shown = display.NormalizedToDisplay(n2);
        var back = display.DisplayToFrame(shown);

        return Math.Abs(back.X - frame.X) < Eps * display.FrameWidth && Math.Abs(back.Y - frame.Y) < Eps * display.FrameHeight;
    }

    [Property(MaxTest = 300)]
    public bool DisplayMirroring_NeverChangesWritingCanvasCoordinates(int a, int b, int c, int px, int py, bool fill)
    {
        var plain = MakeDisplay(a, b, c, mirror: false, fill);
        var mirrored = plain.WithMirror(true);
        var canvasT = WritingCanvasTransform.FullFrame();
        var displayPoint = plain.NormalizedToDisplay(new Point2(Unit(px), Unit(py)));

        // The same physical fingertip: recover it through each display and map to the canvas.
        var viaPlain = canvasT.ToCanvas(plain.DisplayToNormalized(displayPoint));
        var mirroredPoint = mirrored.NormalizedToDisplay(plain.DisplayToNormalized(displayPoint));
        var viaMirrored = canvasT.ToCanvas(mirrored.DisplayToNormalized(mirroredPoint));
        return Math.Abs(viaPlain.X - viaMirrored.X) < Eps && Math.Abs(viaPlain.Y - viaMirrored.Y) < Eps;
    }

    [Property(MaxTest = 300)]
    public bool VideoAndTrail_ShareOneMapping(int a, int b, int c, int px, int py, bool mirror, bool fill)
    {
        // The trail maps NormalizedTracking points; the video maps frame pixels. Same transform → same pixel.
        var display = MakeDisplay(a, b, c, mirror, fill);
        var n = new Point2(Unit(px), Unit(py));
        var viaTrail = display.NormalizedToDisplay(n);
        var viaVideo = display.FrameToDisplay(new Point2(n.X * display.FrameWidth, n.Y * display.FrameHeight));
        return Math.Abs(viaTrail.X - viaVideo.X) < Eps && Math.Abs(viaTrail.Y - viaVideo.Y) < Eps;
    }

    [Fact]
    public void Letterbox_CentersAndPreservesAspect()
    {
        var t = new DisplayTransform(640, 480, new RectF(0, 0, 1920, 1080));
        Assert.Equal(2.25, t.Scale, 6);
        Assert.Equal(new RectF(240, 0, 1440, 1080), t.VideoRect);
        Assert.Equal(new Point2(240, 0), t.FrameToDisplay(new Point2(0, 0)));
    }

    [Fact]
    public void Mirror_FlipsHorizontallyInsideTheVideoRect()
    {
        var t = new DisplayTransform(640, 480, new RectF(0, 0, 1920, 1080), mirror: true);
        Assert.Equal(new Point2(1680, 0), t.FrameToDisplay(new Point2(0, 0)));
    }

    [Fact]
    public void CameraFacingWriter_FlipsCanvasX_SoLettersAreNotReversed()
    {
        // A learner writing left→right moves toward the camera image's left edge (smaller x).
        var t = WritingCanvasTransform.FullFrame(cameraFacesWriter: true);
        var start = t.ToCanvas(new Point2(0.8, 0.5));
        var end = t.ToCanvas(new Point2(0.2, 0.5));
        Assert.True(end.X > start.X);
    }
}
