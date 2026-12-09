using AirLearning.Capture.Companion;
using AirLearning.Core.Settings;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Ui;
using AirLearning.Tv.Views;
using Tizen.NUI;
using Timer = Tizen.NUI.Timer;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Screens;

/// <summary>
/// Live camera preview with the camera indicator, mirror toggle, hide-preview and Stop camera
/// (US1 checkpoint). Red = hide/show preview, Green = mirror, Blue = stop camera immediately.
/// </summary>
internal sealed class LivePreviewScreen : Screen
{
    private readonly AppServices _services;
    private readonly CameraPreviewView? _preview;
    private readonly TextLabel _info;
    private readonly FocusButton _hide;
    private readonly FocusButton _mirror;
    private readonly FocusButton _stop;
    private readonly FocusButton _write;
    private bool _handedOff;
    private readonly Timer _statsTimer = new(1000);

    public LivePreviewScreen(AppServices services)
    {
        _services = services;
        BackgroundColor = AppServices.DirectCameraBuild && services.ActiveCapture is not CompanionCameraSession ? Color.Transparent : Color.Black;

        if (services.ActiveCapture is CompanionCameraSession companion)
        {
            _preview = new CameraPreviewView { Mirror = services.Config.PreviewMode == PreviewMode.Mirrored };
            Add(_preview);
            _preview.Start(companion.Previews);
        }

        var indicator = new CameraIndicator(services.Session) { Position = new Position(1500, 40) };
        Add(indicator);

        _info = new TextLabel
        {
            Position = new Position(60, 40),
            PixelSize = Theme.Small,
            TextColor = Theme.Text,
            BackgroundColor = Theme.Panel,
            Padding = new Extents(20, 20, 10, 10),
        };
        Add(_info);

        var bar = Widgets.Row(28);
        bar.Position = new Position(60, 930);
        _hide = new FocusButton("Red: Hide preview", 460);
        _mirror = new FocusButton(MirrorLabel(), 460);
        _stop = new FocusButton("Blue: Stop camera", 460);
        _write = new FocusButton("OK: Start writing", 460);
        Widgets.ChainHorizontally(_write, _hide, _mirror, _stop);
        bar.Add(_write);
        bar.Add(_hide);
        bar.Add(_mirror);
        bar.Add(_stop);
        Add(bar);

        _hide.Activated += (_, _) => TogglePreview();
        _mirror.Activated += (_, _) => ToggleMirror();
        _stop.Activated += async (_, _) => await StopCameraAsync();
        _write.Activated += (_, _) => StartWriting();
        _statsTimer.Tick += (_, _) => { RefreshInfo(); return true; };
        _statsTimer.Start();
        RefreshInfo();
    }

    protected override View? InitialFocus => _write;

    /// <summary>Hands the running camera to the calibration screen (the camera keeps running).</summary>
    private void StartWriting()
    {
        if (!_services.Session.CaptureActive) return;
        _handedOff = true;
        _statsTimer.Stop();
        _preview?.Stop();
        if (_preview is not null) Remove(_preview);
        _ = Navigator.ReplaceAsync(new CalibrationScreen(_services));
    }

    private string MirrorLabel() => _services.Config.PreviewMode == PreviewMode.Mirrored ? "Green: Mirror ON" : "Green: Mirror OFF";

    private void RefreshInfo()
    {
        var mode = _services.ActiveCapture?.NegotiatedMode;
        var stats = _services.ActiveCapture?.Stats;
        var device = _services.ActiveDevice;
        _info.Text = mode is null
            ? "Camera stopped"
            : $"{device?.Name}  ·  {mode.Width}×{mode.Height}  ·  {stats?.Fps:0.0} fps  ·  dropped {stats?.Dropped}  ·  {device?.CapturePath}";
    }

    private void TogglePreview()
    {
        if (_services.Session.PreviewVisible)
        {
            _services.Session.HidePreview();
            _preview?.Hide();
            _hide.Text = "Red: Show preview";
        }
        else
        {
            _services.Session.ShowPreview();
            _preview?.Show();
            _hide.Text = "Red: Hide preview";
        }
    }

    private void ToggleMirror()
    {
        var mirrored = _services.Config.PreviewMode != PreviewMode.Mirrored;
        _services.UpdateConfig(c => c with { PreviewMode = mirrored ? PreviewMode.Mirrored : PreviewMode.NonMirrored });
        if (_preview is not null) _preview.Mirror = mirrored;
        _mirror.Text = MirrorLabel();
        DevLog.Info($"Live preview: mirror {(mirrored ? "ON" : "OFF")}");
    }

    private async Task StopCameraAsync()
    {
        _preview?.Stop();
        await _services.StopCameraAsync();
        RefreshInfo();
        await Navigator.PopAsync();
    }

    public override bool OnRemoteKey(string keyName, bool down)
    {
        if (down) return false;
        switch (keyName)
        {
            case RemoteKeys.Red: TogglePreview(); return true;
            case RemoteKeys.Green: ToggleMirror(); return true;
            case RemoteKeys.Blue: _ = StopCameraAsync(); return true;
        }
        if (RemoteKeys.IsBack(keyName)) { _ = StopCameraAsync(); return true; }
        return false;
    }

    public override async Task OnClosingAsync()
    {
        _statsTimer.Stop();
        if (_handedOff) return;
        _preview?.Stop();
        if (_services.Session.CaptureActive) await _services.StopCameraAsync();
    }
}
