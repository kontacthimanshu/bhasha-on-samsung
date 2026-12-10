using AirLearning.Capture.Companion;
using AirLearning.Core.Coordinates;
using AirLearning.Core.Diagnostics;
using AirLearning.Core.Primitives;
using AirLearning.Core.Settings;
using AirLearning.Tv.Views;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Inference;
using AirLearning.Vision.Tracking;
using AirLearning.Writing.Rendering;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using Timer = Tizen.NUI.Timer;

namespace AirLearning.Tv.Pipeline;

/// <summary>
/// The live video (companion preview, or the direct-path underlay) plus the hand feed. Tracking
/// results are delivered on the UI thread through <see cref="FrameTracked"/>. Every overlay maps
/// points with <see cref="NormalizedToDisplay"/>, the same transform that places the video.
/// </summary>
internal sealed class TrackingSurface : View
{
    private readonly AppServices _services;
    private readonly Timer _poll = new(15);
    private CameraPreviewView? _preview;
    private bool _mirror;
    private RectF _videoViewport = new(0, 0, 1920, 1080);

    public TrackingSurface(AppServices services, LatencyTracker latency)
    {
        _services = services;
        Size = new Size(1920, 1080);
        _mirror = services.Config.PreviewMode != PreviewMode.NonMirrored;
        Feed = CreateFeed(services, latency, Ink, out var error);
        Error = error;
        if (services.ActiveCapture is CompanionCameraSession companion)
        {
            _preview = new CameraPreviewView { Mirror = _mirror };
            _preview.FrameDecoded = (rgba, w, h) =>
            {
                if (!Ink.IsLearning) { _preview!.FrameDecoded = null; return; }
                Ink.ObserveFrame(rgba, w, h, 4);
            };
            Add(_preview);
            _preview.Start(companion.Previews);
        }
        _poll.Tick += (_, _) => { Drain(); return true; };
        _poll.Start();
    }

    public IHandFeed? Feed { get; }
    /// <summary>Learns the scene's colours from the first frames and then holds one fixed ink colour for the trail.</summary>
    public BackgroundInkPicker Ink { get; } = new();
    public string? Error { get; }
    public event Action<HandTrackingResult>? FrameTracked;
    public bool FeedEnded { get; private set; }
    public event Action<string>? FeedFailed;

    public bool Mirror
    {
        get => _mirror;
        set { _mirror = value; if (_preview is not null) _preview.Mirror = value; }
    }

    public bool VideoVisible
    {
        set { if (_preview is not null) { if (value) _preview.Show(); else _preview.Hide(); } }
    }

    /// <summary>Area of the screen the video occupies (full screen, or the left half in Split mode).</summary>
    public RectF VideoViewport
    {
        get => _videoViewport;
        set
        {
            _videoViewport = value;
            if (_preview is not null)
            {
                _preview.Position = new Position((float)value.X, (float)value.Y);
                _preview.Size = new Size((float)value.Width, (float)value.Height);
            }
        }
    }

    public DisplayTransform Transform
    {
        get
        {
            // Screen coordinates: the preview's own transform is local to its view, so rebuild it on the viewport.
            var (w, h) = _preview?.Transform is { } t ? (t.FrameWidth, t.FrameHeight) : Feed?.FrameSize ?? (1280, 720);
            return new DisplayTransform(Math.Max(1, w), Math.Max(1, h), _videoViewport, mirror: _mirror);
        }
    }

    public Point2 NormalizedToDisplay(Point2 n) => Transform.NormalizedToDisplay(n);

    /// <summary>True when the video is decoded here (companion path), so the letter can be painted into its pixels.</summary>
    public bool CanPaintIntoVideo => _preview is not null;

    /// <summary>Sets what paints into each shown frame: (RGBA, width, height, video rectangle on SCREEN).</summary>
    public void SetFramePainter(Action<byte[], int, int, RectF>? paint)
    {
        if (_preview is null) return;
        _preview.PaintFrame = paint is null ? null : (rgba, w, h, local) =>
            paint(rgba, w, h, new RectF(local.X + _videoViewport.X, local.Y + _videoViewport.Y, local.Width, local.Height));
    }

    private static IHandFeed? CreateFeed(AppServices services, LatencyTracker latency, BackgroundInkPicker ink, out string? error)
    {
        error = null;
        switch (services.ActiveCapture)
        {
            case CompanionCameraSession c:
                return new CompanionHandFeed(c, latency);
            case { } direct:
                try
                {
                    var dir = System.IO.Path.Combine(global::Tizen.Applications.Application.Current.DirectoryInfo.Resource, "models");
                    var manifest = ModelVerification.LoadManifest(dir, "models.tflite.json");
                    var rt = new AirLearning.Tizen.Inference.TizenSingleShotRuntime();
                    var tracker = new HandTracker(rt.Load(manifest["palm-detection"]), rt.Load(manifest["hand-landmark"]));
                    return new DirectTrackingLoop(direct, tracker, services.Diagnostics, ink);
                }
                catch (Exception e) when (e is IOException or ModelVerificationException or KeyNotFoundException or System.Text.Json.JsonException or NotSupportedException)
                {
                    error = $"Hand tracking is not available on this TV: {e.Message}";
                    return null;
                }
            default:
                error = "No camera is running.";
                return null;
        }
    }

    private void Drain()
    {
        if (Feed is null || FeedEnded) return;
        HandTrackingResult? latest = null;
        while (Feed.Results.TryRead(out var r))
        {
            latest = r;
            FrameTracked?.Invoke(r); // every frame reaches the writing state machine (no points skipped)
        }
        if (latest is null && Feed.Results.Completion.IsCompleted)
        {
            FeedEnded = true;
            FeedFailed?.Invoke(Feed.Results.Completion.Exception?.InnerException?.Message ?? "The camera stopped.");
        }
    }

    public async Task StopAsync()
    {
        _poll.Stop();
        _preview?.Stop();
        if (Feed is not null) await Feed.DisposeAsync();
    }

    protected override void Dispose(DisposeTypes type)
    {
        _poll.Stop();
        _poll.Dispose();
        base.Dispose(type);
    }
}
