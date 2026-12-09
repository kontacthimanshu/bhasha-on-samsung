using System.Runtime.CompilerServices;
using AirLearning.Capture;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using Pxr.Core;
using TM = Tizen.Multimedia;

namespace AirLearning.Tizen.Camera;

/// <summary>
/// Direct TV camera path via <c>Tizen.Multimedia.Camera</c> (T051). Works only when the TV exposes the
/// USB camera to apps and the package holds the camera privilege (research.md R2). Every failure is
/// mapped to an explicit, user-explainable exception and never hidden or replaced with fake input.
/// </summary>
public sealed class TizenCameraProvider : ICameraProvider
{
    private static readonly TM.CameraDevice[] Candidates =
    {
        TM.CameraDevice.CameraDevice0, TM.CameraDevice.CameraDevice1, TM.CameraDevice.CameraDevice2, TM.CameraDevice.CameraDevice3,
    };

    private readonly Func<TM.Display?> _displayFactory;

    /// <param name="displayFactory">Returns the NUI window display for the preview underlay (T059), or null.</param>
    public TizenCameraProvider(Func<TM.Display?>? displayFactory = null) => _displayFactory = displayFactory ?? (() => null);

    public string ProviderId => "tizen-direct";
    public event EventHandler<CameraDeviceEvent>? DeviceChanged;

    public async IAsyncEnumerable<CameraDevice> DiscoverAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Yield();
        foreach (var d in Candidates)
        {
            ct.ThrowIfCancellationRequested();
            TM.CameraDeviceState state;
            try { state = TM.Camera.GetDeviceState(d); }
            catch (Exception e) when (e is NotSupportedException or ArgumentException or TM.CameraException or UnauthorizedAccessException or InvalidOperationException)
            {
                continue; // device slot not present or not accessible
            }
            yield return new CameraDevice($"tizen:{(int)d}", $"TV camera {(int)d} ({state})", CameraCategory.Uvc, CapturePath.TvDirect);
        }
    }

    private static TM.CameraDevice DeviceOf(CameraDevice device) =>
        (TM.CameraDevice)int.Parse(device.Id.Substring("tizen:".Length), System.Globalization.CultureInfo.InvariantCulture);

    internal static TM.Camera Create(TM.CameraDevice d)
    {
        try { return new TM.Camera(d); }
        catch (UnauthorizedAccessException e)
        {
            throw new CameraNotSupportedException("This TV does not allow the app to use the camera (the camera privilege is not granted). Use the companion instead.", e);
        }
        catch (NotSupportedException e)
        {
            throw new CameraNotSupportedException("This TV does not provide camera access to apps. Use the companion instead.", e);
        }
        catch (TM.CameraDeviceNotFoundException e)
        {
            throw new CameraDisconnectedException("The camera was not found. Check the USB connection.", e);
        }
    }

    public Task<CameraCapabilities> GetCapabilitiesAsync(CameraDevice device, CancellationToken ct) => Task.Run(() =>
    {
        using var cam = Create(DeviceOf(device));
        var fps = cam.Capabilities.SupportedPreviewFps.Where(f => f != TM.CameraFps.Auto).Select(FpsValue).DefaultIfEmpty(30).Max();
        var modes = cam.Capabilities.SupportedPreviewResolutions
            .Select(s => new CaptureMode(s.Width, s.Height, fps, PixelFormat.Rgb24))
            .Distinct().OrderBy(m => m.Width * m.Height).ToList();
        var formats = string.Join(",", cam.Capabilities.SupportedPreviewPixelFormats);
        return new CameraCapabilities(modes, SupportsMirroring: true, Notes: $"Preview formats: {formats}");
    }, ct);

    public Task<ICameraSession> OpenAsync(CameraDevice device, CaptureRequest request, CancellationToken ct)
    {
        if (!request.Authorization.IsAuthorized)
        {
            DeviceChanged?.Invoke(this, new CameraDeviceEvent(device, CameraDeviceEventKind.Unauthorized));
            throw new CameraUnauthorizedException();
        }
        return Task.Run<ICameraSession>(() => new TizenCameraSession(Create(DeviceOf(device)), DeviceOf(device), request, _displayFactory(),
            () => DeviceChanged?.Invoke(this, new CameraDeviceEvent(device, CameraDeviceEventKind.Disconnected))), ct);
    }

    internal static double FpsValue(TM.CameraFps f) => f switch
    {
        TM.CameraFps.Fps7 => 7, TM.CameraFps.Fps8 => 8, TM.CameraFps.Fps15 => 15, TM.CameraFps.Fps20 => 20,
        TM.CameraFps.Fps24 => 24, TM.CameraFps.Fps25 => 25, TM.CameraFps.Fps30 => 30, TM.CameraFps.Fps60 => 60,
        TM.CameraFps.Fps90 => 90, TM.CameraFps.Fps120 => 120, _ => 30,
    };

    public ValueTask DisposeAsync() => default;
}

internal sealed class TizenCameraSession : ICameraSession
{
    private readonly TM.Camera _camera;
    private readonly FramePump _pump;
    private readonly Action _onDisconnect;
    private readonly TM.CameraDevice _device;
    private long _seq;
    private int _stopped;

    public TizenCameraSession(TM.Camera camera, TM.CameraDevice device, CaptureRequest request, TM.Display? display, Action onDisconnect)
    {
        _camera = camera;
        _device = device;
        _onDisconnect = onDisconnect;
        _pump = new FramePump(request.QueueCapacity);
        try
        {
            var best = camera.Capabilities.SupportedPreviewResolutions
                .OrderBy(s => Math.Abs(s.Width - request.Preferred.Width) + Math.Abs(s.Height - request.Preferred.Height)).First();
            camera.Settings.PreviewResolution = best;
            var formats = camera.Capabilities.SupportedPreviewPixelFormats.ToList();
            if (formats.Contains(TM.CameraPixelFormat.Nv12)) camera.Settings.PreviewPixelFormat = TM.CameraPixelFormat.Nv12;
            else if (formats.Contains(TM.CameraPixelFormat.I420)) camera.Settings.PreviewPixelFormat = TM.CameraPixelFormat.I420;
            else if (formats.Contains(TM.CameraPixelFormat.Nv21)) camera.Settings.PreviewPixelFormat = TM.CameraPixelFormat.Nv21;
            else throw new CameraNotSupportedException($"No supported preview pixel format (camera offers {string.Join(",", formats)}).");

            var fps = camera.Capabilities.SupportedPreviewFps.Where(f => f != TM.CameraFps.Auto)
                .OrderBy(f => Math.Abs(TizenCameraProvider.FpsValue(f) - request.Preferred.Fps)).FirstOrDefault();
            if (fps != default) camera.Settings.PreviewFps = fps;

            NegotiatedMode = new CaptureMode(best.Width, best.Height, fps == default ? 30 : TizenCameraProvider.FpsValue(fps), PixelFormat.Rgb24);
            if (display is not null)
            {
                camera.Display = display;
                camera.DisplaySettings.Mode = TM.CameraDisplayMode.LetterBox;
                camera.DisplaySettings.Flip = request.Mirror ? TM.Flips.Horizontal : TM.Flips.None;
            }
            camera.Preview += OnPreview;
            TM.Camera.DeviceStateChanged += OnDeviceStateChanged;
            camera.StartPreview();
        }
        catch (Exception e) when (e is not CameraNotSupportedException)
        {
            camera.Dispose();
            throw new CameraNotSupportedException("The TV camera could not start: " + e.Message, e);
        }
    }

    public CaptureMode NegotiatedMode { get; } = new(0, 0, 0, PixelFormat.Rgb24);
    public System.Threading.Channels.ChannelReader<CapturedFrame> Frames => _pump.Reader;
    public CaptureStats Stats => _pump.Stats;

    private void OnPreview(object? sender, TM.PreviewEventArgs e)
    {
        if (Volatile.Read(ref _stopped) == 1) return;
        var f = e.Preview;
        var ts = MonotonicTimestamp.Now;
        PxrMatrix? m = f.Plane switch
        {
            TM.DoublePlane dp => YuvConversion.FromNv12(dp.Y, dp.UV, f.Resolution.Width, f.Resolution.Height, nv21: f.Format == TM.CameraPixelFormat.Nv21),
            TM.TriplePlane tp => YuvConversion.FromI420(tp.Y, tp.U, tp.V, f.Resolution.Width, f.Resolution.Height),
            _ => null,
        };
        if (m is null) return;
        _pump.Publish(new CapturedFrame(Interlocked.Increment(ref _seq), ts, NegotiatedMode, m));
    }

    private void OnDeviceStateChanged(object? sender, TM.CameraDeviceStateChangedEventArgs e)
    {
        if (e.Device == _device && e.State == TM.CameraDeviceState.NotOpened && Volatile.Read(ref _stopped) == 0)
        {
            _pump.Complete(new CameraDisconnectedException());
            _onDisconnect();
        }
    }

    public Task StopAsync()
    {
        if (Interlocked.Exchange(ref _stopped, 1) == 1) return Task.CompletedTask;
        _camera.Preview -= OnPreview;
        TM.Camera.DeviceStateChanged -= OnDeviceStateChanged;
        try { if (_camera.State == TM.CameraState.Preview) _camera.StopPreview(); } catch (Exception) { }
        _camera.Dispose();
        _pump.StopAndDrain();
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);
}
