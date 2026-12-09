using System.Runtime.CompilerServices;
using System.Threading.Channels;
using AirLearning.Capture;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using Pxr.Core;

namespace AirLearning.TestKit.Fakes;

/// <summary>
/// TEST-ONLY camera provider (T034). It plays generated or labelled fixture frames.
/// It exists only in test assemblies and is never registered in production (§4.5).
/// </summary>
public sealed class FakeCameraProvider : ICameraProvider
{
    private readonly Func<long, PxrMatrix> _frameFactory;
    private readonly List<FakeCameraSession> _sessions = new();
    private readonly int _autoEmitIntervalMs;

    public FakeCameraProvider(Func<long, PxrMatrix>? frameFactory = null, CaptureMode? mode = null, int autoEmitIntervalMs = 0)
    {
        _autoEmitIntervalMs = autoEmitIntervalMs;
        Mode = mode ?? new CaptureMode(64, 48, 30, PixelFormat.Rgb24);
        _frameFactory = frameFactory ?? (seq =>
        {
            var m = PxrMatrix.Allocate(Mode.Width, Mode.Height, PixelFormat.Rgb24);
            m.GetWritableRow(0)[0] = (byte)seq;
            m.Freeze();
            return m;
        });
    }

    public CaptureMode Mode { get; }
    public string ProviderId => "fake";
    public CameraDevice Device { get; } = new("fake-0", "Fake camera (test only)", CameraCategory.Webcam, CapturePath.CompanionUvc);
    public IReadOnlyList<FakeCameraSession> Sessions => _sessions;
    public event EventHandler<CameraDeviceEvent>? DeviceChanged;

    public async IAsyncEnumerable<CameraDevice> DiscoverAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Yield();
        yield return Device;
    }

    public Task<CameraCapabilities> GetCapabilitiesAsync(CameraDevice device, CancellationToken ct) =>
        Task.FromResult(new CameraCapabilities(new[] { Mode }, SupportsMirroring: true));

    public Task<ICameraSession> OpenAsync(CameraDevice device, CaptureRequest request, CancellationToken ct)
    {
        if (!request.Authorization.IsAuthorized)
        {
            DeviceChanged?.Invoke(this, new CameraDeviceEvent(device, CameraDeviceEventKind.Unauthorized));
            throw new CameraUnauthorizedException();
        }
        var session = new FakeCameraSession(Mode, _frameFactory, request.QueueCapacity, _autoEmitIntervalMs);
        _sessions.Add(session);
        return Task.FromResult<ICameraSession>(session);
    }

    public void SimulateDisconnect()
    {
        foreach (var s in _sessions) s.Disconnect();
        DeviceChanged?.Invoke(this, new CameraDeviceEvent(Device, CameraDeviceEventKind.Disconnected));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var s in _sessions) await s.DisposeAsync();
    }
}

public sealed class FakeCameraSession : ICameraSession
{
    private readonly FramePump _pump;
    private readonly Func<long, PxrMatrix> _factory;
    private long _seq;
    private readonly List<CapturedFrame> _produced = new();

    private readonly object _gate = new();

    internal FakeCameraSession(CaptureMode mode, Func<long, PxrMatrix> factory, int capacity, int autoEmitIntervalMs = 0)
    {
        NegotiatedMode = mode;
        _factory = factory;
        _pump = new FramePump(capacity);
        if (autoEmitIntervalMs > 0)
            _ = Task.Run(async () =>
            {
                while (Emit()) await Task.Delay(autoEmitIntervalMs);
            });
    }

    public CaptureMode NegotiatedMode { get; }
    public ChannelReader<CapturedFrame> Frames => _pump.Reader;
    public CaptureStats Stats => _pump.Stats;
    public bool Stopped { get; private set; }
    public IReadOnlyList<CapturedFrame> Produced { get { lock (_gate) return _produced.ToList(); } }

    /// <summary>Pushes the next frame (tests drive acquisition explicitly). Returns false once stopped.</summary>
    public bool Emit()
    {
        lock (_gate)
        {
            if (Stopped) return false;
            var seq = ++_seq;
            var frame = new CapturedFrame(seq, MonotonicTimestamp.Now, NegotiatedMode, _factory(seq));
            _produced.Add(frame);
            return _pump.Publish(frame);
        }
    }

    public void Disconnect() { Stopped = true; _pump.Complete(new CameraDisconnectedException()); }

    public Task StopAsync()
    {
        lock (_gate) Stopped = true;
        _pump.StopAndDrain();
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
