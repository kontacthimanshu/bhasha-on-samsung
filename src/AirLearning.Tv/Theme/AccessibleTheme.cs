using AirLearning.Core.Accessibility;
using Tizen.NUI;

namespace AirLearning.Tv.Theming;

/// <summary>
/// The active palette and remote-key remapping for the TV (T188). Colours come from the
/// contrast-tested <see cref="AccessiblePalette"/> (normal or high-contrast). Screens built after
/// a switch use the new palette. Indicators always pair an icon or text with colour.
/// A parent can remap remote keys, for example to swap Left (undo) and Right for a left-handed helper.
/// </summary>
internal static class AccessibleTheme
{
    private static readonly Dictionary<string, string> s_keyMap = new();

    public static AccessiblePalette Palette { get; private set; } = AccessiblePalette.Normal;
    public static bool HighContrast { get; private set; }

    public static void Apply(bool highContrast)
    {
        HighContrast = highContrast;
        Palette = highContrast ? AccessiblePalette.HighContrast : AccessiblePalette.Normal;
    }

    public static Color ToColor(Rgb c, float alpha = 1f) => new((float)c.R, (float)c.G, (float)c.B, alpha);

    /// <summary>Maps a pressed key to the key the app should act on.</summary>
    public static string Remap(string key) => s_keyMap.TryGetValue(key, out var to) ? to : key;

    public static void SetRemap(IReadOnlyDictionary<string, string> map)
    {
        s_keyMap.Clear();
        foreach (var (from, to) in map) s_keyMap[from] = to;
    }
}
