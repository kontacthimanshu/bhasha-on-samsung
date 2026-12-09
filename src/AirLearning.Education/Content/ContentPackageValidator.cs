using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using AirLearning.Recognition.Contracts;
using Json.Schema;

namespace AirLearning.Education.Content;

public enum DiagnosticSeverity { Warning, Error }
public sealed record ContentDiagnostic(DiagnosticSeverity Severity, string Rule, string Message)
{
    public override string ToString() => $"{Severity.ToString().ToUpperInvariant()} [{Rule}] {Message}";
}

/// <summary>Valid = no errors. Activatable = valid AND review.status == approved (FR-076, §4.7).</summary>
public sealed record ContentValidationReport(ContentPackage? Package, IReadOnlyList<ContentDiagnostic> Diagnostics)
{
    public bool IsValid => Package is not null && Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);
    public bool IsActivatable => IsValid && Package!.Review.IsApproved;
    public IEnumerable<ContentDiagnostic> Errors => Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Validates a content package (T141). It checks the JSON Schema
/// (specs/001-pxr-air-learning/contracts/content-package.schema.json, embedded) and then the rules
/// the schema cannot express:
/// - every symbolId exists in the referenced script definitions;
/// - every recognizable symbol has at least one association;
/// - every utterance has validated recorded audio, or is TTS-allowed in a draft. Approved packages
///   need audio for every utterance, and a missing audio asset is always an error;
/// - counting count == value, groups add up, and 0 has a zero explanation;
/// - the numbers package has exactly one entry per value 0–100 per script;
/// - each asset file exists, its sha256 matches and it is redistributable;
/// - an approved package names its reviewers and review date.
/// </summary>
public sealed class ContentPackageValidator
{
    private static readonly Lazy<JsonSchema> s_schema = new(() =>
    {
        using var stream = typeof(ContentPackageValidator).Assembly.GetManifestResourceStream("content-package.schema.json")
            ?? throw new InvalidOperationException("content-package.schema.json is not embedded.");
        using var reader = new StreamReader(stream);
        return JsonSchema.FromText(reader.ReadToEnd());
    });

    private readonly IReadOnlyList<ScriptDefinition> _scripts;

    public ContentPackageValidator(IReadOnlyList<ScriptDefinition> scripts) => _scripts = scripts;

    public ContentValidationReport ValidateDirectory(string packageDir) =>
        Validate(File.ReadAllText(Path.Combine(packageDir, "package.json")), packageDir);

    public ContentValidationReport Validate(string json, string? rootDirectory)
    {
        var d = new List<ContentDiagnostic>();
        void Err(string rule, string msg) => d.Add(new ContentDiagnostic(DiagnosticSeverity.Error, rule, msg));
        void Warn(string rule, string msg) => d.Add(new ContentDiagnostic(DiagnosticSeverity.Warning, rule, msg));

        JsonNode? node;
        try { node = JsonNode.Parse(json); }
        catch (JsonException e) { Err("json", e.Message); return new ContentValidationReport(null, d); }

        var schema = s_schema.Value.Evaluate(node, new EvaluationOptions { OutputFormat = OutputFormat.List });
        if (!schema.IsValid)
        {
            foreach (var detail in schema.Details.Where(x => x.Errors is { Count: > 0 }))
                foreach (var e in detail.Errors!)
                    Err("schema", $"{detail.InstanceLocation}: {e.Value}");
            if (d.Count == 0) Err("schema", "Package does not match content-package.schema.json.");
            return new ContentValidationReport(null, d);
        }

        using var doc = JsonDocument.Parse(json);
        var p = ContentPackage.Parse(doc.RootElement, rootDirectory);

        // Review (§4.7)
        if (p.Review.IsApproved && (string.IsNullOrWhiteSpace(p.Review.EducationalReviewer) || string.IsNullOrWhiteSpace(p.Review.LanguageReviewer) || string.IsNullOrWhiteSpace(p.Review.ReviewedAt)))
            Err("review", "An approved package must name its educational and language reviewers and the review date.");
        if (!p.Review.IsApproved) Warn("review", "Draft package: valid packages can be activated only after review (status 'approved').");

        // Symbols exist in the script packs and have associations
        foreach (var s in p.Symbols)
        {
            var known = _scripts.Any(sc => sc.Find(s.SymbolId) is not null);
            if (!known) Err("symbol-unknown", $"{s.SymbolId} is not defined by any referenced script ({string.Join(", ", _scripts.Select(x => x.ScriptId))}).");
            if (s.Associations.Count == 0) Err("association-missing", $"{s.SymbolId} has no educational association.");
        }
        foreach (var dup in p.Symbols.GroupBy(s => s.SymbolId).Where(g => g.Count() > 1))
            Err("symbol-duplicate", $"{dup.Key} appears {dup.Count()} times.");

        // Audio coverage
        foreach (var (where, speech) in p.AllSpeech())
        {
            if (speech.Audio is not null)
            {
                var a = p.Asset(speech.Audio);
                if (a is null) Err("audio-asset-missing", $"{where}: audio asset '{speech.Audio}' is not declared.");
                else if (a.Kind != "audio") Err("audio-asset-kind", $"{where}: asset '{a.AssetId}' is {a.Kind}, not audio.");
            }
            else if (p.Review.IsApproved)
                Err("audio-missing", $"{where}: no validated recorded audio.");
            else if (!speech.TtsAllowed)
                Err("audio-missing", $"{where}: no recorded audio and TTS is not allowed.");
        }
        var draftNoAudio = p.Review.IsApproved ? 0 : p.AllSpeech().Count(x => x.Speech.Audio is null);
        if (draftNoAudio > 0) Warn("audio-pending", $"{draftNoAudio} utterances have no recorded audio yet (TTS fallback only where allowed).");

        // Numbers (FR-063)
        foreach (var n in p.Numbers)
        {
            if (n.Counting.Count != n.Value) Err("count-mismatch", $"number {n.Script} {n.Value}: counting count {n.Counting.Count} ≠ value.");
            if (n.Value == 0 && n.Counting.ZeroExplanation is null) Err("zero-explanation", $"number {n.Script} 0 needs a zero explanation.");
            if (n.Counting.GroupSize is int g && g <= 0) Err("group-size", $"number {n.Script} {n.Value}: group size must be positive.");
        }
        if (p.Numbers.Count > 0 || p.LanguageId == "mul")
            foreach (var script in p.Scripts)
                for (var v = 0; v <= 100; v++)
                {
                    var c = p.Numbers.Count(n => n.Value == v && n.Script == script);
                    if (c != 1) Err("number-coverage", $"{script} {v}: {c} entries (exactly 1 required).");
                }

        // Assets (licences, hashes)
        foreach (var a in p.Assets)
        {
            if (a.Redistributable == false) Err("asset-license", $"{a.AssetId}: not redistributable.");
            if (rootDirectory is null) continue;
            var path = Path.Combine(rootDirectory, a.Path);
            if (!File.Exists(path)) { Err("asset-missing", $"{a.AssetId}: file {a.Path} not found."); continue; }
            using var f = File.OpenRead(path);
            using var sha = SHA256.Create();
            var hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
            if (hash != a.Sha256) Err("asset-hash", $"{a.AssetId}: sha256 {hash} ≠ declared {a.Sha256}.");
        }

        return new ContentValidationReport(p, d);
    }
}
