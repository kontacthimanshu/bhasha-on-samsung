using AirLearning.Recognition.Contracts;

namespace AirLearning.Languages.English;

/// <summary>English (T110): languageId en, locales en-IN and en-US, script Latn, content in content/en.</summary>
public sealed class EnglishLanguagePack : ILanguagePack
{
    public LanguageDefinition Definition { get; } = new("en", "English", new[] { "en-IN", "en-US" }, new[] { EnglishScriptPack.ScriptId });
    public IReadOnlyList<string> ScriptIds => Definition.ScriptIds;
    public string ContentPackagePath => "content/en";
}
