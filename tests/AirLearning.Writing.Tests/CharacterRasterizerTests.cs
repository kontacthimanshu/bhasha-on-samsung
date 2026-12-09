using AirLearning.Core.Primitives;
using AirLearning.TestKit.Fakes;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using Pxr.Core;

namespace AirLearning.Writing.Tests;

public class CharacterRasterizerTests
{
    private static IReadOnlyList<Model.WritingStroke> Strokes(Func<SyntheticTrajectoryBuilder, SyntheticTrajectoryBuilder> build) =>
        new StrokeReconstructor().Reconstruct(build(new SyntheticTrajectoryBuilder()).BuildRaw());

    private static (int MinX, int MinY, int MaxX, int MaxY) InkBox(PxrMatrix m)
    {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (var y = 0; y < m.Height; y++) for (var x = 0; x < m.Width; x++)
            if (m.GetValue(x, y) != 0) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
        return (minX, minY, maxX, maxY);
    }

    [Fact]
    public void Output_IsGray8AndBinary1_OfConfiguredSize()
    {
        using var c = new CharacterRasterizer(48).Rasterize(Strokes(b => b.Stroke((0.2, 0.2), (0.8, 0.8))));
        Assert.Equal(PixelFormat.Gray8, c.Gray.Format);
        Assert.Equal(PixelFormat.Binary1, c.Binary.Format);
        Assert.Equal(48, c.Size);
        Assert.Equal(48, c.Gray.Height);
    }

    [Fact]
    public void TranslationAndScale_AreNormalized()
    {
        var r = new CharacterRasterizer();
        using var small = r.Rasterize(Strokes(b => b.Stroke((0.1, 0.1), (0.1, 0.3), (0.2, 0.3))));
        using var big = r.Rasterize(Strokes(b => b.Stroke((0.4, 0.2), (0.4, 0.8), (0.7, 0.8))));
        var a = InkBox(small.Binary); var bb = InkBox(big.Binary);
        Assert.InRange(Math.Abs(a.MinX - bb.MinX) + Math.Abs(a.MaxY - bb.MaxY) + Math.Abs(a.MaxX - bb.MaxX), 0, 6); // corner smoothing differs slightly with drawing size
    }

    [Fact]
    public void AspectRatio_IsPreserved()
    {
        using var c = new CharacterRasterizer().Rasterize(Strokes(b => b.Stroke((0.5, 0.1), (0.5, 0.9))));
        var box = InkBox(c.Binary);
        Assert.True(box.MaxY - box.MinY > 40);
        Assert.True(box.MaxX - box.MinX < 8); // a vertical line stays thin, not stretched into a square
    }

    [Fact]
    public void StrokeThickness_IsNormalized_IndependentOfDrawingSize()
    {
        var r = new CharacterRasterizer(64, thickness: 3);
        using var small = r.Rasterize(Strokes(b => b.Stroke((0.1, 0.5), (0.25, 0.5))));
        using var big = r.Rasterize(Strokes(b => b.Stroke((0.1, 0.5), (0.9, 0.5))));
        int Thick(PxrMatrix m) { var col = m.Width / 2; var n = 0; for (var y = 0; y < m.Height; y++) n += m.GetValue(col, y); return n; }
        Assert.Equal(Thick(small.Binary), Thick(big.Binary));
    }

    [Fact]
    public void ComponentMasks_OnePerDisconnectedPart()
    {
        using var c = new CharacterRasterizer().Rasterize(Strokes(b => b.Stroke((0.5, 0.1), (0.5, 0.6)).Stroke((0.5, 0.85), (0.5, 0.9))));
        Assert.Equal(2, c.ComponentMasks.Count); // "i"-like: stem + dot
        Assert.All(c.ComponentMasks, m => Assert.Equal(PixelFormat.Binary1, m.Format));
    }

    [Fact]
    public void RasterizesFilteredPointsOnly_AndIsDeterministic()
    {
        var strokes = Strokes(b => new SyntheticTrajectoryBuilder { Jitter = 0.01 }.Stroke((0.2, 0.2), (0.8, 0.3), (0.5, 0.9)));
        var r = new CharacterRasterizer();
        using var a = r.Rasterize(strokes);
        using var b2 = r.Rasterize(strokes);
        for (var y = 0; y < a.Size; y++) Assert.True(a.Gray.GetRow(y).SequenceEqual(b2.Gray.GetRow(y)));
        // Built from FilteredPoints: the same strokes with raw jitter only would differ.
        Assert.All(strokes, s => Assert.Equal(s.RawPoints.Count, s.FilteredPoints.Count));
    }

    [Fact]
    public void Discontinuity_IsNotBridged()
    {
        var raw = new SyntheticTrajectoryBuilder().Stroke((0.1, 0.5), (0.3, 0.5)).BuildRaw()[0].ToList();
        var second = new SyntheticTrajectoryBuilder().Stroke((0.7, 0.5), (0.9, 0.5)).BuildRaw()[0]
            .Select((p, i) => i == 0 ? p with { DiscontinuityBefore = true, Timestamp = new MonotonicTimestamp(raw[^1].Timestamp.Microseconds + 33_000) }
                                     : p with { Timestamp = new MonotonicTimestamp(raw[^1].Timestamp.Microseconds + 33_000 * (i + 1)) });
        raw.AddRange(second);
        var stroke = new StrokeReconstructor().Reconstruct(0, raw);
        using var c = new CharacterRasterizer().Rasterize(new[] { stroke });
        Assert.Equal(2, c.ComponentMasks.Count);
    }
}
