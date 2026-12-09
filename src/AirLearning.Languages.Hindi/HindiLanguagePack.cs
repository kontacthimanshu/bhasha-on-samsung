using AirLearning.Recognition.Contracts;

namespace AirLearning.Languages.Hindi;

/// <summary>Hindi (T121): languageId hi, locale hi-IN, script Deva, content in content/hi.</summary>
public sealed class HindiLanguagePack : ILanguagePack
{
    public LanguageDefinition Definition { get; } = new("hi", "हिन्दी", new[] { "hi-IN" }, new[] { DevanagariScriptPack.ScriptId });
    public IReadOnlyList<string> ScriptIds => Definition.ScriptIds;
    public string ContentPackagePath => "content/hi";
}
