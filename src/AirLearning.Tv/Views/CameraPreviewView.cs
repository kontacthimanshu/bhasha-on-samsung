using System.Runtime.InteropServices;
using System.Threading.Channels;
using AirLearning.Capture.Companion.Protocol;
using AirLearning.Core.Coordinates;
using AirLearning.Core.Primitives;
using Tizen.NUI;
using Timer = Tizen.NUI.Timer;
using Tizen.NUI.BaseComponents;
using Tizen.Multimedia.Util;

namespace AirLearning.Tv.Views;

/// <summary>
/// Companion-path camera preview (T058). JPEG previews are decoded in memory with Tizen
/// <c>JpegDecoder</c> (never written to storage), shown on a textured quad positioned by the shared
/// <see cref="DisplayTransform"/> (letterbox + mirror). <see cref="DisplayedSeq"/> lets the trail use the same frame.
/// </summary>
internal sealed class CameraPreviewView : View
{
    private readonly RgbaSurfaceView _surface = new(blend: false);
    private readonly Timer _uiTimer = new(16);
    private readonly CancellationTokenSource _cts = new();
    private (byte[] Rgba, int W, int H, long Seq, bool Mirrored)? _pending;
    private readonly object _gate = new();
    private DisplayTransform? _transform;
    private volatile bool _mirror = true;
    private int _received, _decoded, _shown;
    private DateTime _lastReport = DateTime.MinValue;

    public CameraPreviewView()
    {
        Size = new Size(1920, 1080);
        BackgroundColor = Color.Black;
        Add(_surface);
        _uiTimer.Tick += OnTick;
    }

    /// <summary>The sequence number of the preview frame currently on screen.</summary>
    public long DisplayedSeq { get; private set; } = -1;
    public DisplayTransform? Transform => _transform;
    /// <summary>Called on the decode thread with each decoded RGBA frame (before mirroring) while it is wanted.</summary>
    public Action<byte[], int, int>? FrameDecoded { get; set; }
    /// <summary>Called on the UI thread just before a frame is shown: (RGBA in display orientation, width, height,
    /// video rectangle inside this view). Used to paint the letter into the picture.</summary>
    public Action<byte[], int, int, RectF>? PaintFrame { get; set; }
    public event EventHandler? TransformChanged;

    public bool Mirror
    {
        get => _mirror;
        set { _mirror = value; if (_transform is not null) Apply(_transform.WithMirror(value)); }
    }

    public void Start(ChannelReader<PreviewFrameMessage> previews)
    {
        _uiTimer.Start();
        _ = Task.Run(() => DecodeLoop(previews, _cts.Token));
    }

    private async Task DecodeLoop(ChannelReader<PreviewFrameMessage> previews, CancellationToken ct)
    {
        using var decoder = new JpegDecoder();
        decoder.SetColorSpace(global::Tizen.Multimedia.ColorSpace.Rgba8888);
        try
        {
            while (await previews.WaitToReadAsync(ct).ConfigureAwait(false))
            {
                PreviewFrameMessage? latest = null;
                while (previews.TryRead(out var p)) { latest = p; Interlocked.Increment(ref _received); } // decode only the newest frame
                if (latest is null) continue;
                var frames = await decoder.DecodeAsync(latest.Jpeg).ConfigureAwait(false);
                var f = frames.FirstOrDefault();
                if (f is null) { DevLog.Info("Preview: decoder returned no frame"); continue; }
                Interlocked.Increment(ref _decoded);
                // Read Buffer ONCE: BitmapFrame.Buffer may hand out a fresh copy per access, and flipping one copy
                // while showing another left the "mirrored" preview unmirrored on the Q60C (2026-12-09).
                var rgba = f.Buffer;
                var size = f.Size;
                FrameDecoded?.Invoke(rgba, size.Width, size.Height); // colours only: mirroring does not change them
                var mirrored = _mirror;
                if (mirrored) FlipHorizontally(rgba, size.Width, size.Height); // off the UI thread
                lock (_gate) _pending = (rgba, size.Width, size.Height, latest.Seq, mirrored);
            }
        }
        catch (OperationCanceledException) { }
        catch (ChannelClosedException) { }
        catch (Exception ex) { DevLog.Error("Preview decode loop (preview stops)", ex); }
    }

    private bool OnTick(object source, Timer.TickEventArgs e)
    {
        (byte[] Rgba, int W, int H, long Seq, bool Mirrored)? frame;
        lock (_gate) { frame = _pending; _pending = null; }
        if (frame is { } f)
        {
            if (_transform is null || _transform.FrameWidth != f.W || _transform.FrameHeight != f.H)
                Apply(new DisplayTransform(f.W, f.H, new RectF(0, 0, SizeWidth, SizeHeight), mirror: _mirror));
            if (f.Mirrored != _mirror) FlipHorizontally(f.Rgba, f.W, f.H); // mirror toggled while this frame was decoding
            try { PaintFrame?.Invoke(f.Rgba, f.W, f.H, _transform!.VideoRect); }
            catch (Exception ex) { DevLog.Error("Paint ink into frame", ex); }
            try { _surface.Update(f.Rgba, f.W, f.H); _shown++; }
            catch (Exception ex) { DevLog.Error("Preview upload", ex); }
            DisplayedSeq = f.Seq;
            if (DateTime.UtcNow - _lastReport > TimeSpan.FromSeconds(3))
            {
                _lastReport = DateTime.UtcNow;
                DevLog.Info($"Preview: received {_received}, decoded {_decoded}, shown {_shown}, mirror {(_mirror ? "ON" : "OFF")}, last {f.W}x{f.H}, mean RGB {MeanRgb(f.Rgba)}, rect {_transform?.VideoRect}");
            }
        }
        else if (DateTime.UtcNow - _lastReport > TimeSpan.FromSeconds(3))
        {
            _lastReport = DateTime.UtcNow;
            DevLog.Info($"Preview: no new frame; received {_received}, decoded {_decoded}, shown {_shown}");
        }
        return true;
    }

    /// <summary>Mirrors an RGBA8888 frame in place, one row at a time.</summary>
    internal static void FlipHorizontally(byte[] rgba, int width, int height)
    {
        var pixels = MemoryMarshal.Cast<byte, uint>(rgba.AsSpan(0, width * height * 4));
        for (var y = 0; y < height; y++) pixels.Slice(y * width, width).Reverse();
    }

    /// <summary>Average colour of a sparse pixel sample: tells a black source frame from a rendering problem.</summary>
    private static string MeanRgb(byte[] rgba)
    {
        long r = 0, g = 0, b = 0, n = 0;
        for (var i = 0; i + 3 < rgba.Length; i += 4 * 997) { r += rgba[i]; g += rgba[i + 1]; b += rgba[i + 2]; n++; }
        return n == 0 ? "-" : $"{r / n},{g / n},{b / n}";
    }

    private void Apply(DisplayTransform t)
    {
        _transform = t;
        var r = t.VideoRect;
        _surface.Size = new Size((float)r.Width, (float)r.Height);
        _surface.Position = new Position((float)r.X, (float)r.Y);
        // Mirroring flips the pixels (FlipHorizontally), never a negative Scale: DALi on the Tizen 8.0 Q60C did not draw a
        // view with negative scale at all (black preview, 2026-12-09). Same result as DisplayTransform's mirror around the rect centre.
        TransformChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Stop()
    {
        _cts.Cancel();
        _uiTimer.Stop();
    }

    protected override void Dispose(DisposeTypes type)
    {
        Stop();
        _uiTimer.Dispose();
        base.Dispose(type);
    }
}
