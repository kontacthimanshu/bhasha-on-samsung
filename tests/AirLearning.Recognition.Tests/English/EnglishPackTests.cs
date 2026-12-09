using AirLearning.Languages.English;
using AirLearning.Recognition.Contracts;
using AirLearning.TestKit.Fakes;
using static AirLearning.Recognition.Tests.English.EnglishTestSupport;

namespace AirLearning.Recognition.Tests.English;

public class EnglishPackTests
{
    [Fact]
    public void Has52Letters_WithCasePreserved_AndTenDigits()
    {
        var letters = Pack.Letters.Symbols;
        Assert.Equal(52, letters.Count);
        Assert.Equal(52, letters.Select(s => s.SymbolId).Distinct().Count());
        Assert.Contains(letters, s => s.SymbolId == "latn.A" && s.Unicode == "A");
        Assert.Contains(letters, s => s.SymbolId == "latn.a" && s.Unicode == "a");
        Assert.All(letters, s => Assert.Equal(s.SymbolId[^1].ToString(), s.Unicode));
        Assert.Equal(10, Pack.Digits.Symbols.Count);
        Assert.Equal(WritingDirection.LeftToRight, Pack.Definition.Direction);
    }

    [Fact]
    public void EveryLetterAndDigit_HasAtLeastOneTemplate()
    {
        var withTemplates = Pack.Templates.Select(t => t.SymbolId).ToHashSet();
        Assert.All(Pack.Definition.Symbols, s => Assert.Contains(s.SymbolId, withTemplates));
    }

    [Fact]
    public void ComposeUnicode_KeepsCase()
    {
        Assert.Equal("cAt", Pack.ComposeUnicode(new[] { "latn.c", "latn.A", "latn.t" }));
        Assert.Throws<ArgumentException>(() => Pack.ComposeUnicode(new[] { "deva.ka" }));
    }

    [Theory]
    [InlineData("latn.a")] [InlineData("latn.b")] [InlineData("latn.d")] [InlineData("latn.h")] [InlineData("latn.g")]
    [InlineData("latn.r")] [InlineData("latn.n")] [InlineData("latn.t")] [InlineData("latn.e")] [InlineData("latn.y")]
    public void LowercaseLetters_AreNeverAutoUppercased(string id)
    {
        var t = Pack.Templates.First(x => x.SymbolId == id);
        var r = Recognize(SyntheticVariants(t, 1, 5).First());
        Assert.NotEqual(RecognitionOutcome.Accepted == r.Outcome ? id.ToUpperInvariant().Replace("LATN.", "latn.") : "-", r.Character?.SymbolId);
        Assert.Equal(id, r.Top?.SymbolId);
    }

    [Fact]
    public void AVerticalLine_IsUncertain_Among_l_I_1()
    {
        var r = Recognize(new SyntheticTrajectoryBuilder { Jitter = 0.003 }.Stroke((0.5, 0.15), (0.5, 0.85)).BuildRaw());
        Assert.NotEqual(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Contains(r.Candidates.Take(3).Select(c => c.SymbolId), id => id is "latn.l" or "latn.I" or "latn.digit.1");
    }

    [Fact]
    public void ACircle_IsUncertain_Among_O_o_0()
    {
        var r = Recognize(new SyntheticTrajectoryBuilder { Jitter = 0.003 }.Arc(0.5, 0.5, 0.25, 0.36, -90, -450, 40) /* between the O and 0 proportions */.BuildRaw());
        Assert.NotEqual(RecognitionOutcome.Accepted, r.Outcome);
        Assert.Contains(r.Candidates.Take(3).Select(c => c.SymbolId), id => id is "latn.O" or "latn.o" or "latn.digit.0");
    }

    [Fact]
    public void InAlphabetMode_DigitsAreNotCandidates()
    {
        var r = Recognize(new SyntheticTrajectoryBuilder().Stroke((0.5, 0.15), (0.5, 0.85)).BuildRaw(), Pack.Letters);
        Assert.DoesNotContain(r.Candidates, c => c.SymbolId.StartsWith("latn.digit", StringComparison.Ordinal));
    }

    [Fact]
    public void LanguagePack_IsEnglish()
    {
        var p = new EnglishLanguagePack();
        Assert.Equal("en", p.Definition.LanguageId);
        Assert.Equal(new[] { "en-IN", "en-US" }, p.Definition.Locales);
        Assert.Equal("content/en", p.ContentPackagePath);
    }
}
