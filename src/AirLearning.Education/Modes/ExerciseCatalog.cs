using AirLearning.Education.Content;

namespace AirLearning.Education.Modes;

public enum ExerciseKind { Letter, Number }

/// <summary>One thing to practise: a symbol (letter, vowel, consonant) or a number value.</summary>
public sealed record Exercise(ExerciseKind Kind, string? SymbolId, int? Value, string Text, int Difficulty, string? ScriptId = null);

/// <summary>
/// Ordered exercises per language and difficulty, from the ACTIVE content packages (T184).
/// - Letters come in package order (the reviewed teaching order), filtered by difficulty. Hindi
///   matras and signs are practised in combination, so they are not exercises on their own.
/// - Numbers come in bands of increasing difficulty: 0–9, 10–20, 21–99, then 100. The numeral
///   script follows the language (Devanagari for Hindi).
/// </summary>
public sealed class ExerciseCatalog
{
    private readonly ContentPackageRegistry _registry;
    public ExerciseCatalog(ContentPackageRegistry registry) => _registry = registry;

    public IReadOnlyList<Exercise> Letters(string languageId, int maxDifficulty = 5)
    {
        var pkg = _registry.ActiveFor(languageId);
        if (pkg is null) return Array.Empty<Exercise>();
        return pkg.Symbols
            .Where(s => s.Difficulty <= maxDifficulty && !s.SymbolId.Contains(".m.") && !s.SymbolId.Contains(".digit.") && !IsSign(s.SymbolId))
            .Select(s => new Exercise(ExerciseKind.Letter, s.SymbolId, null, s.Unicode, s.Difficulty, s.SymbolId.StartsWith("deva.", StringComparison.Ordinal) ? "Deva" : "Latn"))
            .ToList();
    }

    public IReadOnlyList<Exercise> Numbers(string languageId, int maxDifficulty = 5)
    {
        var script = languageId == "hi" ? "Deva" : "Latn";
        var pkg = _registry.ActiveFor("mul");
        if (pkg is null) return Array.Empty<Exercise>();
        static int Band(int v) => v <= 9 ? 1 : v <= 20 ? 2 : v <= 99 ? 3 : 4;
        return pkg.Numbers.Where(n => n.Script == script && Band(n.Value) <= maxDifficulty)
            .OrderBy(n => Band(n.Value)).ThenBy(n => n.Value)
            .Select(n => new Exercise(ExerciseKind.Number, null, n.Value, n.Text, Band(n.Value), script))
            .ToList();
    }

    private static bool IsSign(string id) => id is "deva.anusvara" or "deva.chandrabindu" or "deva.visarga" or "deva.virama";
}
