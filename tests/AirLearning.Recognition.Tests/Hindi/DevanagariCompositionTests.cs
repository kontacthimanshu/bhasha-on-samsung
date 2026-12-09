using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Contracts;
using static AirLearning.Recognition.Tests.Hindi.HindiTestSupport;

namespace AirLearning.Recognition.Tests.Hindi;

public class DevanagariCompositionTests
{
    [Fact]
    public void Ka_Plus_I_IsStoredConsonantFirst_EvenThoughIIsDrawnOnTheLeft()
    {
        var ki = DevanagariComposer.Syllable("क", "\u093F");
        Assert.Equal("कि", ki);
        Assert.Equal(new[] { 0x0915, 0x093F }, ki.Select(c => (int)c));
        Assert.True(DevanagariComposer.IsPreBase("\u093F"));
        Assert.Equal("कि", Pack.Definition.Find("deva.ka+i")!.Unicode);
    }

    [Fact]
    public void Ksha_IsKa_Virama_Ssa()
    {
        Assert.Equal(new[] { 0x0915, 0x094D, 0x0937 }, Pack.Definition.Find("deva.ksha")!.Unicode.Select(c => (int)c));
        Assert.Equal("क्ष", DevanagariComposer.Conjunct("क", "ष"));
        Assert.Equal(new[] { "deva.ka", "deva.virama", "deva.ssa" }, Pack.Definition.Find("deva.ksha")!.Components);
    }

    [Fact]
    public void NasalSigns_AttachAfterTheVowelSign()
    {
        Assert.Equal("कां", DevanagariComposer.Syllable("क", "\u093E", "\u0902"));
        Assert.Equal(new[] { 0x0915, 0x093E, 0x0902 }, Pack.Definition.Find("deva.ka+aa+anusvara")!.Unicode.Select(c => (int)c));
        Assert.Equal("माँ", Pack.Definition.Find("deva.ma+aa+chandrabindu")!.Unicode);
        Assert.Equal("दुः", Pack.Definition.Find("deva.da+u+visarga")!.Unicode);
        Assert.Equal("अं", Pack.Definition.Find("deva.a+anusvara")!.Unicode);
        Assert.Throws<ArgumentException>(() => DevanagariComposer.Syllable("क", "\u0902"));
    }

    [Fact]
    public void ComposedStrings_AreNeverTruncatedToOneCodePoint()
    {
        var multi = Pack.Definition.Symbols.Where(s => s.Kind is SymbolKind.Combination or SymbolKind.Conjunct).ToList();
        Assert.NotEmpty(multi);
        Assert.All(multi, s => Assert.True(s.Unicode.Length >= 2, s.SymbolId));
        Assert.Equal("क्षि", Pack.ComposeUnicode(new[] { "deva.ksha", "deva.m.i" }));
    }

    [Fact]
    public void Inventory_HasVowelsConsonantsMatrasSignsDigits()
    {
        var d = Pack.Definition;
        Assert.Equal(11, d.Symbols.Count(s => s.Kind == SymbolKind.IndependentVowel));
        Assert.Equal(33, d.Symbols.Count(s => s.Kind == SymbolKind.Consonant));
        Assert.Equal(10, d.Symbols.Count(s => s.Kind == SymbolKind.DependentVowelSign));
        Assert.Equal(4, d.Symbols.Count(s => s.Kind == SymbolKind.Sign));
        Assert.Equal("०१२३४५६७८९", string.Concat(Pack.Digits.Symbols.Select(s => s.Unicode)));
        Assert.Equal("hi", new HindiLanguagePack().Definition.LanguageId);
    }
}
