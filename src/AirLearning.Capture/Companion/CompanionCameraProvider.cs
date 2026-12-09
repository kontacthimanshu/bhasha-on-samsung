using System.Net.Security;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Channels;
using AirLearning.Capture.Companion.Protocol;
using AirLearning.Capture.Companion.Security;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Settings;
using Pxr.Core;

namespace AirLearning.Capture.Companion;

/// <summary>Where a paired companion lives and the certificate fingerprint pinned at pairing.</summary>
public sealed record CompanionEndpoint(string Host, int Port, string FingerprintHex, string CompanionId)
{
    public static CompanionEndpoint From(PairedCompanion p) => new(p.Host, p.Port, p.Fingerprint, p.CompanionId);
}

/// <summary>Preview and observation streams of a companion session (frames stay on the companion).</summary>
public interface ICompanionStream
{
    ChannelReader<PreviewFrameMessage> Previews { get; }
    ChannelReader<ObservationsMessage> Observations { get; }
    /// <summary>Latest companion statistics (aggregates only).</summary>
    StatsMessage? LatestStats { get; }
}

/// <summary>
/// TV-side camera provider for the companion path (T048). wss only, certificate accepted only by the
/// pinned SHA-256 fingerprint, session token HMAC'd with the pairing secret from <see cref="ISecretStore"/>.
/// There is no plaintext or unpinned fallback (FR-091).
/// </summary>
public sealed class CompanionCameraProvider : ICameraProvider
{
    private readonly CompanionEndpoint _endpoint;
    private readonly ISecretStore _secrets;
    private readonly string _appVersion;
    private ClientWebSocket? _ws;
    private CapabilitiesMessage? _capabilities;
    private CompanionCameraSession? _session;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public CompanionCameraProvider(CompanionEndpoint endpoint, ISecretStore secrets, string appVersion = "1.0.0")
    {
        _endpoint = endpoint;
        _secrets = secrets;
        _appVersion = appVersion;
    }

    public string ProviderId => "companion";
    public event EventHandler<CameraDeviceEvent>? DeviceChanged;

    private async Task<CapabilitiesMessage> EnsureConnectedAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_ws is { State: WebSocketState.Open } && _capabilities is not null) return _capabilities;
            if (!_secrets.TryGet(SecretKeys.CompanionPairing(_endpoint.CompanionId), out var secret))
                throw new CameraUnauthorizedException("This companion is not paired. Pair it in Settings → Camera.");

            var ws = new ClientWebSocket();
            var pin = _endpoint.FingerprintHex;
            ws.Options.RemoteCertificateValidationCallback = (_, cert, _, _) => CertificatePinning.Matches(cert, pin);
            ws.Options.SetRequestHeader("Authorization", "PXR " + SessionToken.Create(secret, DateTimeOffset.UtcNow));
            try
            {
                await ws.ConnectAsync(new Uri($"wss://{_endpoint.Host}:{_endpoint.Port}/session"), ct).ConfigureAwait(false);
            }
            catch (WebSocketException e)
            {
                ws.Dispose();
                throw new CameraDisconnectedException(
                    "Could not connect to the companion. Check that it is running, on the same network, and still paired.", e);
            }
            await WebSocketMessaging.SendAsync(ws, new HelloMessage(ProtocolInfo.Version, _appVersion, new[] { "nui" }), ct).ConfigureAwait(false);
            var reply = await WebSocketMessaging.ReceiveAsync(ws, ct).ConfigureAwait(false);
            if (reply is ErrorMessage err) { ws.Dispose(); throw new CameraNotSupportedException($"Companion refused: {err.Code} {err.Message}"); }
            _capabilities = reply as CapabilitiesMessage ?? throw new ProtocolException("Expected Capabilities.");
            _ws = ws;
            return _capabilities;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async IAsyncEnumerable<CameraDevice> DiscoverAsync([EnumeratorCancellation] CancellationToken ct)
    {
        var caps = await EnsureConnectedAsync(ct).ConfigureAwait(false);
        foreach (var c in caps.Cameras) yield return ToDevice(c);
    }

    public async Task<CameraCapabilities> GetCapabilitiesAsync(CameraDevice device, CancellationToken ct)
    {
        var caps = await EnsureConnectedAsync(ct).ConfigureAwait(false);
        var cam = caps.Cameras.FirstOrDefault(c => c.Id == device.Id) ?? throw new CameraDisconnectedException($"Camera {device.Name} is no longer available.");
        return new CameraCapabilities(cam.Modes.Select(ToMode).ToList(), SupportsMirroring: true);
    }

    public async Task<ICameraSession> OpenAsync(CameraDevice device, CaptureRequest request, CancellationToken ct)
    {
        if (!request.Authorization.IsAuthorized)
        {
            DeviceChanged?.Invoke(this, new CameraDeviceEvent(device, CameraDeviceEventKind.Unauthorized));
            throw new CameraUnauthorizedException();
        }
        await EnsureConnectedAsync(ct).ConfigureAwait(false);
        var ws = _ws!;
        var mode = request.Preferred;
        await WebSocketMessaging.SendAsync(ws, new SelectCameraMessage(device.Id, new WireMode(mode.Width, mode.Height, mode.Fps, mode.PixelFormat.ToString()), request.Mirror), ct).ConfigureAwait(false);

        // Read until the companion confirms capture (or reports an error).
        while (true)
        {
            var msg = await WebSocketMessaging.ReceiveAsync(ws, ct).ConfigureAwait(false) ?? throw new CameraDisconnectedException();
            switch (msg)
            {
                case CaptureStateMessage { Active: true, NegotiatedMode: { } nm }:
                    _session = new CompanionCameraSession(ws, ToMode(nm), request.QueueCapacity, () =>
                    {
                        DeviceChanged?.Invoke(this, new CameraDeviceEvent(device, CameraDeviceEventKind.Disconnected));
                    });
                    return _session;
                case ErrorMessage err:
                    throw new CameraDisconnectedException($"{err.Code}: {err.Message}");
                case CaptureStateMessage { Active: false } s:
                    throw new CameraDisconnectedException(s.Reason ?? "Capture did not start.");
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_session is not null) await _session.DisposeAsync().ConfigureAwait(false);
        if (_ws is not null)
        {
            await WebSocketMessaging.CloseQuietlyAsync(_ws, WebSocketCloseStatus.NormalClosure, "bye").ConfigureAwait(false);
            _ws.Dispose();
        }
        _gate.Dispose();
    }

    internal static CameraDevice ToDevice(WireCamera c) => new(c.Id, c.Name,
        Enum.TryParse<CameraCategory>(c.Category, out var cat) ? cat : CameraCategory.Unknown,
        Enum.TryParse<CapturePath>(c.CapturePath, out var path) ? path : CapturePath.CompanionUvc);

    internal static CaptureMode ToMode(WireMode m) => new(m.Width, m.Height, m.Fps,
        Enum.TryParse<PixelFormat>(m.PixelFormat, out var f) ? f : PixelFormat.Rgb24);
}

/// <summary>A running companion capture as seen by the TV.</summary>
public sealed class CompanionCameraSession : ICameraSession, ICompanionStream
{
    private readonly ClientWebSocket _ws;
    private readonly Channel<CapturedFrame> _frames = Channel.CreateBounded<CapturedFrame>(1);
    private readonly Channel<PreviewFrameMessage> _previews;
    private readonly Channel<ObservationsMessage> _observations;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _receiver;
    private readonly Action _onDisconnect;
    private long _droppedPreviews;
    private int _stopped;

    internal CompanionCameraSession(ClientWebSocket ws, CaptureMode negotiated, int capacity, Action onDisconnect)
    {
        _ws = ws;
        NegotiatedMode = negotiated;
        _onDisconnect = onDisconnect;
        _previews = Channel.CreateBounded<PreviewFrameMessage>(new BoundedChannelOptions(Math.Max(1, capacity)) { FullMode = BoundedChannelFullMode.DropOldest },
            _ => Interlocked.Increment(ref _droppedPreviews));
        _observations = Channel.CreateBounded<ObservationsMessage>(new BoundedChannelOptions(16) { FullMode = BoundedChannelFullMode.DropOldest });
        _receiver = Task.Run(ReceiveLoop);
    }

    public CaptureMode NegotiatedMode { get; }
    /// <summary>On the companion path frames stay on the companion; this channel never yields and completes when the session ends.</summary>
    public ChannelReader<CapturedFrame> Frames => _frames.Reader;
    public ChannelReader<PreviewFrameMessage> Previews => _previews.Reader;
    public ChannelReader<ObservationsMessage> Observations => _observations.Reader;
    public StatsMessage? LatestStats { get; private set; }
    /// <summary>Raised with (pong, TV receive time µs) for clock-offset estimation (T086).</summary>
    public event Action<PongMessage, long>? PongReceived;
    private readonly SemaphoreSlim _send = new(1, 1);

    /// <summary>Sends a Ping stamped with the TV's monotonic clock.</summary>
    public async Task PingAsync()
    {
        if (Volatile.Read(ref _stopped) == 1 || _ws.State != WebSocketState.Open) return;
        await _send.WaitAsync().ConfigureAwait(false);
        try { await WebSocketMessaging.SendAsync(_ws, new PingMessage(Core.Primitives.MonotonicTimestamp.Now.Microseconds), _cts.Token).ConfigureAwait(false); }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException) { }
        finally { _send.Release(); }
    }
    public CaptureStats Stats => new(0, (LatestStats?.Dropped ?? 0) + Interlocked.Read(ref _droppedPreviews), LatestStats?.Fps ?? 0);

    private async Task ReceiveLoop()
    {
        Exception? error = null;
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                var msg = await WebSocketMessaging.ReceiveAsync(_ws, _cts.Token).ConfigureAwait(false);
                if (msg is null) { error = new CameraDisconnectedException("The companion closed the connection."); break; }
                switch (msg)
                {
                    case PreviewFrameMessage p: _previews.Writer.TryWrite(p); break;
                    case ObservationsMessage o: _observations.Writer.TryWrite(o); break;
                    case StatsMessage s: LatestStats = s; break;
                    case PongMessage pong: PongReceived?.Invoke(pong, Core.Primitives.MonotonicTimestamp.Now.Microseconds); break;
                    case ErrorMessage { Code: ErrorMessage.CameraDisconnected } e: error = new CameraDisconnectedException(e.Message); break;
                    case CaptureStateMessage { Active: false } when Volatile.Read(ref _stopped) == 1: break;
                    case CaptureStateMessage { Active: false } s2: error ??= new CameraDisconnectedException(s2.Reason ?? "Capture stopped."); break;
                }
                if (error is not null) break;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is WebSocketException or ProtocolException)
        {
            error = new CameraDisconnectedException("Lost connection to the companion.", e);
        }
        if (error is not null && Volatile.Read(ref _stopped) == 0) _onDisconnect();
        _frames.Writer.TryComplete(Volatile.Read(ref _stopped) == 1 ? null : error);
        _previews.Writer.TryComplete(Volatile.Read(ref _stopped) == 1 ? null : error);
        _observations.Writer.TryComplete(Volatile.Read(ref _stopped) == 1 ? null : error);
    }

    public async Task StopAsync()
    {
        if (Interlocked.Exchange(ref _stopped, 1) == 1) return;
        try
        {
            await _send.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_ws.State == WebSocketState.Open)
                    await WebSocketMessaging.SendAsync(_ws, new StopCaptureMessage(), CancellationToken.None).ConfigureAwait(false);
            }
            finally { _send.Release(); }
        }
        catch (WebSocketException) { }
        _cts.Cancel();
        try { await _receiver.ConfigureAwait(false); } catch (Exception) { }
        while (_previews.Reader.TryRead(out _)) { }
        while (_observations.Reader.TryRead(out _)) { }
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);
}
