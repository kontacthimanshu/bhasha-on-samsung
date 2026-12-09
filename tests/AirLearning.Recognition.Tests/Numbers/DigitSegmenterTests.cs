using AirLearning.Recognition.Numbers;
using static AirLearning.Recognition.Tests.Numbers.NumberTestSupport;

namespace AirLearning.Recognition.Tests.Numbers;

public class DigitSegmenterTests
{
    private static readonly DigitSegmenter Seg = new();

    [Fact]
    public void Fifteen_WithNormalGap_IsTwoGroups() =>
        Assert.Equal(2, Seg.Segment(Strokes(Number(15, "Latn"))).Count);

    [Fact]
    public void OneWithFlagAndStem_IsOneGroup()
    {
        var one = new[] { new[] { (0.3, 0.25), (0.55, 0.05) }, new[] { (0.55, 0.05), (0.55, 0.95) } };
        Assert.Single(Seg.Segment(Strokes(one)));
    }

    [Fact]
    public void TouchingTen_IsSplitAtTheValley()
    {
        var g = Seg.Segment(Strokes(Number(new[] { 1, 0 }, new[] { "Latn", "Latn" }, gap: -0.05)));
        Assert.Equal(2, g.Count);
    }

    [Fact]
    public void ExtraWideGapInsideHundred_StillGivesThreeOrderedGroups()
    {
        var g = Seg.Segment(Strokes(Number(new[] { 1, 0, 0 }, new[] { "Latn", "Latn", "Latn" }, extraGaps: new[] { 0.0, 0.9, 0.0 })));
        Assert.Equal(3, g.Count);
        var xs = g.Select(x => DigitSegmenter.Box(x).X).ToList();
        Assert.Equal(xs.OrderBy(x => x), xs);
    }

    [Fact]
    public void MultiStrokeDevanagariFour_IsOneGroup() =>
        Assert.Single(Seg.Segment(Strokes(Number(4, "Deva"))));

    [Fact]
    public void Order_IsLeftToRight_RegardlessOfDrawingOrder()
    {
        var glyph = Number(15, "Latn");
        var a = Seg.Segment(Strokes(glyph)).Select(g => Math.Round(DigitSegmenter.Box(g).X, 2)).ToList();
        var b = Seg.Segment(Strokes(glyph, reverseOrder: true)).Select(g => Math.Round(DigitSegmenter.Box(g).X, 2)).ToList();
        Assert.Equal(a, b);
        Assert.True(a[0] < a[1]);
    }
}
