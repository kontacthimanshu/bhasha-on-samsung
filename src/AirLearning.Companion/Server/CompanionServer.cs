using System.Diagnostics;
using System.Net.WebSockets;
using AirLearning.Capture.Companion.Protocol;
using AirLearning.Capture.Companion.Security;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Session;
using AirLearning.Vision.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace AirLearning.Companion.Server;

/// <summary>
/// Companion server (T045): TLS (self-signed, pinned by the TV), /pair and /session WebSockets,
/// LAN-only peers, one active TV session, HTTP 401 before upgrade on a bad token, and capture
/// stopped within 500 ms of StopCapture or disconnect. Nothing is ever written to disk except pairing state.
/// </summary>
public sealed class CompanionServer
{
    private readonly CompanionConfig _config;
    private readonly IReadOnlyList<ICameraProvider> _providers;
    private readonly IOperatorConsole _operator;
    private readonly PreviewOptions _preview;
    private readonly Func<IHandTracker?> _trackerFactory;
    private readonly PairingLockout _lockout = new();
    private readonly SessionTokenVerifier _verifier = new();
    private readonly CameraCatalog _cameras;
    private int _sessionActive;
    private int _pairingActive;

    public CompanionServer(CompanionConfig config, IReadOnlyList<ICameraProvider> providers, IOperatorConsole op,
        PreviewOptions? preview = null, Func<IHandTracker?>? trackerFactory = null)
    {
        _config = config;
        _providers = providers;
        _operator = op;
        _preview = preview ?? new PreviewOptions();
        _trackerFactory = trackerFactory ?? (() => null);
        _cameras = new CameraCatalog(providers, op.Info);
    }

    public async Task RunAsync(int port, CancellationToken ct, System.Net.IPAddress? bindAddress = null)
    {
        _cameras.Start(); // probe in the background while the server starts; a TV Hello is then answered from memory
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole().SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(k =>
        {
            // LAN-only binding (T169): loopback + private-LAN interfaces, never 0.0.0.0. Peers are also filtered below.
            foreach (var address in bindAddress is null ? LanFilter.LanBindAddresses() : new[] { bindAddress })
                k.Listen(address, port, l => l.UseHttps(new Microsoft.AspNetCore.Server.Kestrel.Https.HttpsConnectionAdapterOptions
                {
                    ServerCertificate = _config.Certificate,
                    // T201: modern TLS only, never left to OS defaults.
                    SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13,
                }));
        });
        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(10) });
        app.Use(async (ctx, next) =>
        {
            if (!LanFilter.IsAllowed(ctx.Connection.RemoteIpAddress))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next();
        });
        app.Map("/pair", HandlePairAsync);
        app.Map("/session", HandleSessionAsync);
        await app.RunAsync(ct);
    }

    // ---------------------------------------------------------------- pairing
    private async Task HandlePairAsync(HttpContext ctx)
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
        using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
        if (Interlocked.CompareExchange(ref _pairingActive, 1, 0) != 0)
        {
            await WebSocketMessaging.SendAsync(ws, new ErrorMessage(ErrorMessage.PairingAborted, "Another pairing is in progress."), default);
            await WebSocketMessaging.CloseQuietlyAsync(ws, WebSocketCloseStatus.PolicyViolation, "busy");
            return;
        }
        using var cts = new CancellationTokenSource(CompanionPairing.Timeout);
        CompanionPairing? pairing = null;
        try
        {
            pairing = new CompanionPairing(_config.Fingerprint, _config.CompanionId, _lockout);
            _operator.Info($"Pairing request from {ctx.Connection.RemoteIpAddress}.");

            if (await WebSocketMessaging.ReceiveAsync(ws, cts.Token) is not PairCommitMessage commit)
                throw new PairingAbortedException("Expected PairCommit.");
            await WebSocketMessaging.SendAsync(ws, pairing.OnCommit(commit), cts.Token);
            if (await WebSocketMessaging.ReceiveAsync(ws, cts.Token) is not PairRevealMessage reveal)
                throw new PairingAbortedException("Expected PairReveal.");
            pairing.OnReveal(reveal);

            var operatorTask = _operator.ConfirmSasAsync(pairing.Sas!, cts.Token);
            var receiveTask = WebSocketMessaging.ReceiveAsync(ws, cts.Token);
            bool localDone = false, remoteDone = false;
            while (!(localDone && remoteDone))
            {
                var done = await Task.WhenAny(localDone ? Task.Delay(Timeout.Infinite, cts.Token) : operatorTask,
                                              remoteDone ? Task.Delay(Timeout.Infinite, cts.Token) : receiveTask);
                if (!localDone && done == operatorTask)
                {
                    localDone = true;
                    var accepted = await operatorTask;
                    await WebSocketMessaging.SendAsync(ws, pairing.LocalConfirm(accepted), cts.Token);
                    if (!accepted) throw new PairingAbortedException("Operator reported that the numbers differ.");
                }
                else if (!remoteDone && done == receiveTask)
                {
                    remoteDone = true;
                    if (await receiveTask is not PairConfirmMessage confirm) throw new PairingAbortedException("Expected PairConfirm.");
                    pairing.OnRemoteConfirm(confirm);
                }
                else await done; // surfaces cancellation
            }
            var complete = pairing.TryComplete() ?? throw new PairingAbortedException("Pairing not confirmed by both sides.");
            await WebSocketMessaging.SendAsync(ws, complete, cts.Token);
            _config.AddPairing(complete.PairingSecret, ctx.Connection.RemoteIpAddress?.ToString() ?? "tv");
            _operator.Info("Pairing complete. The TV can now connect.");
            await WebSocketMessaging.CloseQuietlyAsync(ws, WebSocketCloseStatus.NormalClosure, "paired");
        }
        catch (Exception e) when (e is PairingAbortedException or OperationCanceledException or ProtocolException or WebSocketException)
        {
            pairing?.Cancel(e.Message);
            var locked = _lockout.IsLocked;
            _operator.Info($"Pairing aborted: {(e is OperationCanceledException ? "timed out" : e.Message)}{(locked ? " — pairing locked for 5 minutes." : "")}");
            try
            {
                await WebSocketMessaging.SendAsync(ws, new ErrorMessage(locked ? ErrorMessage.PairingLocked : ErrorMessage.PairingAborted, e.Message), default);
            }
            catch (Exception) { }
            await WebSocketMessaging.CloseQuietlyAsync(ws, WebSocketCloseStatus.PolicyViolation, "pairing aborted");
        }
        finally
        {
            Interlocked.Exchange(ref _pairingActive, 0);
        }
    }

    // ---------------------------------------------------------------- session
    /// <summary>Returns null when authorized, otherwise the reason (shown to the operator, never the token).</summary>
    private string? Unauthorized(HttpContext ctx)
    {
        var header = ctx.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("PXR ", StringComparison.Ordinal)) return "no PXR authorization header";
        var token = header.Substring(4).Trim();
        if (_config.Pairings.Count == 0) return "no TV is paired";
        var verdicts = new List<TokenVerdict>();
        foreach (var p in _config.Pairings)
        {
            // A token is checked against each paired TV; Verify records the nonce only when the MAC matches.
            var verdict = _verifier.Verify(token, Convert.FromBase64String(p.SecretBase64));
            if (verdict == TokenVerdict.Valid) return null;
            verdicts.Add(verdict);
            if (verdict is TokenVerdict.Replayed or TokenVerdict.Expired) break;
        }
        return "token " + string.Join("/", verdicts) + (verdicts.Contains(TokenVerdict.Expired) ? " (check the TV and PC clocks)" : "");
    }

    private async Task HandleSessionAsync(HttpContext ctx)
    {
        var reason = !ctx.WebSockets.IsWebSocketRequest ? "not a WebSocket request" : Unauthorized(ctx);
        if (reason is not null)
        {
            _operator.Info($"Session refused for {ctx.Connection.RemoteIpAddress}: {reason}.");
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        if (Interlocked.CompareExchange(ref _sessionActive, 1, 0) != 0)
        {
            _operator.Info($"Session refused for {ctx.Connection.RemoteIpAddress}: another TV session is still active.");
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            ctx.Response.Headers["X-Pxr-Reason"] = "session-active";
            return;
        }
        try
        {
            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            _operator.Info($"TV connected from {ctx.Connection.RemoteIpAddress}.");
            await using var session = new TvSession(ws, _cameras, _preview, _trackerFactory(), _operator);
            await session.RunAsync(ctx.RequestAborted);
            _operator.Info("TV disconnected; capture stopped.");
        }
        finally
        {
            Interlocked.Exchange(ref _sessionActive, 0);
        }
    }
}

/// <summary>One authenticated TV connection.</summary>
internal sealed class TvSession : IAsyncDisposable
{
    private readonly WebSocket _ws;
    private readonly CameraCatalog _cameras;
    private readonly IHandTracker? _tracker;
    private readonly IOperatorConsole _operator;
    private readonly PreviewStreamer _streamer;
    private readonly CancellationTokenSource _cts = new();
    private ICameraSession? _capture;
    private Task? _processing;
    private CancellationTokenSource? _captureCts;

    public TvSession(WebSocket ws, CameraCatalog cameras, PreviewOptions preview, IHandTracker? tracker, IOperatorConsole op)
    {
        _ws = ws;
        _cameras = cameras;
        _tracker = tracker;
        _operator = op;
        _streamer = new PreviewStreamer(preview);
    }

    public async Task RunAsync(CancellationToken aborted)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(aborted, _cts.Token);
        var sender = _streamer.RunAsync(_ws, linked.Token);
        try
        {
            while (!linked.IsCancellationRequested)
            {
                var msg = await WebSocketMessaging.ReceiveAsync(_ws, linked.Token);
                if (msg is null) break;
                switch (msg)
                {
                    case HelloMessage hello:
                        if (MessageCodec.CheckHello(hello) is { } err)
                        {
                            await WebSocketMessaging.SendAsync(_ws, err, linked.Token);
                            return;
                        }
                        _streamer.SendControl(await BuildCapabilitiesAsync(linked.Token));
                        break;
                    case SelectCameraMessage select:
                        await StartCaptureAsync(select, linked.Token);
                        break;
                    case StopCaptureMessage:
                        await StopCaptureAsync("Stopped by TV");
                        break;
                    case PingMessage ping:
                        _streamer.SendControl(new PongMessage(ping.TimestampUs, NowUs()));
                        break;
                }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or ProtocolException) { }
        finally
        {
            await StopCaptureAsync("Session closed");
            _cts.Cancel();
            try { await sender; } catch (Exception) { }
            await WebSocketMessaging.CloseQuietlyAsync(_ws, WebSocketCloseStatus.NormalClosure, "bye");
        }
    }

    private static long NowUs() => Core.Primitives.MonotonicTimestamp.Now.Microseconds;

    private async Task<CapabilitiesMessage> BuildCapabilitiesAsync(CancellationToken ct)
    {
        var cams = (await _cameras.GetAsync(ct)).Select(e => new WireCamera(e.Device.Id, e.Device.Name, e.Device.Category.ToString(),
            e.Device.CapturePath.ToString(), e.Capabilities.Modes.Select(m => new WireMode(m.Width, m.Height, m.Fps, m.PixelFormat.ToString())).ToList())).ToList();
        if (cams.Count == 0) _cameras.Refresh(); // nothing found: look again for the TV's next attempt
        var path = cams.Any(c => c.CapturePath == nameof(CapturePath.CompanionHdmiUvc)) ? "CompanionHdmiUvc" : "CompanionUvc";
        return new CapabilitiesMessage(cams, path);
    }

    private async Task StartCaptureAsync(SelectCameraMessage select, CancellationToken ct)
    {
        await StopCaptureAsync("Switching camera");
        if (await _cameras.FindAsync(select.CameraId, ct) is { } found)
        {
            var (p, d) = (found.Provider, found.Device);
            // Authorization is decided by the parent on the TV; an authenticated SelectCamera carries it.
            var request = new CaptureRequest(new CaptureMode(select.Mode.Width, select.Mode.Height, select.Mode.Fps, Pxr.Core.PixelFormat.Rgb24),
                new StaticCameraAuthorization(true), Mirror: false);
            try
            {
                _capture = await p.OpenAsync(d, request, ct);
            }
            catch (Exception e) when (e is CameraDisconnectedException or CameraNotSupportedException)
            {
                _streamer.SendControl(new ErrorMessage(ErrorMessage.CameraDisconnected, e.Message));
                _streamer.SendControl(new CaptureStateMessage(false, null, e.Message));
                return;
            }
            var m = _capture.NegotiatedMode;
            _operator.Info($"Capture started: {d.Name} {m}.");
            _streamer.SendControl(new CaptureStateMessage(true, new WireMode(m.Width, m.Height, m.Fps, m.PixelFormat.ToString())));
            _captureCts = new CancellationTokenSource();
            _processing = Task.Run(() => ProcessAsync(_capture, _captureCts.Token));
            return;
        }
        _streamer.SendControl(new ErrorMessage(ErrorMessage.CameraDisconnected, $"Camera '{select.CameraId}' was not found."));
    }

    private Task ProcessAsync(ICameraSession capture, CancellationToken ct) =>
        new Tracking.TrackingLoop(capture, _tracker, new StreamerSink(_streamer, _operator, _tracker as Vision.Tracking.HandTracker)).RunAsync(ct);

    private sealed class StreamerSink : Tracking.ITrackingSink
    {
        private readonly PreviewStreamer _s;
        private readonly IOperatorConsole _op;
        // Operator status every 5 s: whether the camera delivers a usable picture and whether hands are found in it.
        private readonly System.Diagnostics.Stopwatch _window = System.Diagnostics.Stopwatch.StartNew();
        private long _frames, _framesWithHands;
        private int _maxHands;
        private string _brightness = "-";

        private readonly Vision.Tracking.HandTracker? _tracker;

        public StreamerSink(PreviewStreamer s, IOperatorConsole op, Vision.Tracking.HandTracker? tracker = null) { _s = s; _op = op; _tracker = tracker; }

        public void Observations(ObservationsMessage m)
        {
            _s.SendObservations(m);
            _frames++;
            if (m.Hands.Count > 0) _framesWithHands++;
            _maxHands = Math.Max(_maxHands, m.Hands.Count);
            if (_window.ElapsedMilliseconds < 5000) return;
            _op.Info($"Tracking: {_frames * 1000 / Math.Max(1, _window.ElapsedMilliseconds)} fps, hand found in {_framesWithHands} of {_frames} frames (max {_maxHands} at once), {m.FrameWidth}x{m.FrameHeight}, mean brightness {_brightness}.");
            if (_tracker is not null) _op.Info("  Detail: " + _tracker.TakeSummary());
            _frames = _framesWithHands = 0;
            _maxHands = 0;
            _window.Restart();
        }

        public void Preview(long seq, long ts, Pxr.Core.PxrMatrix rgb)
        {
            if (_window.ElapsedMilliseconds > 4500 && !rgb.IsDisposed && rgb.BytesPerPixel >= 3) _brightness = MeanBrightness(rgb);
            _s.SendPreview(seq, ts, rgb);
        }

        private static string MeanBrightness(Pxr.Core.PxrMatrix rgb)
        {
            long sum = 0, n = 0;
            for (var y = 0; y < rgb.Height; y += 16)
            {
                var row = rgb.GetRow(y);
                for (var x = 0; x + 2 < row.Length; x += 16 * rgb.BytesPerPixel) { sum += row[x] + row[x + 1] + row[x + 2]; n += 3; }
            }
            return n == 0 ? "-" : $"{sum / n}/255";
        }
        private int _statsCount;

        public void Stats(StatsMessage m)
        {
            _s.SendControl(m with { Dropped = m.Dropped + _s.DroppedPreviews });
            if (++_statsCount % 5 == 0)
                _op.Info($"Timing: tracked {m.Fps:0.0} fps, camera frames dropped so far {m.Dropped}, frame age {m.LatencyMs.Capture:0} ms, hand tracking {m.LatencyMs.Track:0} ms, preview encode {m.LatencyMs.Pxr:0} ms.");
        }
        public void Disconnected(string reason)
        {
            _op.Info("Camera disconnected.");
            _s.SendControl(new ErrorMessage(ErrorMessage.CameraDisconnected, reason));
            _s.SendControl(new CaptureStateMessage(false, null, "Camera disconnected"));
        }
    }

    private async Task StopCaptureAsync(string reason)
    {
        var capture = Interlocked.Exchange(ref _capture, null);
        if (capture is null) return;
        _captureCts?.Cancel();
        await capture.StopAsync();
        if (_processing is not null) await Task.WhenAny(_processing, Task.Delay(400));
        await capture.DisposeAsync();
        _streamer.Clear();
        _streamer.SendControl(new CaptureStateMessage(false, null, reason));
        _operator.Info($"Capture stopped ({reason}).");
    }

    public async ValueTask DisposeAsync()
    {
        await StopCaptureAsync("Disposed");
        _cts.Dispose();
    }
}
