namespace AirLearning.Core.Accessibility;

/// <summary>An sRGB colour (0..1 per channel) for platform-free accessibility checks.</summary>
public readonly record struct Rgb(double R, double G, double B)
{
    public static Rgb FromHex(uint rgb) => new(((rgb >> 16) & 0xFF) / 255.0, ((rgb >> 8) & 0xFF) / 255.0, (rgb & 0xFF) / 255.0);

    /// <summary>WCAG 2.x relative luminance.</summary>
    public double Luminance
    {
        get
        {
            static double L(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            return 0.2126 * L(R) + 0.7152 * L(G) + 0.0722 * L(B);
        }
    }

    /// <summary>WCAG contrast ratio (1..21).</summary>
    public static double Contrast(Rgb a, Rgb b)
    {
        double la = a.Luminance, lb = b.Luminance;
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }
}

/// <summary>
/// The TV colour palettes (T188, ui-interaction.md → Accessibility). Body text must reach ≥ 4.5:1 and
/// feedback text ≥ 7:1 against its background. The high-contrast palette reaches ≥ 7:1 everywhere.
/// Sizes are for 1080p: body ≥ 32 px, primary text ≥ 48 px.
/// </summary>
public sealed record AccessiblePalette(
    Rgb Background, Rgb Panel, Rgb Text, Rgb Muted, Rgb Accent, Rgb Button, Rgb ButtonText, Rgb FocusText, Rgb Warning, Rgb FeedbackText, Rgb FeedbackBackground)
{
    public const double BodyMinPx = 32, PrimaryMinPx = 48, BodyMinContrast = 4.5, FeedbackMinContrast = 7.0;

    public static AccessiblePalette Normal { get; } = new(
        Rgb.FromHex(0x121721), Rgb.FromHex(0x212938), Rgb.FromHex(0xF5F7FA), Rgb.FromHex(0xBFC9D9), Rgb.FromHex(0xFCC22E),
        Rgb.FromHex(0x38455C), Rgb.FromHex(0xFAFAFA), Rgb.FromHex(0x141419), Rgb.FromHex(0xFF8C73), Rgb.FromHex(0xF5F7FA), Rgb.FromHex(0x121721));

    public static AccessiblePalette HighContrast { get; } = new(
        Rgb.FromHex(0x000000), Rgb.FromHex(0x000000), Rgb.FromHex(0xFFFFFF), Rgb.FromHex(0xFFFFFF), Rgb.FromHex(0xFFE500),
        Rgb.FromHex(0x1A1A1A), Rgb.FromHex(0xFFFFFF), Rgb.FromHex(0x000000), Rgb.FromHex(0xFFB3A6), Rgb.FromHex(0xFFFFFF), Rgb.FromHex(0x000000));

    /// <summary>Pairs that must meet the body threshold (text on its background).</summary>
    public IEnumerable<(string Name, Rgb Fg, Rgb Bg, double Min)> RequiredPairs(bool highContrast)
    {
        var min = highContrast ? FeedbackMinContrast : BodyMinContrast;
        yield return ("text/background", Text, Background, min);
        yield return ("text/panel", Text, Panel, min);
        yield return ("muted/background", Muted, Background, min);
        yield return ("muted/panel", Muted, Panel, min);
        yield return ("button-text/button", ButtonText, Button, min);
        yield return ("focus-text/accent", FocusText, Accent, min);
        yield return ("warning/panel", Warning, Panel, min);
        yield return ("feedback", FeedbackText, FeedbackBackground, FeedbackMinContrast);
    }
}
