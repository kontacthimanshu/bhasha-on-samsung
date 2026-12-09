using AirLearning.Core.Diagnostics;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Screens;

public enum RecoveryKind { Camera, Companion, Overload }

/// <summary>
/// Friendly recovery after a fault (T175, FR-095). It explains what happened in plain words and offers:
/// - Try again: reconnect the same camera;
/// - Choose camera: return to camera setup;
/// - Stop: turn the camera off.
/// The camera is already stopped when this dialog shows. Nothing restarts it without a choice.
/// </summary>
internal sealed class RecoveryDialog : Screen
{
    private readonly AppServices _services;
    private readonly FocusButton _retry;

    public RecoveryDialog(AppServices services, RecoveryKind kind, string? detail = null)
    {
        _services = services;
        BackgroundColor = new Color(0, 0, 0, 0.75f);
        var panel = Widgets.Column(32);
        panel.Position = new Position(360, 220);
        panel.Size = new Size(1200, 640);
        panel.WidthResizePolicy = ResizePolicyType.Fixed;
        panel.BackgroundColor = Theme.Panel;
        panel.Rounded(28);
        panel.Padding = new Extents(60, 60, 50, 50);
        var (title, text) = kind switch
        {
            RecoveryKind.Companion => ("The camera helper went away",
                "The TV lost its connection to the companion computer. Check that it is still on and on the same Wi-Fi, then try again."),
            RecoveryKind.Overload => ("Things got a bit slow",
                "The camera was sending pictures faster than the TV could use them. Try again, or choose a lower camera resolution."),
            _ => ("The camera stopped",
                "The camera was unplugged or stopped sending pictures. Check the cable (or the HDMI capture adapter), then try again."),
        };
        panel.Add(Widgets.Label(title, Theme.Title, Theme.Accent));
        panel.Add(Widgets.Label(text, Theme.Body));
        if (!string.IsNullOrWhiteSpace(detail)) panel.Add(Widgets.Label(detail!, Theme.Small, Theme.Muted));

        _retry = new FocusButton("Try again", 340);
        var choose = new FocusButton("Choose camera", 340);
        var stop = new FocusButton("Stop camera", 340);
        _retry.Activated += (_, _) => _ = Navigator.ResetToAsync(CameraSetupScreen.Reconnect(_services));
        choose.Activated += (_, _) => _ = Navigator.ResetToAsync(new CameraSetupScreen(_services));
        stop.Activated += async (_, _) => { await _services.StopCameraAsync(); await Navigator.ResetToAsync(new CameraSetupScreen(_services)); };
        Widgets.ChainHorizontally(_retry, choose, stop);
        var row = Widgets.Row(40);
        row.Add(_retry); row.Add(choose); row.Add(stop);
        panel.Add(row);
        Add(panel);
        services.Diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.Error, "recovery:" + kind));
    }

    protected override View? InitialFocus => _retry;

    public override bool OnRemoteKey(string keyName, bool down)
    {
        if (!down && RemoteKeys.IsBack(keyName)) { _ = Navigator.ResetToAsync(new CameraSetupScreen(_services)); return true; }
        return false;
    }
}
