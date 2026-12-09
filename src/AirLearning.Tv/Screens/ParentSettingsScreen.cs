using AirLearning.Core.Session;
using AirLearning.Core.Settings;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Theming;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Screens;

/// <summary>
/// Parent settings (T186, FR-079), reachable from every screen with the Menu key. Up and Down move
/// between settings, Left and Right change a value, OK runs an action, and Back saves and closes.
/// Every value is clamped by <see cref="ParentConfiguration.Normalized"/>.
/// Changes apply to the NEXT attempt: the writing screen cancels the current attempt instead of mixing settings.
/// </summary>
internal sealed class ParentSettingsScreen : Screen
{
    private sealed record Row(string Label, Func<ParentConfiguration, string> Show, Func<ParentConfiguration, int, ParentConfiguration>? Step, Action? Run = null);

    private readonly AppServices _services;
    private readonly List<(Row Row, FocusButton Button)> _rows = new();
    private readonly TextLabel _status;

    public ParentSettingsScreen(AppServices services)
    {
        _services = services;
        BackgroundColor = Theme.Background;
        var title = Widgets.Label("Parent settings", Theme.Title, Theme.Accent, wrap: false);
        title.Position = new Position(80, 30);
        Add(title);
        _status = Widgets.Label("Up/Down: choose  ·  Left/Right: change  ·  OK: run  ·  Back: save and close", Theme.Small, Theme.Muted, wrap: false);
        _status.Position = new Position(80, 990);
        Add(_status);

        static T Cycle<T>(T v, int d) where T : struct, Enum { var all = (T[])Enum.GetValues(typeof(T)); return all[(Array.IndexOf(all, v) + d + all.Length) % all.Length]; }
        static string Pct(double v) => $"{v * 100:0}%";
        static string OnOff(bool b) => b ? "on" : "off";
        var rows = new List<Row>
        {
            new("Language", c => c.Language == "hi" ? "हिन्दी" : "English", (c, d) => c with { Language = c.Language == "en" ? "hi" : "en" }),
            new("Mode", c => c.Mode.ToString(), (c, d) => c with { Mode = Cycle(c.Mode, d) }),
            new("Difficulty", c => c.Difficulty.ToString(), (c, d) => c with { Difficulty = c.Difficulty + d }),
            new("Pen", c => c.PenMechanism.ToString(), (c, d) => c with { PenMechanism = Cycle(c.PenMechanism, d) }),
            new("Remote hold", c => $"{c.RemoteHoldMs} ms", (c, d) => c with { RemoteHoldMs = c.RemoteHoldMs + 50 * d }),
            new("Dwell time", c => $"{c.DwellMs} ms", (c, d) => c with { DwellMs = c.DwellMs + 100 * d }),
            new("Pen sensitivity", c => Pct(c.GestureSensitivity), (c, d) => c with { GestureSensitivity = Math.Round(c.GestureSensitivity + 0.1 * d, 1) }),
            new("Recognition tolerance", c => Pct(c.RecognitionTolerance), (c, d) => c with { RecognitionTolerance = Math.Round(c.RecognitionTolerance + 0.1 * d, 1) }),
            new("Volume", c => Pct(c.SpeechVolume), (c, d) => c with { SpeechVolume = Math.Round(c.SpeechVolume + 0.1 * d, 1) }),
            new("Speech speed", c => $"{c.SpeechRate:0.0}×", (c, d) => c with { SpeechRate = Math.Round(c.SpeechRate + 0.1 * d, 1) }),
            new("Session length", c => $"{c.SessionDurationMin} min", (c, d) => c with { SessionDurationMin = c.SessionDurationMin + 5 * d }),
            new("Letter finish wait", c => $"{c.CharacterCompletionMs} ms", (c, d) => c with { CharacterCompletionMs = c.CharacterCompletionMs + 100 * d }),
            new("Number finish wait", c => $"{c.NumberCompletionMs} ms", (c, d) => c with { NumberCompletionMs = c.NumberCompletionMs + 100 * d }),
            new("Reduced motion", c => OnOff(c.ReducedMotion), (c, d) => c with { ReducedMotion = !c.ReducedMotion }),
            new("High contrast", c => OnOff(c.HighContrast), (c, d) => c with { HighContrast = !c.HighContrast }),
            new("Computer voice (TTS)", c => OnOff(c.TtsAllowed), (c, d) => c with { TtsAllowed = !c.TtsAllowed }),
            new("Camera view", c => c.PreviewMode.ToString(), (c, d) => c with { PreviewMode = Cycle(c.PreviewMode, d) }),
            new("Dim background", c => OnOff(c.BackgroundDimming), (c, d) => c with { BackgroundDimming = !c.BackgroundDimming }),
            new("Share diagnostics", c => OnOff(c.DiagnosticsOptIn), (c, d) => c with { DiagnosticsOptIn = !c.DiagnosticsOptIn }),
            new("Camera", c => services.ActiveDevice?.Name ?? (services.Session.CaptureActive ? "on" : "off"), null,
                () => _ = Navigator.ResetToAsync(new CameraSetupScreen(services))),
            new("Writing area", c => c.WritingRegion is null ? "not set" : "set (OK: forget)", null,
                () => { services.UpdateConfig(c => c with { WritingRegion = null }); Refresh("Writing area forgotten. It is set again at the next calibration."); }),
            new("Stop camera now", c => services.Session.CaptureActive ? "camera on" : "camera off", null,
                () => { _ = services.StopCameraAsync(); Refresh("Camera stopped."); }),
            new("Forget companion", c => c.PairedCompanion?.Name ?? "none", null, () =>
            {
                if (services.Config.PairedCompanion is { } p) services.Secrets.Remove(SecretKeys.CompanionPairing(p.CompanionId));
                services.UpdateConfig(c => c with { PairedCompanion = null });
                Refresh("Companion forgotten. Pair again from camera setup.");
            }),
        };

        const int perColumn = 8;
        for (var i = 0; i < rows.Count; i++)
        {
            var b = new FocusButton("", 580) { Size = new Size(580, 84), Position = new Position(80 + i / perColumn * 600, 130 + i % perColumn * 104) };
            var row = rows[i];
            b.Activated += (_, _) => { if (row.Run is { } run) run(); else Change(row, +1); };
            _rows.Add((row, b));
            Add(b);
        }
        for (var i = 0; i < _rows.Count; i++)
        {
            var b = _rows[i].Button;
            if (i % perColumn > 0) b.UpFocusableView = _rows[i - 1].Button;
            if (i % perColumn < perColumn - 1 && i + 1 < _rows.Count) b.DownFocusableView = _rows[i + 1].Button;
        }
        Refresh(null);
    }

    protected override View? InitialFocus => _rows[0].Button;

    private void Change(Row row, int direction)
    {
        if (row.Step is null) return;
        _services.UpdateConfig(c => row.Step(c, direction));
        AccessibleTheme.Apply(_services.Config.HighContrast);
        Refresh(null);
    }

    private void Refresh(string? message)
    {
        foreach (var (row, button) in _rows) button.Text = $"{row.Label}: {row.Show(_services.Config)}";
        if (message is not null) _status.Text = message;
    }

    public override bool OnRemoteKey(string keyName, bool down)
    {
        if (down) return false;
        var focused = FocusManager.Instance.GetCurrentFocusView();
        var current = _rows.FirstOrDefault(r => r.Button == focused);
        switch (keyName)
        {
            case RemoteKeys.Left when current.Row is not null: Change(current.Row, -1); return true;
            case RemoteKeys.Right when current.Row is not null: Change(current.Row, +1); return true;
        }
        if (RemoteKeys.IsBack(keyName)) { _ = Navigator.PopAsync(); return true; }
        return false;
    }
}
