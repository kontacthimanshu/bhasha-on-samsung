using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Numbers;
using static AirLearning.Recognition.Tests.Numbers.NumberTestSupport;

namespace AirLearning.Recognition.Tests.Numbers;

public class NumberAssemblerTests
{
    [Fact]
    public void OneThenFive_IsFifteen_AsOneNumber()
    {
        var r = Assemble(Number(15, "Latn"));
        Assert.Equal(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Equal(15, r.Number!.Value);
        Assert.Equal("15", r.Number.Text);
        Assert.Equal(new[] { "latn.digit.1", "latn.digit.5" }, r.Number.DigitSymbolIds);
    }

    [Fact]
    public void DevanagariFifteen_KeepsItsText_AndHasValue15()
    {
        var r = Assemble(Number(15, "Deva"));
        Assert.Equal(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Equal(15, r.Number!.Value);
        Assert.Equal("१५", r.Number.Text);
        Assert.Equal("Deva", r.Number.ScriptId);
    }

    [Theory]
    [InlineData("Latn", "100")]
    [InlineData("Deva", "१००")]
    public void Hundred_InBothScripts(string script, string text)
    {
        var r = Assemble(Number(100, script));
        Assert.Equal(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Equal(100, r.Number!.Value);
        Assert.Equal(text, r.Number.Text);
    }

    [Theory]
    [InlineData("Latn", "0")]
    [InlineData("Deva", "०")]
    public void Zero_IsZero(string script, string text)
    {
        var r = Assemble(Number(0, script));
        Assert.Equal(0, r.Number!.Value);
        Assert.Equal(text, r.Number.Text);
    }

    [Fact]
    public void OneHundredFive_IsOutOfRange_WithItsRealValue()
    {
        var r = Assemble(Number(105, "Latn"));
        Assert.Equal(RecognitionOutcome.OutOfRange, r.Outcome);
        Assert.Equal(105, r.Number!.Value); // never clipped to 100
    }

    [Fact]
    public void MixedScripts_AreUncertain()
    {
        var r = Assemble(Number(new[] { 1, 5 }, new[] { "Latn", "Deva" }));
        Assert.Equal(RecognitionOutcome.Uncertain, r.Outcome);
        Assert.Null(r.Number);
    }

    [Fact]
    public void LeadingZero_IsAccepted_AsItsValue()
    {
        var r = Assemble(Number(new[] { 0, 5 }, new[] { "Latn", "Latn" }));
        Assert.Equal(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Equal(5, r.Number!.Value);
        Assert.Equal("5", r.Number.Text);
    }

    [Fact]
    public void Text_NeverClamps()
    {
        Assert.Equal("१०५", DigitScripts.Text(105, "Deva"));
        Assert.Equal("105", DigitScripts.Text(105, "Latn"));
    }
}
