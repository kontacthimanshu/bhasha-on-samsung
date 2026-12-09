using AirLearning.Capture.Companion;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Diagnostics;
using AirLearning.Core.Session;
using AirLearning.Core.Settings;
using AirLearning.Tizen.Settings;
using AirLearning.Tv.Learning;

namespace AirLearning.Tv;

/// <summary>
/// Composition root (T054). Registers only real providers: the companion camera provider and, in
/// builds with EnableDirectCamera=true, the Tizen direct camera provider. No fake or simulated input
/// exists in this assembly (§4.5, enforced by the architecture tests).
/// </summary>
internal sealed class AppServices
{
    private AppServices(InMemoryDiagnostics diagnostics, ISettingsStore settings, ISecretStore secrets)
    {
        Diagnostics = diagnostics;
        Settings = settings;
        Secrets = secrets;
        Config = settings.Load();
    }

    public InMemoryDiagnostics Diagnostics { get; }
    public ISettingsStore Settings { get; }
    public ISecretStore Secrets { get; }
    public LearningSession Session { get; } = new();
    public ParentConfiguration Config { get; private set; }

    private LearningServices? _learning;
    /// <summary>Recognition, content and feedback. Created on first use (it loads templates and content).</summary>
    public LearningServices Learning => _learning ??= new LearningServices(
        global::Tizen.Applications.Application.Current.DirectoryInfo.Resource, Diagnostics, () => Config);

    /// <summary>The provider of the running capture, disposed when capture stops.</summary>
    public ICameraProvider? ActiveProvider { get; set; }
    public ICameraSession? ActiveCapture { get; set; }
    public CameraDevice? ActiveDevice { get; set; }

    public static bool DirectCameraBuild =>
#if DIRECT_CAMERA
        true;
#else
        false;
#endif

    public static AppServices Create()
    {
        var diagnostics = new InMemoryDiagnostics();
        var services = new AppServices(diagnostics, new TizenSettingsStore(), new TizenSecretStore(diagnostics));
        diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.Initialized, DirectCameraBuild ? "direct-camera-build" : "companion-build"));
        return services;
    }

    /// <summary>Raised after every settings change (old, new). Screens apply what concerns them.</summary>
    public event Action<ParentConfiguration, ParentConfiguration>? ConfigChanged;

    public void UpdateConfig(Func<ParentConfiguration, ParentConfiguration> change)
    {
        var old = Config;
        Config = change(Config).Normalized();
        Settings.Save(Config);
        Session.DurationLimit = TimeSpan.FromMinutes(Config.SessionDurationMin);
        if (old != Config) ConfigChanged?.Invoke(old, Config);
    }

    public void DisposeLearning() => _learning?.Dispose();

    /// <summary>Stops any playing feedback (lifecycle pause); creates nothing if learning was never used.</summary>
    public void StopFeedback() => _learning?.Feedback.Stop();

    public CompanionCameraProvider? CreateCompanionProvider() =>
        Config.PairedCompanion is { } p ? CreateCompanionProvider(p) : null;

    public CompanionCameraProvider CreateCompanionProvider(PairedCompanion p) =>
        new(CompanionEndpoint.From(p), Secrets, "1.0.0");

    /// <summary>Stops capture immediately and releases the provider (FR-086).</summary>
    public async Task StopCameraAsync()
    {
        await Session.StopCaptureAsync();
        ActiveCapture = null;
        if (ActiveProvider is { } p)
        {
            ActiveProvider = null;
            await p.DisposeAsync();
        }
        Diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.CaptureStopped));
    }
}
