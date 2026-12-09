using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Templates;

namespace AirLearning.Recognition.Numbers;

/// <summary>Digit symbols and templates of both numeral systems (T129): Western Arabic (Latn) and Devanagari (Deva).</summary>
public static class DigitScripts
{
    public static ScriptDefinition Latn { get; } = new("Latn", "Western Arabic digits", WritingDirection.LeftToRight,
        Enumerable.Range(0, 10).Select(d => new ScriptSymbol($"latn.digit.{d}", ((char)('0' + d)).ToString(), SymbolKind.Digit, DigitValue: d)).ToList());

    public static ScriptDefinition Deva { get; } = new("Deva", "Devanagari digits", WritingDirection.LeftToRight,
        Enumerable.Range(0, 10).Select(d => new ScriptSymbol($"deva.digit.{d}", ((char)('\u0966' + d)).ToString(), SymbolKind.Digit, DigitValue: d)).ToList());

    private static readonly Lazy<TemplateSet> s_latn = new(() => Load("digits-latn.json", Latn));
    private static readonly Lazy<TemplateSet> s_deva = new(() => Load("digits-deva.json", Deva));

    public static TemplateSet LatnTemplates => s_latn.Value;
    public static TemplateSet DevaTemplates => s_deva.Value;

    public static ScriptDefinition ForScript(string scriptId) => scriptId switch
    {
        "Latn" => Latn,
        "Deva" => Deva,
        _ => throw new ArgumentException($"No digits for script {scriptId}."),
    };

    public static TemplateSet TemplatesFor(string scriptId) => scriptId == "Deva" ? DevaTemplates : LatnTemplates;

    /// <summary>Writes a value in a script's digits (e.g. 15 → "१५"). Never clamps.</summary>
    public static string Text(int value, string scriptId)
    {
        var s = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return scriptId == "Deva" ? new string(s.Select(c => c is >= '0' and <= '9' ? (char)('\u0966' + (c - '0')) : c).ToArray()) : s;
    }

    private static TemplateSet Load(string resource, ScriptDefinition script)
    {
        using var stream = typeof(DigitScripts).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException($"{resource} missing.");
        using var reader = new StreamReader(stream);
        return TemplateStore.Parse(reader.ReadToEnd(), script);
    }
}
