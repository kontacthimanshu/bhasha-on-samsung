using AirLearning.Recognition;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Templates;
using AirLearning.Writing.Rasterization;

namespace AirLearning.Languages.Hindi;

/// <summary>
/// The Devanagari script pack (T117), built from the DRAFT introductory inventory in
/// docs/hindi-inventory.md (approval pending, DEP-003). Its symbols are:
/// - independent vowels, consonants and introductory conjuncts;
/// - dependent vowel signs, the signs ं ँ ः ् and the digits ०–९;
/// - every consonant/conjunct + matra (+ sign) combination as a Combination symbol whose
///   <see cref="ScriptSymbol.Components"/> lists its parts.
/// Combinations are recognized compositionally (<see cref="DevanagariSyllableRecognizer"/>), not from whole-syllable templates.
/// </summary>
public sealed class DevanagariScriptPack : IScriptPack
{
    public const string ScriptId = "Deva";

    public static readonly (string Id, string Letter, string? Matra)[] Vowels =
    {
        ("a", "अ", null), ("aa", "आ", "\u093E"), ("i", "इ", "\u093F"), ("ii", "ई", "\u0940"), ("u", "उ", "\u0941"), ("uu", "ऊ", "\u0942"),
        ("ri", "ऋ", "\u0943"), ("e", "ए", "\u0947"), ("ai", "ऐ", "\u0948"), ("o", "ओ", "\u094B"), ("au", "औ", "\u094C"),
    };

    public static readonly (string Id, string Letter)[] Consonants =
    {
        ("ka","क"),("kha","ख"),("ga","ग"),("gha","घ"),("nga","ङ"),("ca","च"),("cha","छ"),("ja","ज"),("jha","झ"),("nya","ञ"),
        ("tta","ट"),("ttha","ठ"),("dda","ड"),("ddha","ढ"),("nna","ण"),("ta","त"),("tha","थ"),("da","द"),("dha","ध"),("na","न"),
        ("pa","प"),("pha","फ"),("ba","ब"),("bha","भ"),("ma","म"),("ya","य"),("ra","र"),("la","ल"),("va","व"),
        ("sha","श"),("ssa","ष"),("sa","स"),("ha","ह"),
    };

    public static readonly (string Id, string[] Parts)[] Conjuncts =
    {
        ("ksha", new[] { "ka", "ssa" }), ("tra", new[] { "ta", "ra" }), ("jnya", new[] { "ja", "nya" }), ("shra", new[] { "sha", "ra" }),
    };

    public static readonly (string Id, string Text)[] Signs = { ("anusvara", "\u0902"), ("chandrabindu", "\u0901"), ("visarga", "\u0903"), ("virama", "\u094D") };

    private static readonly Lazy<TemplateSet> s_templates = new(LoadTemplates);

    public DevanagariScriptPack()
    {
        Definition = BuildDefinition();
        Bases = Definition with { Symbols = Definition.Symbols.Where(s => s.Kind is SymbolKind.IndependentVowel or SymbolKind.Consonant or SymbolKind.Conjunct).ToList() };
        Digits = Definition with { Symbols = Definition.Symbols.Where(s => s.Kind == SymbolKind.Digit).ToList() };
    }

    public ScriptDefinition Definition { get; }
    /// <summary>Vowels, consonants and conjuncts: what a syllable's body can be.</summary>
    public ScriptDefinition Bases { get; }
    public ScriptDefinition Digits { get; }

    public IEnumerable<IRecognizer> AdditionalRecognizers => Array.Empty<IRecognizer>();
    public IStructuralRules? Rules { get; } = new DevanagariStructuralRules();
    public IReadOnlyList<SymbolTemplate> Templates => TemplateSet.Templates;
    public TemplateSet TemplateSet => s_templates.Value;

    /// <summary>Visually similar pairs (FR-058). Kept distinct: the structural and raster evidence must separate them.</summary>
    public IReadOnlyList<IReadOnlyList<string>> ConfusionGroups { get; } = new IReadOnlyList<string>[]
    {
        new[] { "deva.ba", "deva.va" }, new[] { "deva.gha", "deva.dha" }, new[] { "deva.ma", "deva.bha" }, new[] { "deva.pa", "deva.ssa" },
    };

    public static RecognitionProfile Profile { get; } = RecognitionProfile.Default with { Weights = new FusionWeights(0.45, 0.4, 0.15) };

    public FusionRecognizer CreateBaseRecognizer(CharacterRasterizer rasterizer) => FusionRecognizer.FromPack(this, rasterizer, TemplateSet);

    public DevanagariSyllableRecognizer CreateRecognizer(CharacterRasterizer rasterizer) => new(this, CreateBaseRecognizer(rasterizer), rasterizer);

    public string ComposeUnicode(IReadOnlyList<string> symbolIds)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var id in symbolIds)
            sb.Append(Definition.Find(id)?.Unicode ?? throw new ArgumentException($"Unknown symbol {id}."));
        return sb.ToString();
    }

    public static string CombinationId(string baseId, string? vowelId, string? signId) =>
        "deva." + baseId + (vowelId is null ? "" : "+" + vowelId) + (signId is null ? "" : "+" + signId);

    private static ScriptDefinition BuildDefinition()
    {
        var symbols = new List<ScriptSymbol>();
        foreach (var (id, letter, _) in Vowels) symbols.Add(new ScriptSymbol($"deva.{id}", letter, SymbolKind.IndependentVowel));
        foreach (var (id, letter) in Consonants) symbols.Add(new ScriptSymbol($"deva.{id}", letter, SymbolKind.Consonant));
        foreach (var (id, parts) in Conjuncts)
            symbols.Add(new ScriptSymbol($"deva.{id}", DevanagariComposer.Conjunct(parts.Select(p => Consonants.First(c => c.Id == p).Letter).ToArray()),
                SymbolKind.Conjunct, Components: new[] { $"deva.{parts[0]}", "deva.virama", $"deva.{parts[1]}" }));
        foreach (var (id, _, matra) in Vowels.Where(v => v.Matra is not null))
            symbols.Add(new ScriptSymbol($"deva.m.{id}", matra!, SymbolKind.DependentVowelSign));
        foreach (var (id, text) in Signs) symbols.Add(new ScriptSymbol($"deva.{id}", text, SymbolKind.Sign));
        for (var d = 0; d <= 9; d++) symbols.Add(new ScriptSymbol($"deva.digit.{d}", ((char)('\u0966' + d)).ToString(), SymbolKind.Digit, DigitValue: d));

        // Combinations: base (consonant or conjunct) + optional matra + optional nasal sign; vowel + nasal sign.
        var bases = symbols.Where(s => s.Kind is SymbolKind.Consonant or SymbolKind.Conjunct).ToList();
        var nasal = new[] { ("anusvara", "\u0902"), ("chandrabindu", "\u0901"), ("visarga", "\u0903") };
        foreach (var b in bases)
        {
            var bid = b.SymbolId[5..];
            foreach (var (vid, _, matra) in Vowels.Where(v => v.Matra is not null))
                symbols.Add(new ScriptSymbol(CombinationId(bid, vid, null), DevanagariComposer.Syllable(b.Unicode, matra), SymbolKind.Combination,
                    Components: new[] { b.SymbolId, $"deva.m.{vid}" }));
            foreach (var (sid, text) in nasal)
            {
                symbols.Add(new ScriptSymbol(CombinationId(bid, null, sid), DevanagariComposer.Syllable(b.Unicode, null, text), SymbolKind.Combination,
                    Components: new[] { b.SymbolId, $"deva.{sid}" }));
                foreach (var (vid, _, matra) in Vowels.Where(v => v.Matra is not null))
                    symbols.Add(new ScriptSymbol(CombinationId(bid, vid, sid), DevanagariComposer.Syllable(b.Unicode, matra, text), SymbolKind.Combination,
                        Components: new[] { b.SymbolId, $"deva.m.{vid}", $"deva.{sid}" }));
            }
        }
        foreach (var (vid, letter, _) in Vowels)
            foreach (var (sid, text) in nasal)
                symbols.Add(new ScriptSymbol(CombinationId(vid, null, sid), letter + text, SymbolKind.Combination, Components: new[] { $"deva.{vid}", $"deva.{sid}" }));
        return new ScriptDefinition(ScriptId, "Devanagari", WritingDirection.LeftToRight, symbols);
    }

    private static TemplateSet LoadTemplates()
    {
        using var stream = typeof(DevanagariScriptPack).Assembly.GetManifestResourceStream("deva-templates.json")
                           ?? throw new InvalidOperationException("deva-templates.json resource missing.");
        using var reader = new StreamReader(stream);
        return TemplateStore.Parse(reader.ReadToEnd(), BuildDefinition()).Merge(Recognition.Numbers.DigitScripts.DevaTemplates);
    }
}
