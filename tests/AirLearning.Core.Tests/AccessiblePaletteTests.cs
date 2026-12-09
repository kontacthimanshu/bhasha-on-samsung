using AirLearning.Core.Accessibility;

namespace AirLearning.Core.Tests;

/// <summary>T188: both palettes meet their contrast thresholds.</summary>
public class AccessiblePaletteTests
{
    [Fact]
    public void ContrastFormula_MatchesWcagReferencePoints()
    {
        Assert.Equal(21, Rgb.Contrast(Rgb.FromHex(0x000000), Rgb.FromHex(0xFFFFFF)), 1);
        Assert.Equal(1, Rgb.Contrast(Rgb.FromHex(0x777777), Rgb.FromHex(0x777777)), 3);
        Assert.Equal(4.48, Rgb.Contrast(Rgb.FromHex(0x777777), Rgb.FromHex(0xFFFFFF)), 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Palette_MeetsThresholds(bool high)
    {
        var p = high ? AccessiblePalette.HighContrast : AccessiblePalette.Normal;
        foreach (var (name, fg, bg, min) in p.RequiredPairs(high))
            Assert.True(Rgb.Contrast(fg, bg) >= min, $"{(high ? "high-contrast" : "normal")} {name}: {Rgb.Contrast(fg, bg):0.00} < {min}");
    }
}
