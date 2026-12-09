using AirLearning.Tv.Theming;
using Tizen.NUI;

namespace AirLearning.Tv.Ui;

/// <summary>Colours and type sizes for a 1920×1080 TV viewed from a distance (ui-interaction.md → Accessibility). Colours follow <see cref="AccessibleTheme"/>.</summary>
internal static class Theme
{
    public static Color Background => AccessibleTheme.ToColor(AccessibleTheme.Palette.Background);
    public static Color Panel => AccessibleTheme.ToColor(AccessibleTheme.Palette.Panel, 0.94f);
    public static Color Text => AccessibleTheme.ToColor(AccessibleTheme.Palette.Text);
    public static Color Muted => AccessibleTheme.ToColor(AccessibleTheme.Palette.Muted);
    public static Color Accent => AccessibleTheme.ToColor(AccessibleTheme.Palette.Accent);   // focus
    public static Color Button => AccessibleTheme.ToColor(AccessibleTheme.Palette.Button);
    public static Color ButtonText => AccessibleTheme.ToColor(AccessibleTheme.Palette.ButtonText);
    public static Color FocusText => AccessibleTheme.ToColor(AccessibleTheme.Palette.FocusText);
    public static Color Warning => AccessibleTheme.ToColor(AccessibleTheme.Palette.Warning);
    public static readonly Color CameraOn = new(0.95f, 0.25f, 0.25f, 1f);

    /// <summary>Font family for Devanagari text (bundled in res/fonts).</summary>
    public const string DevanagariFont = "Noto Sans Devanagari";

    public const float Title = 64;
    public const float Heading = 48;
    public const float Body = 34;
    public const float Small = 32;
}
