using AirLearning.Recognition;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Templates;

namespace AirLearning.Languages.English;

/// <summary>
/// The Latin script pack (T108). It has 52 letters, latn.A–Z and latn.a–z, each keeping its own case
/// (never auto-uppercased), plus the Western Arabic digits latn.digit.0–9 shared with number mode.
/// Writing direction is LTR.
/// </summary>
public sealed class EnglishScriptPack : IScriptPack
{
    public const string ScriptId = "Latn";
    private static readonly Lazy<TemplateSet> s_templates = new(LoadTemplates);

    public EnglishScriptPack()
    {
        Definition = BuildDefinition();
        Letters = Definition with { Symbols = Definition.Symbols.Where(s => s.Kind == SymbolKind.Letter).ToList() };
        Digits = Definition with { Symbols = Definition.Symbols.Where(s => s.Kind == SymbolKind.Digit).ToList() };
    }

    private static ScriptDefinition BuildDefinition()
    {
        var symbols = new List<ScriptSymbol>();
        for (var c = 'A'; c <= 'Z'; c++) symbols.Add(new ScriptSymbol($"latn.{c}", c.ToString(), SymbolKind.Letter, Name: $"capital {c}"));
        for (var c = 'a'; c <= 'z'; c++) symbols.Add(new ScriptSymbol($"latn.{c}", c.ToString(), SymbolKind.Letter, Name: $"small {c}"));
        for (var d = 0; d <= 9; d++) symbols.Add(new ScriptSymbol($"latn.digit.{d}", d.ToString(), SymbolKind.Digit, DigitValue: d, Name: d.ToString()));
        return new ScriptDefinition(ScriptId, "Latin", WritingDirection.LeftToRight, symbols);
    }

    /// <summary>Letters and digits (Free Writing).</summary>
    public ScriptDefinition Definition { get; }
    /// <summary>Letters only (Alphabet Learning).</summary>
    public ScriptDefinition Letters { get; }
    /// <summary>Digits only (Number Learning).</summary>
    public ScriptDefinition Digits { get; }

    /// <summary>
    /// Shapes that printed handwriting does not separate reliably: O/o/0, l/I/1/i, and the case pairs that
    /// share a shape (decided only by clear size evidence, see <see cref="EnglishCaseRules"/>).
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> ConfusionGroups { get; } = new IReadOnlyList<string>[]
    {
        new[] { "latn.O", "latn.o", "latn.digit.0" },
        new[] { "latn.l", "latn.I", "latn.digit.1" },
        new[] { "latn.C", "latn.c" }, new[] { "latn.S", "latn.s" }, new[] { "latn.V", "latn.v" },
        new[] { "latn.W", "latn.w" }, new[] { "latn.X", "latn.x" }, new[] { "latn.Z", "latn.z" },
    };

    public IEnumerable<IRecognizer> AdditionalRecognizers => Array.Empty<IRecognizer>();
    public IStructuralRules? Rules { get; } = new EnglishCaseRules();
    public IReadOnlyList<SymbolTemplate> Templates => TemplateSet.Templates;
    public TemplateSet TemplateSet => s_templates.Value;

    /// <summary>English profile: a small structural weight for the case-size evidence of same-shape pairs.</summary>
    public static RecognitionProfile Profile { get; } = RecognitionProfile.Default with { Weights = new FusionWeights(0.5, 0.4, 0.1) };

    public FusionRecognizer CreateRecognizer(Writing.Rasterization.CharacterRasterizer rasterizer) => FusionRecognizer.FromPack(this, rasterizer, TemplateSet);

    /// <summary>Concatenates each symbol's Unicode text. Latin needs no reordering or shaping.</summary>
    public string ComposeUnicode(IReadOnlyList<string> symbolIds) =>
        string.Concat(symbolIds.Select(id => Definition.Find(id)?.Unicode ?? throw new ArgumentException($"Unknown symbol {id}.")));

    private static TemplateSet LoadTemplates()
    {
        using var stream = typeof(EnglishScriptPack).Assembly.GetManifestResourceStream("latn-templates.json")
                           ?? throw new InvalidOperationException("latn-templates.json resource missing.");
        using var reader = new StreamReader(stream);
        return TemplateStore.Parse(reader.ReadToEnd(), BuildDefinition()).Merge(Recognition.Numbers.DigitScripts.LatnTemplates);
    }
}

/// <summary>
/// Case evidence for letters whose lowercase form has the same shape as the uppercase one
/// (c, s, v, w, x, z). The only evidence is how tall the drawing is in the calibrated writing region.
/// It gives an opinion only when the drawing is clearly large or clearly small. O/o/0 and l/I/1 get no
/// opinion; they are left to the shape evidence and usually come out Uncertain.
/// </summary>
public sealed class EnglishCaseRules : IStructuralRules
{
    private static readonly HashSet<char> SameShape = new() { 'c', 's', 'v', 'w', 'x', 'z' };

    public IReadOnlyDictionary<string, double> Score(RecognitionInput input, IReadOnlyList<RecognitionCandidate> candidates)
    {
        var pts = input.Strokes.SelectMany(s => s.FilteredPoints).Select(p => p.Position).ToList();
        var result = new Dictionary<string, double>();
        if (pts.Count == 0) return result;
        var height = pts.Max(p => p.Y) - pts.Min(p => p.Y);
        double? upper = height >= 0.5 ? 1.0 : height <= 0.3 ? 0.3 : null;
        if (upper is null) return result;
        foreach (var c in candidates)
        {
            if (c.SymbolId.Length != 6 || !c.SymbolId.StartsWith("latn.", StringComparison.Ordinal)) continue;
            var ch = c.SymbolId[5];
            if (!SameShape.Contains(char.ToLowerInvariant(ch))) continue;
            result[c.SymbolId] = char.IsUpper(ch) ? upper.Value : 1.3 - upper.Value;
        }
        return result;
    }
}
