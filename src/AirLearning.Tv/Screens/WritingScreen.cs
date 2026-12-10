using AirLearning.Core.Coordinates;
using AirLearning.Core.Diagnostics;
using AirLearning.Core.Primitives;
using AirLearning.Core.Settings;
using AirLearning.Education.Contracts;
using AirLearning.Education.Modes;
using AirLearning.Education.Session;
using AirLearning.Recognition.Contracts;
using AirLearning.Tv.Learning;
using AirLearning.Writing.Model;
using AirLearning.Writing.Reconstruction;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Pipeline;
using AirLearning.Tv.Ui;
using AirLearning.Tv.Views;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Pen;
using AirLearning.Vision.Pipeline;
using AirLearning.Vision.Tracking;
using AirLearning.Writing.StateMachine;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using Timer = Tizen.NUI.Timer;

namespace AirLearning.Tv.Screens;

/// <summary>
/// The air-writing screen (T085). The trail is the learner's real fingertip path, drawn on the video
/// with the same transform as the video, or on the board in canvas-only and split modes.
/// Keys follow contracts/ui-interaction.md: Play/Pause or OK = Done (OK is the pen in Remote mode),
/// Left = undo, Down = clear, Back = cancel, Red = preview on/off, Green = preview mode,
/// Yellow = pause, Blue = stop camera, Up = replay feedback. A key legend is always visible.
/// A completed attempt goes to the <see cref="SessionOrchestrator"/>: real recognition, then
/// feedback for whatever was actually written (US3–US7).
/// </summary>
internal sealed class WritingScreen : Screen
{
    private static readonly PreviewMode[] Modes = { PreviewMode.Mirrored, PreviewMode.NonMirrored, PreviewMode.CanvasOnly, PreviewMode.Split };

    private readonly AppServices _services;
    private readonly TrackingSurface _surface;
    private readonly WritingController _controller;
    private readonly SessionOrchestrator _orchestrator;
    private readonly FeedbackOverlay _feedback;
    private IReadOnlyList<WritingStroke> _lastStrokes = Array.Empty<WritingStroke>();
    private readonly TracingOutlineView _outline = new();
    private readonly TextLabel _target;
    private int _ticks;
    private readonly View _dim = new() { Size = new Size(1920, 1080), BackgroundColor = new Color(0, 0, 0, 0.55f) };
    private readonly View _board = new View { BackgroundColor = new Color(0.97f, 0.96f, 0.92f, 1f) }.Rounded(24);
    private readonly RasterTrailView _trail = new();
    private readonly View _pen = new View { Size = new Size(40, 40) }.Rounded(20);
    /// <summary>Finger-fold pen: the palm circle. Red dot (fingertip) inside it = pen lifted.</summary>
    private readonly View _palm = new View { Size = new Size(100, 100) };
    private static readonly Color PenRed = new(1f, 0.23f, 0.19f, 1f);
    private const uint DefaultVideoInk = 0xFF3B30FF;
    private uint _videoInk = DefaultVideoInk;
    private bool _inkFixed;
    private PenState _shownPen = PenState.Unknown;
    private DateTime _lastDiag = DateTime.MinValue;
    private int _diagFrames, _diagDown, _diagNoTip;
    private readonly TextLabel _learnerLabel;
    private readonly TextLabel _status;
    private readonly TextLabel _pausedBanner;
    private readonly FocusButton _done;
    private readonly Timer _tick = new(50);
    private PreviewMode _mode;
    private RectF _boardRect;
    private bool _previewOn = true;
    private long _okDownAt = -1;

    public WritingScreen(AppServices services, TrackingSurface surface, ActiveLearnerTracker learner, WritingCanvasTransform canvas, LatencyTracker latency,
        ILearningMode? mode = null)
    {
        _services = services;
        _surface = surface;
        BackgroundColor = AppServices.DirectCameraBuild ? Color.Transparent : Color.Black;

        var frame = surface.Feed?.FrameSize ?? (1280, 720);
        var aspect = frame.Height > 0 ? frame.Width / (double)frame.Height : 16.0 / 9.0;
        _controller = new WritingController(services.Config, learner, canvas, _trail, latency, aspect) { SameClock = surface.Feed?.SameClock ?? true };
        Add(_surface);
        Add(_dim);
        Add(_board);
        Add(_outline); // beneath the child's trail
        Add(_trail);
        Add(_palm);
        Add(_pen);
        _palm.Hide();

        _learnerLabel = Widgets.Label("", Theme.Small, wrap: false);
        _learnerLabel.Position = new Position(60, 40);
        _learnerLabel.BackgroundColor = Theme.Panel;
        _learnerLabel.Padding = new Extents(20, 20, 10, 10);
        Add(_learnerLabel);
        Add(new CameraIndicator(services.Session) { Position = new Position(1500, 40) });

        _status = Widgets.Label(StartHint(services.Config.PenMechanism), Theme.Body);
        _status.Position = new Position(60, 120);
        _status.Size = new Size(1300, 110);
        Add(_status);

        _pausedBanner = Widgets.Label("Paused. Press Yellow to continue.", Theme.Heading);
        _pausedBanner.Position = new Position(560, 480);
        _pausedBanner.BackgroundColor = Theme.Panel;
        _pausedBanner.Padding = new Extents(40, 40, 24, 24);
        _pausedBanner.Hide();
        Add(_pausedBanner);

        var legend = Widgets.Label(Legend(services.Config.PenMechanism), Theme.Small, Theme.Muted);
        legend.Position = new Position(60, 990);
        legend.Size = new Size(1800, 60);
        legend.BackgroundColor = Theme.Panel;
        legend.Padding = new Extents(20, 20, 8, 8);
        Add(legend);

        _done = new FocusButton("Done", 300) { Position = new Position(1560, 900) };
        _done.Activated += (_, _) => Done();
        Add(_done);

        _target = Widgets.Label("", Theme.Heading, Theme.Accent, wrap: false);
        _target.FontFamily = Theme.DevanagariFont;
        _target.Position = new Position(1380, 120);
        Add(_target);

        var learning = services.Learning;
        _feedback = new FeedbackOverlay(learning.Stage);
        Add(_feedback);
        _orchestrator = new SessionOrchestrator(_controller.Machine, learning.Knowledge, learning.Feedback,
            learning.LanguagesFor(_controller.Machine), mode ?? learning.Modes.Create(services.Config.Mode, services.Config.Language, services.Config.Difficulty),
            services.Config.Language, services.Config.ReducedMotion);
        // Recognition and feedback finish on worker threads (ConfigureAwait(false) in the libraries): UI work is marshalled.
        _orchestrator.FeedbackStarted += (_, _) => UiThread.Run(() => { if (!_detached) ShowTarget(); });
        services.ConfigChanged += OnConfigChanged;
        services.Session.DurationLimit = TimeSpan.FromMinutes(services.Config.SessionDurationMin);
        services.Session.DurationReached += OnDurationReached;
        _controller.Machine.RecognitionRequested += (_, a) =>
        {
            _status.Text = "Thinking…";
            _feedback.Hide();
            _lastStrokes = new StrokeReconstructor().Reconstruct(a.RawStrokes);
        };
        _orchestrator.Recognized += (_, r) => UiThread.Run(() => { if (!_detached) _status.Text = r.Outcome switch
        {
            RecognitionOutcome.Accepted => r.Number is { } n ? $"You wrote {n.Text}" : $"You wrote {r.Character!.Unicode}",
            RecognitionOutcome.OutOfRange => "Let's stay between 0 and 100.",
            RecognitionOutcome.Incomplete => "Keep going, or press Done when you finish.",
            _ => "Not sure yet. Let's try again!",
        }; });
        _orchestrator.FeedbackStarted += (_, plan) => UiThread.Run(() => { if (!_detached && plan.Kind == FeedbackKind.Success) _feedback.Present(plan, _lastStrokes); });
        learning.Feedback.StepStarted += OnFeedbackStep;
        learning.Feedback.SpeechUnavailable += OnSpeechUnavailable;
        _controller.Machine.StateChanged += (_, s) => OnState(s);
        _surface.FrameTracked += OnFrame;
        _surface.FeedFailed += async msg =>
        {
            _controller.Machine.CameraLost();
            Detach();
            _tick.Stop();
            _surface.FrameTracked -= OnFrame;
            await _surface.StopAsync();
            await _services.StopCameraAsync(); // nothing keeps capturing behind the dialog
            var kind = _services.Config.CameraPath == CameraPath.Companion && !AppServices.DirectCameraBuild ? RecoveryKind.Companion : RecoveryKind.Camera;
            Navigator.Push(new RecoveryDialog(_services, kind, msg));
        };
        _tick.Tick += (_, _) =>
        {
            _controller.Machine.Tick(MonotonicTimestamp.Now);
            if (++_ticks % 20 == 0) _services.Session.CheckDuration(DateTimeOffset.UtcNow); // once a second
            return true;
        };
        _tick.Start();

        _controller.Start();
        ApplyMode(services.Config.PreviewMode);
        ShowTarget();
        if (services.Config.BackgroundDimming) _dim.Show(); else _dim.Hide();
    }

    protected override View? InitialFocus => _done;

    private void OnFeedbackStep(object? sender, (FeedbackPlan Plan, FeedbackStep Step) e) => UiThread.Run(() =>
    {
        if (_detached) return;
        if (e.Step is SpeakStep s) { _feedback.Caption(s.Speech.Text); if (e.Plan.Kind != FeedbackKind.Success) _status.Text = s.Speech.Text; }
    });

    // No audio and no allowed TTS voice: the caption still shows. This is recorded, not faked (§4.5).
    private void OnSpeechUnavailable(object? sender, (FeedbackPlan Plan, SpeechDefinition Speech) e) =>
        _services.Diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.SpeechError, "no-provider:" + e.Speech.Locale));

    /// <summary>Shows "Write: A" for modes with a target, and the outline in Tracing mode.</summary>
    private void ShowTarget()
    {
        var mode = _orchestrator.Mode;
        _target.Text = mode is TargetedMode { Current: { } ex } ? $"Write: {ex.Text}" : "";
        if (mode is TracingMode { Outline: { } o })
        {
            var area = _boardRect.Width > 0 ? _boardRect : new Core.Primitives.RectF(560, 200, 800, 700);
            _outline.ShowOutline(o.Text, area);
        }
        else _outline.Hide();
    }

    private void ChangeLearning(Core.Session.LearningModeId modeId, string languageId)
    {
        _feedback.Hide();
        if (languageId != _orchestrator.Language.LanguageId) _orchestrator.ChangeLanguage(languageId);
        _orchestrator.ChangeMode(_services.Learning.Modes.Create(modeId, languageId, _services.Config.Difficulty));
        ShowTarget();
        _status.Text = $"Mode: {modeId}  ·  {(languageId == "hi" ? "हिन्दी" : "English")}";
    }

    // Settings apply to the next attempt: the current attempt is cancelled, never mixed (T182).
    private void OnConfigChanged(ParentConfiguration old, ParentConfiguration now) => UiThread.Run(() =>
    {
        if (_detached) return;
        if (old.Mode != now.Mode || old.Language != now.Language || old.Difficulty != now.Difficulty) ChangeLearning(now.Mode, now.Language);
        _orchestrator.ReducedMotion = now.ReducedMotion;
        _controller.Machine.Timings = CompletionPolicy.TimingsFrom(now);
        if (old.BackgroundDimming != now.BackgroundDimming) { if (now.BackgroundDimming) _dim.Show(); else _dim.Hide(); }
    });

    private void OnDurationReached(object? sender, EventArgs e) => UiThread.Run(() =>
    {
        if (_detached) return;
        _controller.Machine.Pause(MonotonicTimestamp.Now);
        _pausedBanner.Text = "Time for a break! A grown-up can press Yellow to continue.";
        _pausedBanner.Show();
        _services.Session.ExtendDuration(TimeSpan.FromMinutes(Math.Max(5, _services.Config.SessionDurationMin / 2)));
    });

    private bool _detached;

    private void Detach()
    {
        if (_detached) return;
        _detached = true;
        _surface.SetFramePainter(null);
        _services.Learning.Feedback.StepStarted -= OnFeedbackStep;
        _services.Learning.Feedback.SpeechUnavailable -= OnSpeechUnavailable;
        _services.Learning.Feedback.Stop();
        _services.ConfigChanged -= OnConfigChanged;
        _services.Session.DurationReached -= OnDurationReached;
        _orchestrator.Dispose();
    }

    private static string StartHint(PenMechanism pen) => pen == PenMechanism.FingerFold
        ? "Point your finger up to write. Fold it down (red dot inside the yellow circle) to move without drawing. Press OK when the letter is finished."
        : "Write in the air. Press OK or Play/Pause when you are done.";

    private static string Legend(PenMechanism pen) =>
        (pen switch
        {
            PenMechanism.Remote => "Hold OK: pen down  ·  Play/Pause: Done",
            PenMechanism.FingerFold => "Finger up: write  ·  Finger folded (red in yellow): lift  ·  OK: Done",
            _ => "OK or Play/Pause: Done",
        }) +
        "  ·  Left: Undo  ·  Down: Clear  ·  Up: Replay  ·  Right: Modes  ·  Menu: Settings  ·  Back: Cancel  ·  Red: Preview  ·  Green: View  ·  Yellow: Pause  ·  Blue: Stop camera";

    private void OnFrame(HandTrackingResult frame)
    {
        _controller.OnFrame(frame);
        var f = _controller.Last;
        _learnerLabel.Text = f?.Learner.Status switch
        {
            LearnerStatus.Locked => "Learner locked ✓",
            LearnerStatus.Ambiguous => "Hands are overlapping: writing paused",
            LearnerStatus.Lost => "Looking for the learner's hand…",
            LearnerStatus.NeedsSelection => "Please choose the learner again (Back)",
            _ => "No learner selected",
        };
        UpdateInk();
        var fold = _controller.Pipeline.Pen as FingerFoldPenSource;
        if (fold is not null && f?.Learner.Hand is { } hand && f.Fingertip is not null)
        {
            // The yellow palm circle, drawn with the same mapping as the trail and the red dot.
            var (centre, radiusY) = fold.PalmCircle(hand);
            var c = _controller.DisplayMapping(centre);
            var edge = _controller.DisplayMapping(new Point2(centre.X, centre.Y + radiusY));
            var r = (float)Math.Max(20, Math.Abs(edge.Y - c.Y));
            _palm.Size = new Size(2 * r, 2 * r);
            _palm.Position = new Position((float)c.X - r, (float)c.Y - r);
            _palm.Rounded(r);
            var lifted = f.Fingertip.Pen.State != PenState.Down;
            _palm.BackgroundColor = new Color(0.99f, 0.84f, 0.10f, lifted ? 0.75f : 0.35f);
            _palm.Show();
        }
        else _palm.Hide();
        if (f?.Fingertip is { } tip)
        {
            var p = _controller.DisplayMapping(tip.Position);
            var down = tip.Pen.State == PenState.Down;
            // Writing: big solid red dot. Lifted: small red dot, so the two states are easy to tell apart.
            var size = fold is not null && !down ? 22f : 40f;
            _pen.Size = new Size(size, size);
            _pen.Position = new Position((float)p.X - size / 2, (float)p.Y - size / 2);
            _pen.Rounded(size / 2);
            _pen.BackgroundColor = fold is not null
                ? (down ? PenRed : new Color(1f, 0.23f, 0.19f, 0.6f)) // always the red dot, as the instructions say
                : (down ? PenRed : new Color(1f, 1f, 1f, 0.5f));
            _pen.Show();
            // Tell the learner what the pen is doing, on changes only, without covering a result that is being shown.
            if (fold is not null && tip.Pen.State != _shownPen && tip.Pen.State != PenState.Unknown &&
                _controller.Machine.State is not (WritingState.WaitingForNextInteraction or WritingState.Paused))
                _status.Text = down ? "Pen down: writing" : "Pen lifted: move to where the next line starts and point your finger up. Press OK when the letter is finished.";
            _shownPen = tip.Pen.State;
        }
        else _pen.Hide();
        LogDiagnostics(f, fold);
    }

    // DEBUG builds with a DevLogHost: one line a second, to see on the PC what the pen and the learner lock are doing.
    private void LogDiagnostics(FingertipFrame? f, FingerFoldPenSource? fold)
    {
        _diagFrames++;
        if (f?.Fingertip is null) _diagNoTip++;
        else if (f.Fingertip.Pen.State == PenState.Down) _diagDown++;
        if (DateTime.UtcNow - _lastDiag < TimeSpan.FromSeconds(1)) return;
        var d = fold is not null && f?.Learner.Hand is { } h ? $"{fold.TipToPalm(h):0.00} (circle {fold.PalmRadius:0.00}, write above {fold.DownAbove:0.00})" : "-";
        DevLog.Info($"Writing: {_diagFrames} frames, pen down {_diagDown}, no fingertip {_diagNoTip}, learner {f?.Learner.Status}, tip-to-palm {d}, " +
                    $"state {_controller.Machine.State}, strokes {(_controller.Machine.HasStrokes ? "yes" : "no")}, ink #{_videoInk:X8}, into video {_paintingIntoVideo}");
        _lastDiag = DateTime.UtcNow;
        _diagFrames = _diagDown = _diagNoTip = 0;
    }

    private bool _paintingIntoVideo;

    /// <summary>
    /// On the video, the letter is painted into the camera picture itself (the scene's pixels are replaced by the ink).
    /// On the board, or when the video is hidden or not decoded here, the separate trail layer shows it.
    /// </summary>
    private void UpdateInkTarget()
    {
        var intoVideo = _surface.CanPaintIntoVideo && _previewOn && _mode is not (PreviewMode.CanvasOnly or PreviewMode.Split);
        _paintingIntoVideo = intoVideo;
        _surface.SetFramePainter(intoVideo ? _trail.PaintInto : null);
        if (intoVideo) _trail.Hide(); else _trail.Show();
    }

    /// <summary>Once the scene's colours are learned, the video trail uses the fixed ink that the scene never shows.</summary>
    private void UpdateInk()
    {
        if (_inkFixed || _surface.Ink.Ink is not { } ink) return;
        _inkFixed = true;
        _videoInk = ink;
        if (_mode is not (PreviewMode.CanvasOnly or PreviewMode.Split)) _trail.SetColor(_videoInk);
        DevLog.Info($"Ink fixed from scene colours: #{ink:X8}");
    }

    private void OnState(WritingState s)
    {
        if (s == WritingState.Paused) _pausedBanner.Show();
        else { _pausedBanner.Hide(); _pausedBanner.Text = "Paused. Press Yellow to continue."; }
    }

    private void ApplyMode(PreviewMode mode)
    {
        _mode = mode;
        _services.UpdateConfig(c => c with { PreviewMode = mode });
        _surface.Mirror = mode != PreviewMode.NonMirrored;
        switch (mode)
        {
            case PreviewMode.CanvasOnly:
                _boardRect = new RectF(460, 60, 1000, 900);
                _surface.VideoVisible = false;
                break;
            case PreviewMode.Split:
                _surface.VideoViewport = new RectF(0, 140, 960, 800);
                _boardRect = new RectF(1000, 160, 860, 760);
                _surface.VideoVisible = _previewOn;
                break;
            default:
                _surface.VideoViewport = new RectF(0, 0, 1920, 1080);
                _boardRect = default;
                _surface.VideoVisible = _previewOn;
                break;
        }
        var onBoard = mode is PreviewMode.CanvasOnly or PreviewMode.Split;
        if (onBoard)
        {
            _board.Position = new Position((float)_boardRect.X, (float)_boardRect.Y);
            _board.Size = new Size((float)_boardRect.Width, (float)_boardRect.Height);
            _board.Show();
            var canvas = _controller.Canvas;
            var r = _boardRect;
            _controller.DisplayMapping = n => { var c = canvas.ToCanvas(n); return new Point2(r.X + c.X * r.Width, r.Y + c.Y * r.Height); };
            _trail.SetColor(0x1D4ED8FF);
        }
        else
        {
            _board.Hide();
            _controller.DisplayMapping = _surface.NormalizedToDisplay;
            _trail.SetColor(_videoInk);
        }
        UpdateInkTarget();
        // Points already drawn were mapped for the previous layout: start a fresh attempt view.
        _controller.Machine.ContextChanged(ContextChange.Mode);
        _status.Text = mode switch
        {
            PreviewMode.Mirrored => "View: mirror",
            PreviewMode.NonMirrored => "View: camera (not mirrored)",
            PreviewMode.CanvasOnly => "View: board only (no video)",
            _ => "View: video and board side by side",
        };
    }

    private void Done()
    {
        _controller.Machine.Done(MonotonicTimestamp.Now);
    }

    private void TogglePreview()
    {
        _previewOn = !_previewOn;
        if (_previewOn) { _services.Session.ShowPreview(); if (_mode != PreviewMode.CanvasOnly) _surface.VideoVisible = true; }
        else { _services.Session.HidePreview(); _surface.VideoVisible = false; }
        UpdateInkTarget();
        _status.Text = _previewOn ? "Preview on" : "Preview hidden: writing still works";
    }

    private void TogglePause()
    {
        var now = MonotonicTimestamp.Now;
        if (_controller.Machine.State == WritingState.Paused) { _controller.Machine.Resume(now); _services.Session.Resume(); }
        else { _controller.Machine.Pause(now); _services.Session.Pause(); }
    }

    private async Task StopCameraAsync()
    {
        Detach();
        _tick.Stop();
        _surface.FrameTracked -= OnFrame;
        await _surface.StopAsync();
        _controller.Machine.Terminate();
        await _services.StopCameraAsync();
        await Navigator.PopAsync();
    }

    public override bool OnRemoteKey(string keyName, bool down)
    {
        var remotePen = _services.Config.PenMechanism == PenMechanism.Remote;
        if (keyName == RemoteKeys.Ok && remotePen)
        {
            // OK is the pen: held = down (after the hold threshold), released = up.
            var now = MonotonicTimestamp.Now.ToTimeSpan();
            if (down && _okDownAt < 0) _okDownAt = (long)now.TotalMilliseconds;
            if (!down) _okDownAt = -1;
            _controller.Keys = new RemoteKeyState(down, down ? TimeSpan.FromMilliseconds(_okDownAt) : TimeSpan.Zero);
            return true;
        }
        if (down) return keyName == RemoteKeys.Ok;
        var now2 = MonotonicTimestamp.Now;
        switch (keyName)
        {
            case RemoteKeys.Ok: Done(); return true;
            case RemoteKeys.Left: _controller.Machine.Undo(now2); return true;
            case RemoteKeys.Down: _controller.Machine.Clear(); _feedback.Hide(); return true;
            case RemoteKeys.Up: _ = _orchestrator.ReplayAsync(); return true;
            case RemoteKeys.Right: Navigator.Push(new ModeSelectScreen(_services, ChangeLearning)); return true;
            case RemoteKeys.Red: TogglePreview(); return true;
            case RemoteKeys.Green: ApplyMode(Modes[(Array.IndexOf(Modes, _mode) + 1) % Modes.Length]); return true;
            case RemoteKeys.Yellow: TogglePause(); return true;
            case RemoteKeys.Blue: _ = StopCameraAsync(); return true;
        }
        if (RemoteKeys.IsDone(keyName)) { Done(); return true; }
        if (RemoteKeys.IsBack(keyName))
        {
            if (_controller.Machine.HasStrokes) { _controller.Machine.Cancel(); _status.Text = "Cancelled. Write again when ready."; }
            else _ = StopCameraAsync();
            return true;
        }
        return false;
    }

    public override async Task OnClosingAsync()
    {
        Detach();
        _tick.Stop();
        _surface.FrameTracked -= OnFrame;
        await _surface.StopAsync();
        if (_services.Session.CaptureActive) await _services.StopCameraAsync();
    }
}
