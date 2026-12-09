using System.Text.Json;
using AirLearning.Core.Privacy;
using AirLearning.Education.Contracts;

namespace AirLearning.Education.Content;

public sealed record ContentSpeech(string SpeechId, string Text, string? Audio, bool TtsAllowed);
public sealed record ContentAssociation(string AssociationId, string? Locale, string Word, ContentSpeech Phrase, string ObjectId, string AnimationId, int Difficulty);
public sealed record ContentSymbol(string SymbolId, string Unicode, ContentSpeech Name, ContentSpeech? Sound, int Difficulty, string? StrokeDemo, IReadOnlyList<ContentAssociation> Associations);
public sealed record ContentCounting(string ObjectId, string AnimationId, int Count, int? GroupSize, ContentSpeech? ZeroExplanation);
public sealed record ContentNumber(int Value, string Script, string Text, ContentSpeech Name, ContentCounting Counting);
public sealed record ContentAsset(string AssetId, string Path, string Sha256, string Kind, string License, string Owner, bool? Redistributable);
public sealed record ContentReview(string Status, string? EducationalReviewer, string? LanguageReviewer, string? ReviewedAt, string? Notes)
{
    public bool IsApproved => Status == "approved";
}

/// <summary>A parsed educational content package (content-package.schema.json). Immutable once loaded.</summary>
[DataLifetime(DataLifetime.Package)]
public sealed record ContentPackage(
    string PackageId, string Version, string LanguageId, IReadOnlyList<string> Locales, IReadOnlyList<string> Scripts,
    ContentReview Review, IReadOnlyList<ContentSymbol> Symbols, IReadOnlyList<ContentNumber> Numbers,
    IReadOnlyList<ContentSpeech> Phrases, IReadOnlyList<ContentAsset> Assets, string? RootDirectory)
{
    public string DefaultLocale => Locales.Count > 0 ? Locales[0] : LanguageId;

    public ContentSymbol? Symbol(string symbolId) => Symbols.FirstOrDefault(s => s.SymbolId == symbolId);
    public ContentNumber? Number(int value, string script) => Numbers.FirstOrDefault(n => n.Value == value && n.Script == script);
    public ContentSpeech? Phrase(string speechId) => Phrases.FirstOrDefault(p => p.SpeechId == speechId);
    public ContentAsset? Asset(string assetId) => Assets.FirstOrDefault(a => a.AssetId == assetId);

    /// <summary>Resolves a content speech to a playable definition (audio path resolved against the package root).</summary>
    public SpeechDefinition ToSpeech(ContentSpeech s, string? locale = null)
    {
        var asset = s.Audio is null ? null : Asset(s.Audio);
        var path = asset is null ? null : RootDirectory is null ? asset.Path : System.IO.Path.Combine(RootDirectory, asset.Path);
        return new SpeechDefinition(s.SpeechId, s.Text, locale ?? DefaultLocale, path, asset?.Sha256);
    }

    /// <summary>Every speech in the package with where it is used (for coverage rules).</summary>
    public IEnumerable<(string Where, ContentSpeech Speech)> AllSpeech()
    {
        foreach (var s in Symbols)
        {
            yield return ($"{s.SymbolId}.name", s.Name);
            if (s.Sound is not null) yield return ($"{s.SymbolId}.sound", s.Sound);
            foreach (var a in s.Associations) yield return ($"{a.AssociationId}.phrase", a.Phrase);
        }
        foreach (var n in Numbers)
        {
            yield return ($"number {n.Script} {n.Value}.name", n.Name);
            if (n.Counting.ZeroExplanation is not null) yield return ($"number {n.Script} {n.Value}.zeroExplanation", n.Counting.ZeroExplanation);
        }
        foreach (var p in Phrases) yield return ($"phrase {p.SpeechId}", p);
    }

    public static ContentPackage Parse(JsonElement root, string? rootDirectory)
    {
        static string S(JsonElement e, string n) => e.GetProperty(n).GetString()!;
        static string? OS(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        static int OI(JsonElement e, string n, int d) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : d;
        static IEnumerable<JsonElement> A(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();
        static ContentSpeech Sp(JsonElement e) => new(S(e, "speechId"), S(e, "text"), OS(e, "audio"),
            e.TryGetProperty("ttsAllowed", out var t) && t.ValueKind == JsonValueKind.True);
        static ContentSpeech? OSp(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Object ? Sp(v) : null;

        var review = root.GetProperty("review");
        return new ContentPackage(
            S(root, "packageId"), S(root, "version"), S(root, "languageId"),
            A(root, "locales").Select(l => l.GetString()!).ToList(), A(root, "scripts").Select(l => l.GetString()!).ToList(),
            new ContentReview(S(review, "status"), OS(review, "educationalReviewer"), OS(review, "languageReviewer"), OS(review, "reviewedAt"), OS(review, "notes")),
            A(root, "symbols").Select(s => new ContentSymbol(S(s, "symbolId"), S(s, "unicode"), Sp(s.GetProperty("name")), OSp(s, "sound"), OI(s, "difficulty", 1), OS(s, "strokeDemo"),
                A(s, "associations").Select(a => new ContentAssociation(S(a, "associationId"), OS(a, "locale"), S(a, "word"), Sp(a.GetProperty("phrase")),
                    S(a, "objectId"), S(a, "animationId"), OI(a, "difficulty", 1))).ToList())).ToList(),
            A(root, "numbers").Select(n =>
            {
                var c = n.GetProperty("counting");
                return new ContentNumber(n.GetProperty("value").GetInt32(), S(n, "script"), S(n, "text"), Sp(n.GetProperty("name")),
                    new ContentCounting(S(c, "objectId"), S(c, "animationId"), c.GetProperty("count").GetInt32(),
                        c.TryGetProperty("groupSize", out var g) ? g.GetInt32() : null, OSp(c, "zeroExplanation")));
            }).ToList(),
            A(root, "phrases").Select(Sp).ToList(),
            A(root, "assets").Select(a => new ContentAsset(S(a, "assetId"), S(a, "path"), S(a, "sha256"), S(a, "kind"), S(a, "license"), S(a, "owner"),
                a.TryGetProperty("redistributable", out var r) ? r.ValueKind == JsonValueKind.True : null)).ToList(),
            rootDirectory);
    }
}
