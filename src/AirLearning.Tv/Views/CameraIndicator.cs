using AirLearning.Core.Session;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Views;

/// <summary>
/// Always-visible camera indicator (T057): a filled dot + "Camera on" text while capture is active
/// (even with the preview hidden), a hollow dot + "Camera off" otherwise. Never colour alone.
/// </summary>
internal sealed class CameraIndicator : View
{
    private readonly LearningSession _session;
    private readonly TextLabel _icon;
    private readonly TextLabel _text;

    public CameraIndicator(LearningSession session)
    {
        _session = session;
        Layout = new LinearLayout { LinearOrientation = LinearLayout.Orientation.Horizontal, CellPadding = new Size2D(14, 0) };
        BackgroundColor = Theme.Panel;
        this.Rounded(28);
        Padding = new Extents(24, 28, 10, 10);
        WidthResizePolicy = ResizePolicyType.FitToChildren;
        HeightResizePolicy = ResizePolicyType.FitToChildren;
        _icon = new TextLabel { PixelSize = Theme.Body, VerticalAlignment = VerticalAlignment.Center };
        _text = new TextLabel { PixelSize = Theme.Small, TextColor = Theme.Text, VerticalAlignment = VerticalAlignment.Center };
        Add(_icon);
        Add(_text);
        _session.StateChanged += OnChanged;
        Refresh();
    }

    private bool _disposed;

    // LearningSession raises StateChanged from whichever thread stopped or started capture.
    private void OnChanged(object? sender, EventArgs e) => UiThread.Run(() => { if (!_disposed) Refresh(); });

    private void Refresh()
    {
        var s = _session.CameraIndicator;
        _icon.Text = s.IsOn ? "\u25CF" : "\u25CB"; // ● / ○
        _icon.TextColor = s.IsOn ? Theme.CameraOn : Theme.Muted;
        _text.Text = s.Label;
    }

    protected override void Dispose(DisposeTypes type)
    {
        _disposed = true;
        _session.StateChanged -= OnChanged;
        base.Dispose(type);
    }
}
