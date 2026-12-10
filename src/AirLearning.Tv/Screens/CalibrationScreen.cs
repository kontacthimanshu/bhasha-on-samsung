using AirLearning.Core.Diagnostics;
using AirLearning.Core.Primitives;
using AirLearning.Core.Settings;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Pipeline;
using AirLearning.Tv.Ui;
using AirLearning.Tv.Views;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Tracking;
using AirLearning.Writing.Calibration;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Screens;

/// <summary>
/// Learner selection and writing-region calibration (T084). Every detected hand is marked. The parent
/// picks the learner's hand with Left/Right and OK; a hand is never chosen without the parent unless
/// only one is visible. The region is then proposed around that hand: arrows move it, Yellow/Blue
/// resize it, and OK confirms. Nothing is stored except the region rectangle (no biometric data).
/// </summary>
internal sealed class CalibrationScreen : Screen
{
    private enum Step { SelectLearner, AdjustRegion }

    private readonly AppServices _services;
    private readonly LatencyTracker _latency;
    private readonly TrackingSurface _surface;
    private readonly View _markers = new() { Size = new Size(1920, 1080) };
    private readonly View _regionBox;
    private readonly TextLabel _instructions;
    private readonly FocusButton _ok;
    private readonly TextLabel _mirrorHint;
    // One learner in front of the TV: when the hand comes back after a loss and it is the only hand in view, writing
    // continues with it. With two or more hands in view a parent still chooses (no hand is ever taken over silently).
    private readonly ActiveLearnerTracker _learner = new() { RelockSoleMatchingHand = true };
    private readonly WritingRegionCalibrator _calibrator;
    private HandTrackingResult? _lastFrame;
    /// <summary>The highlighted hand, by track id: it stays on the same hand as hands move or the tracker's list changes.</summary>
    private int? _highlightId;

    /// <summary>Visible hands from left to right AS SEEN ON SCREEN (mirror view included), so Left/Right move the
    /// highlight in the direction the user presses.</summary>
    private List<HandObservation> ScreenOrder() =>
        _lastFrame is null ? new List<HandObservation>() : _lastFrame.Hands.OrderBy(h => _surface.NormalizedToDisplay(h.Center).X).ToList();

    private int HighlightIndex(List<HandObservation> ordered)
    {
        var i = ordered.FindIndex(h => h.TrackId == _highlightId);
        if (i < 0 && ordered.Count > 0) { i = 0; _highlightId = ordered[0].TrackId; }
        return i;
    }
    private Step _step = Step.SelectLearner;
    /// <summary>Saved areas shorter than this (fraction of the camera height) are replaced by the large centred one.</summary>
    private const double MinComfortableHeight = 0.6;
    private bool _waitingForHand;

    public CalibrationScreen(AppServices services)
    {
        _services = services;
        _latency = new LatencyTracker(services.Diagnostics);
        BackgroundColor = AppServices.DirectCameraBuild ? Color.Transparent : Color.Black;
        _surface = new TrackingSurface(services, _latency);
        Add(_surface);
        Add(_markers);
        var mode = services.ActiveCapture?.NegotiatedMode;
        _calibrator = new WritingRegionCalibrator(mode is null ? 16.0 / 9.0 : (double)mode.Width / mode.Height);
        // Start from a large square in the middle. A saved area is reused only if it is also large: a small
        // one (often proposed around the hand, off to one side) is hard to write in, and the default
        // Samsung Smart Remote has no colour keys to reset it.
        if (services.Config.WritingRegion is { } saved && saved.Height >= MinComfortableHeight) _calibrator.Restore(saved);
        else _calibrator.CentreLarge();

        _regionBox = new View { BackgroundColor = new Color(0.99f, 0.76f, 0.18f, 0.18f) };
        _regionBox.Hide();
        Add(_regionBox);

        _instructions = Widgets.Label("", Theme.Body);
        _instructions.Position = new Position(60, 40);
        _instructions.Size = new Size(1300, 200);
        _instructions.BackgroundColor = Theme.Panel;
        _instructions.Padding = new Extents(24, 24, 16, 16);
        Add(_instructions);

        Add(new CameraIndicator(services.Session) { Position = new Position(1500, 40) });

        _ok = new FocusButton("OK: Select this hand", 600) { Position = new Position(60, 960) };
        _ok.Activated += (_, _) => Confirm();
        Add(_ok);

        // Shown on screen so the setting is discoverable here, not only on the preview screen.
        _mirrorHint = new TextLabel
        {
            Position = new Position(700, 975),
            PixelSize = Theme.Small,
            TextColor = Theme.Text,
            BackgroundColor = Theme.Panel,
            Padding = new Extents(20, 20, 10, 10),
        };
        Add(_mirrorHint);
        ShowMirrorHint();

        _surface.FrameTracked += OnFrame;
        _surface.FeedFailed += msg => _instructions.Text = $"{msg} Press Back to return.";
        UpdateInstructions();
        if (_surface.Error is { } err) _instructions.Text = err + " Press Back to return.";
    }

    protected override View? InitialFocus => _ok;

    public WritingRegionCalibrator Calibrator => _calibrator;

    private void OnFrame(HandTrackingResult frame)
    {
        _lastFrame = frame;
        if (_step == Step.AdjustRegion && !KeepLearner(frame)) return;
        RedrawMarkers();
    }

    /// <summary>
    /// The region step needs no hand: the parent holds the remote, and one person doing both lowers the hand
    /// for longer than the re-association window. The tracker gives a hand a new id once it loses it, so the
    /// lock lapses. Then: no hand, wait; exactly one hand, take it (the tracker's single-hand rule); several
    /// hands, the parent chooses again. Returns false when the screen went back to selection.
    /// </summary>
    private bool KeepLearner(HandTrackingResult frame)
    {
        if (_learner.Process(frame).Status == LearnerStatus.NeedsSelection) _learner.Release();
        if (_learner.Status != LearnerStatus.None) { SetWaitingForHand(false); return true; }
        if (_learner.TryAutoSelect(frame))
        {
            DevLog.Info("Calibration: learner re-acquired (only hand in view)");
            SetWaitingForHand(false);
            return true;
        }
        if (frame.Hands.Count > 1) { BackToSelection(); return false; }
        SetWaitingForHand(true);
        return true;
    }

    private void SetWaitingForHand(bool waiting)
    {
        if (waiting == _waitingForHand) return;
        _waitingForHand = waiting;
        UpdateInstructions();
        if (waiting) _instructions.Text = "Raise the writing hand. " + _instructions.Text;
    }

    private void BackToSelection()
    {
        DevLog.Info("Calibration: learner lost, back to hand selection");
        _learner.Release();
        _waitingForHand = false;
        _step = Step.SelectLearner;
        _highlightId = null;
        _regionBox.Hide();
        UpdateInstructions();
        _instructions.Text = "The learner's hand was lost. " + _instructions.Text;
        RedrawMarkers();
    }

    private void RedrawMarkers()
    {
        while (_markers.ChildCount > 0) _markers.Remove(_markers.GetChildAt(0));
        if (_lastFrame is null) return;
        var hands = ScreenOrder();
        var highlight = HighlightIndex(hands);
        for (var i = 0; i < hands.Count; i++)
        {
            var h = hands[i];
            var c = _surface.NormalizedToDisplay(h.Center);
            var selected = _step == Step.SelectLearner ? i == highlight : h.TrackId == _learner.LockedTrackId;
            var size = selected ? 90f : 60f;
            _markers.Add(new View
            {
                Size = new Size(size, size),
                Position = new Position((float)c.X - size / 2, (float)c.Y - size / 2),
                BackgroundColor = selected ? new Color(0.99f, 0.76f, 0.18f, 0.75f) : new Color(1f, 1f, 1f, 0.35f),
            }.Rounded(size / 2));
            var tip = _surface.NormalizedToDisplay(h.IndexFingertip);
            _markers.Add(new View
            {
                Size = new Size(24, 24),
                Position = new Position((float)tip.X - 12, (float)tip.Y - 12),
                BackgroundColor = selected ? new Color(1f, 0.23f, 0.19f, 1f) : new Color(1f, 1f, 1f, 0.6f),
            }.Rounded(12));
        }
        if (_step == Step.SelectLearner)
            _ok.Text = hands.Count == 0 ? "Waiting for a hand…" : $"OK: Select hand {highlight + 1} of {hands.Count}";
    }

    private void UpdateInstructions()
    {
        _instructions.Text = _step == Step.SelectLearner
            ? "Who is writing? The learner raises their writing hand. Use Left/Right to highlight it, then press OK."
            : "Writing area: Red puts it in the middle, large. Arrows move it, Yellow makes it bigger, Blue smaller. Press OK to start writing.";
        if (_step == Step.AdjustRegion) DrawRegion();
    }

    private void DrawRegion()
    {
        var r = _calibrator.Region;
        var a = _surface.NormalizedToDisplay(new Point2(r.X, r.Y));
        var b = _surface.NormalizedToDisplay(new Point2(r.Right, r.Bottom));
        _regionBox.Position = new Position((float)Math.Min(a.X, b.X), (float)Math.Min(a.Y, b.Y));
        _regionBox.Size = new Size((float)Math.Abs(b.X - a.X), (float)Math.Abs(b.Y - a.Y));
        _regionBox.Show();
    }

    private void Confirm()
    {
        if (_step == Step.SelectLearner)
        {
            var hands = ScreenOrder();
            if (hands.Count == 0) return;
            var hand = hands[HighlightIndex(hands)];
            _learner.SelectByParent(hand);
            _step = Step.AdjustRegion;
            _ok.Text = "OK: Start writing";
            UpdateInstructions();
            return;
        }
        if (_learner.Status is LearnerStatus.None or LearnerStatus.NeedsSelection)
        {
            if (_lastFrame is { } f && f.Hands.Count <= 1)
            {
                _instructions.Text = "Raise the writing hand so the camera can see it, then press OK.";
                return;
            }
            BackToSelection();
            return;
        }
        var canvas = _calibrator.Confirm();
        _services.UpdateConfig(c => c with { WritingRegion = canvas.Region });
        _surface.FrameTracked -= OnFrame;
        var screen = new WritingScreen(_services, _surface, _learner, canvas, _latency);
        Remove(_surface); // the writing screen takes over the live surface (no camera restart)
        _ = Navigator.ReplaceAsync(screen);
    }

    public override bool OnRemoteKey(string keyName, bool down)
    {
        if (down) return false;
        DevLog.Info($"Calibration key: {keyName}"); // which keys this remote really sends (Gate C)
        if (RemoteKeys.IsBack(keyName)) { _ = Navigator.PopAsync(); return true; }
        if (keyName == RemoteKeys.Ok) { Confirm(); return true; }
        if (keyName == RemoteKeys.Green) { ToggleMirror(); return true; }
        if (_step == Step.SelectLearner)
        {
            var ordered = ScreenOrder();
            var n = ordered.Count;
            if (n == 0) return false;
            var at = HighlightIndex(ordered);
            if (keyName == RemoteKeys.Left) { _highlightId = ordered[Math.Max(0, at - 1)].TrackId; RedrawMarkers(); return true; }
            if (keyName == RemoteKeys.Right) { _highlightId = ordered[Math.Min(n - 1, at + 1)].TrackId; RedrawMarkers(); return true; }
            return false;
        }
        const double step = 0.03;
        // The camera faces the learner and the display may be mirrored: arrows move the box as seen on screen.
        var sx = _surface.Mirror ? -1 : 1;
        switch (keyName)
        {
            case RemoteKeys.Left: _calibrator.Move(-step * sx, 0); break;
            case RemoteKeys.Right: _calibrator.Move(step * sx, 0); break;
            case RemoteKeys.Up: _calibrator.Move(0, -step); break;
            case RemoteKeys.Down: _calibrator.Move(0, step); break;
            case RemoteKeys.Yellow: _calibrator.Grow(); break;
            case RemoteKeys.Blue: _calibrator.Shrink(); break;
            case RemoteKeys.Red: _calibrator.CentreLarge(); break;
            default: return false;
        }
        DrawRegion();
        return true;
    }

    /// <summary>
    /// Green flips the preview between mirror view and camera view, and saves the choice. The region and markers
    /// are kept in camera coordinates and only redrawn, so the writing area stays around the same hand.
    /// </summary>
    private void ToggleMirror()
    {
        var mirrored = !_surface.Mirror;
        _services.UpdateConfig(c => c with { PreviewMode = mirrored ? PreviewMode.Mirrored : PreviewMode.NonMirrored });
        _surface.Mirror = mirrored;
        DevLog.Info($"Calibration: mirror {(mirrored ? "ON" : "OFF")}");
        if (_step == Step.AdjustRegion) DrawRegion();
        RedrawMarkers();
        ShowMirrorHint();
    }

    private void ShowMirrorHint() => _mirrorHint.Text = _surface.Mirror ? "Green: Mirror ON" : "Green: Mirror OFF";

    public override async Task OnClosingAsync()
    {
        _surface.FrameTracked -= OnFrame;
        if (_surface.GetParent() == this) await _surface.StopAsync();
    }
}
