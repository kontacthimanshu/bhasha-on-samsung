using System.Text.RegularExpressions;

namespace AirLearning.Architecture.Tests;

/// <summary>
/// The TV app compiles against TizenFX API 8 so one package runs on Tizen 6.5–8.0+ TVs. Some TizenFX members
/// changed their binary signature after API 8. Calling one directly compiles, then crashes on newer TVs with
/// MissingMethodException. That happened on the owner's Tizen 8.0 Q60C on 2026-12-09:
/// View.set_CornerRadius(Single) does not exist in API 9+, where the property is a Vector4.
/// Such members go through Ui/NuiCompat.cs only.
/// </summary>
public class TizenApiCompatibilityTests
{
    private static readonly string TvDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "AirLearning.Tv"));

    /// <summary>Members whose signature differs between API 8 and the TV's newer runtime, and their safe replacement.</summary>
    private static readonly (string Member, string UseInstead)[] SignatureChanged =
    {
        ("CornerRadius", ".Rounded(radius) from Ui/NuiCompat.cs"),
    };

    [Fact]
    public void TvApp_UsesSignatureChangedMembersOnlyThroughNuiCompat()
    {
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(TvDir, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                Path.GetFileName(file) == "NuiCompat.cs") continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var code = lines[i].Split("//")[0];
                foreach (var (member, useInstead) in SignatureChanged)
                    if (Regex.IsMatch(code, $@"\b{member}\b"))
                        offenders.Add($"{Path.GetRelativePath(TvDir, file)}:{i + 1} uses {member}; use {useInstead}");
            }
        }
        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    /// DALi on the Tizen 8.0 Q60C does not draw a view with a negative scale; the mirrored preview was black
    /// (2026-12-09). Mirror pixels (CameraPreviewView.FlipHorizontally) or coordinates, never Scale.
    /// </summary>
    [Fact]
    public void TvApp_NeverMirrorsWithNegativeScale()
    {
        var offenders = new List<string>();
        var negativeScale = new Regex(@"Scale\s*=\s*new\s+Vector3\s*\([^)]*-\s*1");
        foreach (var file in Directory.EnumerateFiles(TvDir, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
                if (negativeScale.IsMatch(lines[i].Split("//")[0]))
                    offenders.Add($"{Path.GetRelativePath(TvDir, file)}:{i + 1}");
        }
        Assert.True(offenders.Count == 0, "Negative Scale (mirroring) found: " + string.Join(", ", offenders));
    }
}
