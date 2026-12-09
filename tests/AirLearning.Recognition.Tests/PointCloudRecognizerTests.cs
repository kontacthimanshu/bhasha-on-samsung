using AirLearning.Core.Primitives;
using AirLearning.Recognition.Stroke;

namespace AirLearning.Recognition.Tests;

public class PointCloudRecognizerTests
{
    private static IReadOnlyList<IReadOnlyList<Point2>> Pts((double, double)[][] g) =>
        SyntheticGlyphs.Strokes(g).SelectMany(s => s.Segments()).ToList();

    [Theory]
    [InlineData("t.T")]
    [InlineData("t.H")]
    [InlineData("t.X")]
    [InlineData("t.8")]
    public void StrokeDirectionOrderAndScale_DoNotChangeTheTopCandidate(string id)
    {
        var r = SyntheticGlyphs.Templates.BuildPointCloud();
        foreach (var scale in new[] { 0.4, 0.7, 1.0 })
            foreach (var (dir, order) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                var top = r.Score(Pts(SyntheticGlyphs.Variant(id, scale, reverseDirection: dir, reverseOrder: order)), 15)[0];
                Assert.Equal(id, top.SymbolId);
            }
    }

    [Fact]
    public void Output_IsDeterministic()
    {
        var r = SyntheticGlyphs.Templates.BuildPointCloud();
        var g = Pts(SyntheticGlyphs.Variant("t.N", 0.8));
        Assert.Equal(r.Score(g, 15), r.Score(g, 15));
    }
}
