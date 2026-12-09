namespace AirLearning.Education.Content;

public enum PackageState { Unvalidated, Valid, Invalid, Active, Superseded }

public sealed record ActivationResult(bool Activated, string Diagnostic);

/// <summary>
/// The single owner of content activation (T143). A package goes from Unvalidated to Valid or
/// Invalid, and from Valid to Active only when it is ALSO approved (§4.7, FR-076). An Invalid
/// package or a draft is never activated, and the previously Active version of that package stays
/// in use. The knowledge engine reads only <see cref="Active"/> packages.
///
/// <see cref="DevelopmentPreview"/> exists only for engineering builds on a test TV. It lets valid
/// DRAFT packages be used, and every plan made from them is marked as a draft. It is never evidence
/// and never enabled in a release build.
/// </summary>
public sealed class ContentPackageRegistry
{
    private readonly ContentPackageValidator _validator;
    private readonly Dictionary<string, ContentValidationReport> _candidates = new();
    private readonly Dictionary<string, ContentPackage> _active = new();
    private readonly HashSet<(string Id, string Version)> _superseded = new();

    public ContentPackageRegistry(ContentPackageValidator validator) => _validator = validator;

    public bool DevelopmentPreview { get; init; }

    public event EventHandler<ContentPackage>? Activated;

    public IReadOnlyCollection<ContentPackage> Active => _active.Values;

    public ContentValidationReport AddDirectory(string dir) => Add(_validator.ValidateDirectory(dir));
    public ContentValidationReport Add(string json, string? root) => Add(_validator.Validate(json, root));

    private ContentValidationReport Add(ContentValidationReport report)
    {
        if (report.Package is not null) _candidates[report.Package.PackageId] = report;
        return report;
    }

    public PackageState StateOf(string packageId, string? version = null)
    {
        if (_active.TryGetValue(packageId, out var a) && (version is null || a.Version == version)) return PackageState.Active;
        if (version is not null && _superseded.Contains((packageId, version))) return PackageState.Superseded;
        if (!_candidates.TryGetValue(packageId, out var r)) return PackageState.Unvalidated;
        if (version is not null && r.Package!.Version != version) return PackageState.Unvalidated;
        return r.IsValid ? PackageState.Valid : PackageState.Invalid;
    }

    public ActivationResult Activate(string packageId)
    {
        if (!_candidates.TryGetValue(packageId, out var r)) return new(false, $"{packageId}: not validated");
        if (!r.IsValid) return new(false, $"{packageId}: invalid: " + string.Join("; ", r.Errors.Take(5)));
        if (!r.Package!.Review.IsApproved && !DevelopmentPreview) return new(false, $"{packageId}: not activatable: draft");
        if (_active.TryGetValue(packageId, out var current))
        {
            if (current.Version == r.Package.Version) return new(true, "already active");
            // Supersession (data-model.md §7): only a NEWER valid, approved version replaces the active one.
            if (CompareVersions(r.Package.Version, current.Version) <= 0)
                return new(false, $"{packageId}: version {r.Package.Version} is not newer than active {current.Version}");
            _superseded.Add((packageId, current.Version));
        }
        _active[packageId] = r.Package;
        Activated?.Invoke(this, r.Package);
        return new(true, r.Package.Review.IsApproved ? "active" : "active (DEVELOPMENT PREVIEW of a draft)");
    }

    /// <summary>Compares dotted numeric versions ("1.10.0" &gt; "1.9.2"); a pre-release suffix sorts first.</summary>
    public static int CompareVersions(string a, string b)
    {
        static (int[] Parts, bool Pre) Parse(string v)
        {
            var dash = v.IndexOf('-');
            var core = dash < 0 ? v : v.Substring(0, dash);
            return (core.Split('.').Select(x => int.TryParse(x, out var n) ? n : 0).ToArray(), dash >= 0);
        }
        var (pa, preA) = Parse(a);
        var (pb, preB) = Parse(b);
        for (var i = 0; i < Math.Max(pa.Length, pb.Length); i++)
        {
            var c = (i < pa.Length ? pa[i] : 0).CompareTo(i < pb.Length ? pb[i] : 0);
            if (c != 0) return c;
        }
        return preA == preB ? 0 : preA ? -1 : 1;
    }

    /// <summary>The active package for a language ("en", "hi") or the shared numbers package ("mul").</summary>
    public ContentPackage? ActiveFor(string languageId) => _active.Values.FirstOrDefault(p => p.LanguageId == languageId);
}
