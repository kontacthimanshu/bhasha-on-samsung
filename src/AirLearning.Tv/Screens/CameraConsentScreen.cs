using AirLearning.Tv.Navigation;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Screens;

/// <summary>Welcome / camera consent (T055). Nothing is captured until the parent chooses Allow (FR-086).</summary>
internal sealed class CameraConsentScreen : Screen
{
    private readonly AppServices _services;
    private readonly FocusButton _allow;
    private readonly FocusButton _notNow;
    private readonly TextLabel _status;

    public CameraConsentScreen(AppServices services)
    {
        _services = services;
        BackgroundColor = Theme.Background;
        var panel = Widgets.Column(36);
        panel.Position = new Position(200, 140);
        panel.Size = new Size(1520, 800);
        panel.WidthResizePolicy = ResizePolicyType.Fixed;

        panel.Add(Widgets.Label("PXR Air Learning", Theme.Title, Theme.Accent));
        panel.Add(Widgets.Label("Before we start: this app uses a camera to see your child's finger writing in the air.", Theme.Heading));
        panel.Add(Widgets.Label(
            "• Video is processed only on this TV and your paired camera device, on your home network.\n" +
            "• Nothing is recorded, stored or uploaded. No photos, no video history, no face recognition.\n" +
            "• A \u25CF Camera on sign is always shown while the camera is in use.\n" +
            "• You can stop the camera at any time with the Blue button or the Stop camera button.\n" +
            "• The microphone is never used.", Theme.Body, Theme.Muted));

        var row = Widgets.Row();
        _allow = new FocusButton("Allow camera");
        _notNow = new FocusButton("Not now");
        Widgets.ChainHorizontally(_allow, _notNow);
        row.Add(_allow);
        row.Add(_notNow);
        panel.Add(row);
        _status = Widgets.Label("", Theme.Body, Theme.Muted);
        panel.Add(_status);
        Add(panel);

        _allow.Activated += async (_, _) =>
        {
            _services.Session.Authorize();
            await Navigator.ReplaceAsync(new CameraSetupScreen(_services));
        };
        _notNow.Activated += (_, _) =>
            _status.Text = "The camera stays off. You can allow it later from this screen. Press Back to leave the app.";
    }

    protected override View? InitialFocus => _allow;
}
