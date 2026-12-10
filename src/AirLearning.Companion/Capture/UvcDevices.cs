using System.Diagnostics;
using AirLearning.Capture;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using OpenCvSharp;
using PixelFormat = Pxr.Core.PixelFormat;

namespace AirLearning.Companion.Capture;

/// <summary>Shared OpenCV VideoCapture access used by the UVC and HDMI-UVC providers.</summary>
internal static class UvcDevices
{
    /// <summary>
    /// DirectShow on Windows. Media Foundation (MSMF) took 13 s to open and 41 s to set a mode on one of the owner's
    /// webcams; DirectShow did both in under 2 s for every camera (measured 2026-12-09). Probing and capture use the
    /// same backend because device indices are per backend.
    /// </summary>
    public static VideoCaptureAPIs Backend =>
        OperatingSystem.IsWindows() ? VideoCaptureAPIs.DSHOW : OperatingSystem.IsLinux() ? VideoCaptureAPIs.V4L2 : VideoCaptureAPIs.ANY;

    /// <summary>Common capture modes probed by setting and reading back (OpenCV cannot list modes).</summary>
    public static readonly (int W, int H, double Fps)[] Candidates =
    {
        (640, 480, 30), (1280, 720, 30), (1920, 1080, 30), (1280, 720, 60), (1920, 1080, 60),
    };

    public static bool Exists(int index)
    {
        using var cap = new VideoCapture(index, Backend);
        return cap.IsOpened();
    }

    public static CameraCapabilities ProbeModes(int index)
    {
        using var cap = new VideoCapture(index, Backend);
        if (!cap.IsOpened()) throw new CameraDisconnectedException($"Camera {index} is not available.");
        var modes = new List<CaptureMode>();
        foreach (var c in Candidates)
        {
            cap.Set(VideoCaptureProperties.FrameWidth, c.W);
            cap.Set(VideoCaptureProperties.FrameHeight, c.H);
            cap.Set(VideoCaptureProperties.Fps, c.Fps);
            var m = new CaptureMode((int)cap.Get(VideoCaptureProperties.FrameWidth), (int)cap.Get(VideoCaptureProperties.FrameHeight),
                Math.Round(cap.Get(VideoCaptureProperties.Fps), 1), PixelFormat.Rgb24);
            if (m.Width > 0 && m.Height > 0 && !modes.Contains(m)) modes.Add(m);
        }
        return new CameraCapabilities(modes, SupportsMirroring: true, Notes: "Modes probed by set/read-back; the device may round requests.");
    }

    public static ICameraSession Open(int index, CaptureRequest request)
    {
        if (!request.Authorization.IsAuthorized) throw new CameraUnauthorizedException();
        var cap = new VideoCapture(index, Backend);
        if (!cap.IsOpened())
        {
            cap.Dispose();
            throw new CameraDisconnectedException($"Camera {index} could not be opened.");
        }
        // Compressed frames: raw YUY2 at 1280x720 does not fit through USB 2 above ~10 fps, and at 10 fps a moving
        // hand leaves the tracker's search area between frames. Cameras without MJPG ignore this request.
        cap.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC('M', 'J', 'P', 'G'));
        cap.Set(VideoCaptureProperties.FrameWidth, request.Preferred.Width);
        cap.Set(VideoCaptureProperties.FrameHeight, request.Preferred.Height);
        cap.Set(VideoCaptureProperties.Fps, request.Preferred.Fps);
        var negotiated = new CaptureMode((int)cap.Get(VideoCaptureProperties.FrameWidth), (int)cap.Get(VideoCaptureProperties.FrameHeight),
            Math.Round(cap.Get(VideoCaptureProperties.Fps), 1), PixelFormat.Rgb24);
        return new UvcCameraSession(cap, negotiated, request.QueueCapacity, request.Mirror);
    }
}

/// <summary>
/// One running UVC capture: a dedicated thread reads frames, converts BGR → Rgb24 PXR into pooled
/// buffers with a monotonic timestamp, and publishes through the bounded <see cref="FramePump"/>.
/// </summary>
internal sealed class UvcCameraSession : ICameraSession
{
    private readonly VideoCapture _cap;
    private readonly FramePump _pump;
    private readonly Thread _thread;
    private readonly CancellationTokenSource _cts = new();
    private readonly bool _mirror;
    private long _seq;
    private int _stopped;

    public UvcCameraSession(VideoCapture cap, CaptureMode negotiated, int capacity, bool mirror)
    {
        _cap = cap;
        _mirror = mirror;
        NegotiatedMode = negotiated;
        _pump = new FramePump(capacity);
        _thread = new Thread(Loop) { IsBackground = true, Name = "uvc-capture" };
        _thread.Start();
    }

    public CaptureMode NegotiatedMode { get; }
    public System.Threading.Channels.ChannelReader<CapturedFrame> Frames => _pump.Reader;
    public CaptureStats Stats => _pump.Stats;

    private unsafe void Loop()
    {
        using var mat = new Mat();
        var failures = 0;
        while (!_cts.IsCancellationRequested)
        {
            bool ok;
            try { ok = _cap.Read(mat) && !mat.Empty(); }
            catch (Exception) { ok = false; }
            if (!ok)
            {
                if (++failures >= 30) { _pump.Complete(new CameraDisconnectedException()); return; }
                Thread.Sleep(10);
                continue;
            }
            failures = 0;
            var ts = MonotonicTimestamp.Now;
            if (mat.Type() != MatType.CV_8UC3) continue;
            var stride = (int)mat.Step();
            var span = new ReadOnlySpan<byte>((void*)mat.Data, stride * mat.Rows);
            var pixels = FrameConversion.FromBgr24(span, mat.Cols, mat.Rows, stride);
            if (_cts.IsCancellationRequested) { pixels.Dispose(); break; }
            _pump.Publish(new CapturedFrame(++_seq, ts, NegotiatedMode with { Width = mat.Cols, Height = mat.Rows }, pixels, mirrored: _mirror));
        }
    }

    public Task StopAsync()
    {
        if (Interlocked.Exchange(ref _stopped, 1) == 1) return Task.CompletedTask;
        _cts.Cancel();
        _thread.Join(TimeSpan.FromMilliseconds(400));
        _pump.StopAndDrain();
        _cap.Release();
        _cap.Dispose();
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
