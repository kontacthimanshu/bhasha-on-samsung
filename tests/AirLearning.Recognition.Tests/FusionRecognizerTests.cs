using AirLearning.Recognition.Contracts;
using Xunit.Abstractions;

namespace AirLearning.Recognition.Tests;

public class FusionRecognizerTests
{
    private readonly ITestOutputHelper _out;
    public FusionRecognizerTests(ITestOutputHelper output) => _out = output;

    private void Log(string label, RecognitionResult r) =>
        _out.WriteLine($"{label}: {r.Outcome} " + string.Join(", ", r.Candidates.Take(3).Select(c => $"{c.SymbolId}={c.Score:0.000} (pc {c.Evidence["pointCloud"]:0.00}, ras {c.Evidence["raster"]:0.00})")));

    [Theory]
    [InlineData("t.L")] [InlineData("t.T")] [InlineData("t.N")] [InlineData("t.Z")] [InlineData("t.X")]
    [InlineData("t.V")] [InlineData("t.H")] [InlineData("t.O")] [InlineData("t.C")] [InlineData("t.8")]
    public void CleanVariants_AreAccepted_AsTheRightSymbol(string id)
    {
        foreach (var (scale, seed) in new[] { (0.5, 1), (0.8, 2), (1.0, 3) })
        {
            var r = SyntheticGlyphs.Recognize(SyntheticGlyphs.Variant(id, scale, dx: 0.05), seed: seed);
            Log($"{id}@{scale}", r);
            Assert.Equal(RecognitionOutcome.Accepted, r.Outcome);
            Assert.Equal(id, r.Character!.SymbolId);
        }
    }

    [Fact]
    public void Candidates_AreSortedByFusedScore()
    {
        var r = SyntheticGlyphs.Recognize(SyntheticGlyphs.Variant("t.H", 0.9));
        Assert.True(r.Candidates.Zip(r.Candidates.Skip(1), (a, b) => a.Score >= b.Score).All(x => x));
        Assert.All(r.Candidates, c => Assert.InRange(c.Score, 0, 1));
    }

    [Fact]
    public void Scribble_IsUnknown_NotForcedIntoAClass()
    {
        var rng = new Random(9);
        var scribble = new[] { Enumerable.Range(0, 40).Select(_ => (0.1 + rng.NextDouble() * 0.8, 0.1 + rng.NextDouble() * 0.8)).ToArray() };
        var r = SyntheticGlyphs.Recognize(scribble);
        Log("scribble", r);
        Assert.NotEqual(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Null(r.Character);
    }

    [Fact]
    public void BelowAcceptMin_IsUnknown_AndLowMargin_IsUncertain()
    {
        var glyph = SyntheticGlyphs.Variant("t.T", 0.9);
        var strict = RecognitionProfile.Default with { AcceptMin = 0.999 };
        Assert.Equal(RecognitionOutcome.Unknown, SyntheticGlyphs.Recognize(glyph, strict).Outcome);
        var narrow = RecognitionProfile.Default with { AcceptMin = 0.0, MarginMin = 0.99 };
        var r = SyntheticGlyphs.Recognize(glyph, narrow);
        Assert.Equal(RecognitionOutcome.Uncertain, r.Outcome);
        Assert.Null(r.Character);
    }

    [Fact]
    public void TinyOrTooShortDrawing_IsIncomplete()
    {
        var tiny = new[] { new[] { (0.5, 0.5), (0.51, 0.505) } };
        var r = SyntheticGlyphs.Recognize(tiny);
        Assert.Equal(RecognitionOutcome.Incomplete, r.Outcome);
        Assert.Empty(r.Candidates);
    }

    [Fact]
    public void Rotation_Within15Degrees_IsStillRecognized()
    {
        foreach (var id in new[] { "t.N", "t.L", "t.V" })
        {
            var r = SyntheticGlyphs.Recognize(SyntheticGlyphs.Variant(id, 0.9, rotateDeg: 10));
            Log($"{id}+10°", r);
            Assert.Equal(id, r.Character?.SymbolId);
        }
    }

    [Fact]
    public void A90DegreeRotatedN_IsNotNormalizedBackIntoN()
    {
        // N rotated 90° clockwise has the shape of Z: orientation is evidence, so it must not become "N".
        var r = SyntheticGlyphs.Recognize(SyntheticGlyphs.Variant("t.N", 0.9, rotateDeg: 90));
        Log("N+90°", r);
        Assert.NotEqual("t.N", r.Top?.SymbolId);
        Assert.False(r.Outcome == RecognitionOutcome.Accepted && r.Character!.SymbolId == "t.N");
        // …and a 90°-rotated Z is not normalized into N either.
        var z = SyntheticGlyphs.Recognize(SyntheticGlyphs.Variant("t.Z", 0.9, rotateDeg: 90));
        Log("Z+90°", z);
        Assert.False(z.Outcome == RecognitionOutcome.Accepted && z.Character!.SymbolId == "t.Z");
    }

    [Fact]
    public void Deterministic()
    {
        var g = SyntheticGlyphs.Variant("t.8", 0.7);
        var a = SyntheticGlyphs.Recognize(g);
        var b = SyntheticGlyphs.Recognize(g);
        Assert.Equal(a.Candidates.Select(c => (c.SymbolId, c.Score)), b.Candidates.Select(c => (c.SymbolId, c.Score)));
    }
}
