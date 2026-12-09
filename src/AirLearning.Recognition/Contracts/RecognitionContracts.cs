using AirLearning.Core.Privacy;
using AirLearning.Writing.Model;

namespace AirLearning.Recognition.Contracts;

public enum WritingDirection { LeftToRight, RightToLeft, TopToBottom }

public enum SymbolKind { Letter, Consonant, IndependentVowel, DependentVowelSign, Conjunct, Sign, Digit, Combination, Other }

/// <summary>
/// A recognizable logical symbol. <see cref="Unicode"/> may hold several code points (FR-047).
/// <see cref="Components"/> lists the symbol ids it is composed of (e.g. क + ि).
/// </summary>
[DataLifetime(DataLifetime.Package)]
public sealed record ScriptSymbol(
    string SymbolId,
    string Unicode,
    SymbolKind Kind,
    IReadOnlyList<string>? Components = null,
    int? DigitValue = null,
    string? Name = null);

[DataLifetime(DataLifetime.Package)]
public sealed record ScriptDefinition(string ScriptId, string Name, WritingDirection Direction, IReadOnlyList<ScriptSymbol> Symbols)
{
    private Dictionary<string, ScriptSymbol>? _byId;
    public ScriptSymbol? Find(string symbolId)
    {
        _byId ??= Symbols.ToDictionary(s => s.SymbolId);
        return _byId.TryGetValue(symbolId, out var s) ? s : null;
    }
    public IEnumerable<ScriptSymbol> Digits => Symbols.Where(s => s.Kind == SymbolKind.Digit);
}

[DataLifetime(DataLifetime.Package)]
public sealed record LanguageDefinition(string LanguageId, string Name, IReadOnlyList<string> Locales, IReadOnlyList<string> ScriptIds);

public enum RecognitionOutcome { Accepted, Uncertain, Unknown, Incomplete, OutOfRange }

/// <summary>One ranked candidate with the evidence that produced its fused score (0..1).</summary>
public sealed record RecognitionCandidate(string SymbolId, string Unicode, double Score, IReadOnlyDictionary<string, double> Evidence);

public sealed record FusionWeights(double PointCloud, double Raster, double Structural);

/// <summary>
/// Recognition thresholds and weights (data-model.md → RecognitionProfile). <see cref="OrientationToleranceDeg"/>
/// bounds the rotation search; rotations beyond it are not normalized away (FR-041).
/// <see cref="ConfusionMargin"/>: when the top two candidates belong to one script confusion group
/// (e.g. O/o/0, l/I/1) and are closer than this, the result is Uncertain unless structural evidence separates them.
/// </summary>
[DataLifetime(DataLifetime.Package)]
public sealed record RecognitionProfile(
    FusionWeights Weights,
    double AcceptMin,
    double MarginMin,
    double OrientationToleranceDeg = 15,
    int MinPoints = 6,
    double MinInkExtent = 0.08,
    double ConfusionMargin = 0.15)
{
    public static RecognitionProfile Default { get; } = new(new FusionWeights(0.55, 0.45, 0.0), AcceptMin: 0.62, MarginMin: 0.04);

    /// <summary>Applies the parent's tolerance (0 = strict, 0.5 = default, 1 = lenient).</summary>
    public RecognitionProfile WithTolerance(double tolerance)
    {
        var t = Math.Max(0, Math.Min(1, tolerance)) - 0.5;
        return this with { AcceptMin = Math.Max(0.3, AcceptMin - t * 0.2), MarginMin = Math.Max(0.01, MarginMin - t * 0.04) };
    }
}

[DataLifetime(DataLifetime.TransientAttempt)]
public sealed record RecognizedCharacter(string ScriptId, string SymbolId, string Unicode, string? LanguageId = null);

/// <summary>A whole number: <see cref="Value"/> is never clamped; <see cref="Text"/> keeps the written script (FR-061).</summary>
[DataLifetime(DataLifetime.TransientAttempt)]
public sealed record RecognizedNumber(int Value, string Text, string ScriptId, IReadOnlyList<string> DigitSymbolIds)
{
    public bool InSupportedRange => Value is >= 0 and <= 100;
}

[DataLifetime(DataLifetime.TransientAttempt)]
public sealed record RecognitionResult(
    RecognitionOutcome Outcome,
    IReadOnlyList<RecognitionCandidate> Candidates,
    RecognizedCharacter? Character,
    RecognizedNumber? Number,
    double AcceptMin,
    double MarginMin,
    int AttemptGeneration,
    string? Reason = null)
{
    public RecognitionCandidate? Top => Candidates.Count > 0 ? Candidates[0] : null;
}

/// <summary>
/// The recognizer input. It deliberately has no field for the expected lesson answer (FR-045, §4.5).
/// </summary>
public sealed record RecognitionInput(CharacterCanvas Canvas, IReadOnlyList<WritingStroke> Strokes, ScriptDefinition Script, int AttemptGeneration);

public interface IRecognizer
{
    string RecognizerId { get; }
    RecognitionResult Recognize(RecognitionInput input, RecognitionProfile profile);
}

/// <summary>Assembles sequentially written digits into one number (number mode).</summary>
public interface INumberAssembler
{
    RecognitionResult Assemble(IReadOnlyList<WritingStroke> strokes, IReadOnlyList<ScriptDefinition> digitScripts, RecognitionProfile profile, int attemptGeneration);
}

/// <summary>Script-specific structural evidence (e.g. Devanagari headline and matra placement).</summary>
public interface IStructuralRules
{
    /// <summary>Returns a 0..1 structural compatibility score per candidate symbol id (missing = no opinion).</summary>
    IReadOnlyDictionary<string, double> Score(RecognitionInput input, IReadOnlyList<RecognitionCandidate> candidates);
}

public interface IScriptPack
{
    ScriptDefinition Definition { get; }
    /// <summary>Sets of symbols that shape evidence alone cannot reliably separate (FR-044).</summary>
    IReadOnlyList<IReadOnlyList<string>> ConfusionGroups => Array.Empty<IReadOnlyList<string>>();
    IEnumerable<IRecognizer> AdditionalRecognizers { get; }
    IStructuralRules? Rules { get; }
    /// <summary>Stroke templates (symbol id → strokes of points in 0..1 canvas space).</summary>
    IReadOnlyList<SymbolTemplate> Templates { get; }
    /// <summary>Logical identity sequence → correct Unicode sequence.</summary>
    string ComposeUnicode(IReadOnlyList<string> symbolIds);
}

public interface ILanguagePack
{
    LanguageDefinition Definition { get; }
    IReadOnlyList<string> ScriptIds { get; }
    string ContentPackagePath { get; }
}

/// <summary>A reference shape for one symbol: one or more strokes of points in 0..1 space (y down).</summary>
[DataLifetime(DataLifetime.Package)]
public sealed record SymbolTemplate(string SymbolId, string Variant, IReadOnlyList<IReadOnlyList<Core.Primitives.Point2>> Strokes);
