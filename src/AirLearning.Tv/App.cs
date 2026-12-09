using AirLearning.Tv.Navigation;
using AirLearning.Tv.Screens;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv;

/// <summary>Tizen.NUI application shell (T054): 1920×1080 window, screen stack, privacy-safe lifecycle.</summary>
internal sealed class App : NUIApplication
{
    private AppServices? _services;
    private ScreenNavigator? _navigator;

    protected override void OnCreate()
    {
        base.OnCreate();
        UiThread.Capture();
        DevLog.Info("OnCreate: start");
        var step = "fonts";
        try
        {
            // Bundled Devanagari font (T122, SIL OFL) so Hindi is shaped correctly on every TV.
            FontClient.Instance.AddCustomFontDirectory(System.IO.Path.Combine(global::Tizen.Applications.Application.Current.DirectoryInfo.Resource, "fonts"));
            step = "window";
            var window = Window.Instance;
            window.BackgroundColor = Theme.Background;
            DevLog.Info($"OnCreate: window {window.Size}");
            step = "services";
            _services = AppServices.Create();
            DevLog.Info("Config raw: " + (global::Tizen.Applications.Preference.Contains("parent-config.v1")
                ? global::Tizen.Applications.Preference.Get<string>("parent-config.v1") : "(none saved)"));
            DevLog.Info($"Video surface: {Views.RgbaSurfaceView.Backend}");
            DevLog.Info($"Config: companion {(_services.Config.PairedCompanion is { } pc ? pc.Host + ":" + pc.Port : "none")}, path {_services.Config.CameraPath}, secrets {_services.Secrets.BackendId}");
            step = "theme";
            Theming.AccessibleTheme.Apply(_services.Config.HighContrast);
            step = "navigator";
            _navigator = new ScreenNavigator(window, Exit)
            {
                DiagnosticsFactory = () => new DiagnosticsScreen(_services),
                SettingsFactory = () => new ParentSettingsScreen(_services),
            };
            step = "consent screen";
            _navigator.Push(new CameraConsentScreen(_services));
            DevLog.Info("OnCreate: first screen shown");
        }
        catch (Exception ex)
        {
            DevLog.Error($"OnCreate ({step})", ex);
            ShowStartupError(step, ex);
        }
    }

    /// <summary>
    /// A startup failure stays on screen instead of the app vanishing, so a tester can photograph it.
    /// It names the step and the exception type, never personal data.
    /// </summary>
    private static void ShowStartupError(string step, Exception ex)
    {
        try
        {
            var window = Window.Instance;
            window.BackgroundColor = new Color(0.1f, 0.1f, 0.15f, 1f);
            window.Add(new TextLabel
            {
                Text = $"PXR Air Learning could not start (step: {step}).\n\n{ex.GetType().Name}: {ex.Message}\n\n{ex.StackTrace}",
                MultiLine = true,
                TextColor = Color.White,
                PointSize = 14,
                Position = new Position(80, 80),
                Size = new Size(1760, 920),
            });
        }
        catch (Exception inner) { DevLog.Error("ShowStartupError", inner); }
    }

    private bool _stoppedByPause;

    /// <summary>
    /// Leaving the app (Home, Source, another app) stops the camera at once and releases its
    /// resources (FR-086, T176). Feedback speech stops too.
    /// </summary>
    protected override void OnPause()
    {
        if (_services is { } s)
        {
            if (s.Session.CaptureActive) { _stoppedByPause = true; _ = s.StopCameraAsync(); }
            s.StopFeedback();
        }
        base.OnPause();
    }

    /// <summary>
    /// Coming back never restarts the camera silently. If capture was stopped by the pause, the
    /// parent returns to camera setup, where consent still applies and starting is a deliberate choice.
    /// </summary>
    protected override void OnResume()
    {
        base.OnResume();
        if (_stoppedByPause && _services is { } s && _navigator is { } n)
        {
            _stoppedByPause = false;
            _ = n.ResetToAsync(s.Session.CameraAuthorized ? new CameraSetupScreen(s) : new CameraConsentScreen(s));
        }
    }

    protected override void OnTerminate()
    {
        _services?.StopCameraAsync().Wait(TimeSpan.FromSeconds(1));
        _services?.DisposeLearning();
        base.OnTerminate();
    }

    private static void Main(string[] args)
    {
        DevLog.HookGlobalHandlers();
        DevLog.Info($"Main: start, .NET {Environment.Version}, {System.Runtime.InteropServices.RuntimeInformation.OSDescription}, TV clock UTC {DateTimeOffset.UtcNow:O}");
        try { new App().Run(args); }
        catch (Exception ex) { DevLog.Error("Main/Run", ex); throw; }
    }
}
