using AirLearning.Core.Diagnostics;
using AirLearning.Core.Settings;
using AirLearning.Education.Content;
using AirLearning.Education.Contracts;
using AirLearning.Education.Feedback;
using AirLearning.Education.Knowledge;
using AirLearning.Education.Session;
using AirLearning.Languages.English;
using AirLearning.Languages.Hindi;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Numbers;
using AirLearning.Recognition.Session;
using AirLearning.Tizen.Speech;
using AirLearning.Tv.Animation;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Tv.Learning;

/// <summary>
/// Recognition and education wiring for the TV (T154 composition). Content packages are loaded from
/// res/content, validated and activated through the registry. Release builds activate APPROVED
/// packages only. Debug (engineering) builds enable the labelled development preview, so the
/// current drafts can be tried on a test TV. Draft feedback is badged on screen and is never evidence.
/// </summary>
internal sealed class LearningServices : IDisposable
{
    private readonly Dictionary<string, (ScriptDefinition Script, RecognitionProfile Profile, IRecognizer Recognizer)> _languages = new();
    private readonly CharacterRasterizer _rasterizer = new();
    private readonly NumberAssembler _numbers;
    private readonly TizenTtsSpeechProvider? _tts;

    public LearningServices(string resourceDir, InMemoryDiagnostics diagnostics, Func<ParentConfiguration> config)
    {
        var english = new EnglishScriptPack();
        var hindi = new DevanagariScriptPack();
        _numbers = new NumberAssembler(_rasterizer);
        _languages["en"] = (english.Definition, EnglishScriptPack.Profile, english.CreateRecognizer(_rasterizer));
        _languages["hi"] = (hindi.Definition, DevanagariScriptPack.Profile, hindi.CreateRecognizer(_rasterizer));

        var validator = new ContentPackageValidator(new[] { english.Definition, hindi.Definition, DigitScripts.Latn, DigitScripts.Deva });
#if DEBUG
        Registry = new ContentPackageRegistry(validator) { DevelopmentPreview = true };
#else
        Registry = new ContentPackageRegistry(validator);
#endif
        foreach (var name in new[] { "en", "hi", "numbers" })
        {
            var dir = Path.Combine(resourceDir, "content", name);
            if (!File.Exists(Path.Combine(dir, "package.json"))) continue;
            var report = Registry.AddDirectory(dir);
            var activation = report.Package is null ? new ActivationResult(false, "invalid") : Registry.Activate(report.Package.PackageId);
            diagnostics.Record(new DiagnosticEvent(activation.Activated ? DiagnosticEventKind.ContentActivated : DiagnosticEventKind.ContentValidationFailed,
                $"{name}:{(report.IsValid ? "valid" : "invalid")}:{(activation.Activated ? (report.IsActivatable ? "approved" : "dev-preview") : "refused")}"));
        }
        Knowledge = new KnowledgeEngine(Registry);
        Modes = new Education.Modes.LearningModeFactory(new Education.Modes.ExerciseCatalog(Registry));

        Stage = new NuiSceneRenderer();
        var speech = new List<ISpeechProvider> { new RecordedAudioSpeechProvider() };
        try
        {
            var allowed = Registry.Active.SelectMany(p => p.AllSpeech()).Where(x => x.Speech.TtsAllowed).Select(x => x.Speech.SpeechId).ToHashSet();
            _tts = new TizenTtsSpeechProvider(s => config().TtsAllowed && allowed.Contains(s.SpeechId));
            speech.Add(_tts);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException or UnauthorizedAccessException)
        {
            diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.SpeechError, "tts-unavailable:" + e.GetType().Name));
        }
        Feedback = new FeedbackSequencer(speech, new NuiAnimationDirector(Stage), () => new SpeechOptions(config().SpeechVolume, config().SpeechRate));
    }

    public ContentPackageRegistry Registry { get; }
    public KnowledgeEngine Knowledge { get; }
    public Education.Modes.LearningModeFactory Modes { get; }
    public FeedbackSequencer Feedback { get; }
    public NuiSceneRenderer Stage { get; }
    public IReadOnlyList<string> TtsVoices => _tts?.SupportedVoices ?? Array.Empty<string>();

    /// <summary>A language setup bound to one state machine (stale results are judged against its generation).</summary>
    public Func<string, LanguageSetup> LanguagesFor(AirWritingStateMachine machine) => id =>
    {
        var (script, profile, recognizer) = _languages.TryGetValue(id, out var l) ? l : _languages["en"];
        var coordinator = new RecognitionCoordinator(recognizer, _rasterizer, new StrokeReconstructor(), () => machine.Generation, _numbers);
        var digits = id == "hi" ? new[] { DigitScripts.Deva, DigitScripts.Latn } : new[] { DigitScripts.Latn, DigitScripts.Deva };
        return new LanguageSetup(_languages.ContainsKey(id) ? id : "en", script, profile, digits, coordinator);
    };

    public void Dispose() => _tts?.Dispose();
}
