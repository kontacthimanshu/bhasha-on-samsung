using System.Reflection;
using AirLearning.Recognition.Contracts;

namespace AirLearning.Recognition.Packs;

/// <summary>A pack that failed validation and was NOT registered, with the reasons.</summary>
public sealed record PackRejection(string PackId, IReadOnlyList<string> Errors);

/// <summary>
/// Discovers, validates and exposes language and script packs (T194, FR-047/048). Adding a language
/// means registering packs here. The camera, PXR, stroke and session code is untouched.
///
/// Script packs are checked for:
/// - a non-empty id;
/// - unique symbol ids;
/// - non-empty Unicode on every symbol (several code points are allowed);
/// - components that refer to symbols of the script;
/// - templates that refer to symbols of the script.
/// A language pack is accepted only when every script it names is already registered.
/// </summary>
public sealed class LanguagePackRegistry
{
    private readonly Dictionary<string, IScriptPack> _scripts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ILanguagePack> _languages = new(StringComparer.Ordinal);
    private readonly List<PackRejection> _rejected = new();

    public IReadOnlyCollection<IScriptPack> Scripts => _scripts.Values;
    public IReadOnlyCollection<ILanguagePack> Languages => _languages.Values;
    public IReadOnlyList<PackRejection> Rejected => _rejected;

    public static IReadOnlyList<string> Validate(IScriptPack pack)
    {
        var errors = new List<string>();
        var def = pack.Definition;
        if (string.IsNullOrWhiteSpace(def.ScriptId)) errors.Add("script id is empty");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in def.Symbols)
        {
            if (!ids.Add(s.SymbolId)) errors.Add($"duplicate symbol id {s.SymbolId}");
            if (string.IsNullOrEmpty(s.Unicode)) errors.Add($"{s.SymbolId}: empty unicode");
        }
        foreach (var s in def.Symbols)
            foreach (var c in s.Components ?? Array.Empty<string>())
                if (!ids.Contains(c)) errors.Add($"{s.SymbolId}: unknown component {c}");
        foreach (var t in pack.Templates)
        {
            if (!ids.Contains(t.SymbolId)) errors.Add($"template for unknown symbol {t.SymbolId}");
            if (t.Strokes.Count == 0 || t.Strokes.Any(st => st.Count == 0)) errors.Add($"template {t.SymbolId}/{t.Variant}: empty stroke");
        }
        return errors;
    }

    public bool Register(IScriptPack pack)
    {
        var errors = Validate(pack).ToList();
        if (_scripts.ContainsKey(pack.Definition.ScriptId)) errors.Add($"script {pack.Definition.ScriptId} already registered");
        if (errors.Count > 0) { _rejected.Add(new(pack.Definition.ScriptId, errors)); return false; }
        _scripts[pack.Definition.ScriptId] = pack;
        return true;
    }

    public bool Register(ILanguagePack pack)
    {
        var errors = new List<string>();
        var def = pack.Definition;
        if (string.IsNullOrWhiteSpace(def.LanguageId)) errors.Add("language id is empty");
        if (_languages.ContainsKey(def.LanguageId)) errors.Add($"language {def.LanguageId} already registered");
        if (def.Locales.Count == 0) errors.Add("no locales");
        if (pack.ScriptIds.Count == 0) errors.Add("no scripts");
        foreach (var s in pack.ScriptIds) if (!_scripts.ContainsKey(s)) errors.Add($"script {s} is not registered");
        if (errors.Count > 0) { _rejected.Add(new(def.LanguageId, errors)); return false; }
        _languages[def.LanguageId] = pack;
        return true;
    }

    /// <summary>
    /// Registers every public, non-abstract pack type with a parameterless constructor in <paramref name="assemblies"/>.
    /// Script packs go first so that language packs can find them.
    /// </summary>
    public void Discover(params Assembly[] assemblies)
    {
        var types = assemblies.SelectMany(a => a.GetExportedTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.GetConstructor(Type.EmptyTypes) is not null).ToList();
        foreach (var t in types.Where(t => typeof(IScriptPack).IsAssignableFrom(t)))
            Register((IScriptPack)Activator.CreateInstance(t)!);
        foreach (var t in types.Where(t => typeof(ILanguagePack).IsAssignableFrom(t)))
            Register((ILanguagePack)Activator.CreateInstance(t)!);
    }

    public IScriptPack? Script(string scriptId) => _scripts.TryGetValue(scriptId, out var p) ? p : null;
    public ILanguagePack? Language(string languageId) => _languages.TryGetValue(languageId, out var p) ? p : null;

    public IReadOnlyList<IScriptPack> ScriptsFor(string languageId) =>
        Language(languageId)?.ScriptIds.Select(id => _scripts[id]).ToList() ?? (IReadOnlyList<IScriptPack>)Array.Empty<IScriptPack>();
}
