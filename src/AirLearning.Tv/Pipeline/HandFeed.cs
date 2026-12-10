using System.Threading.Channels;
using AirLearning.Capture.Companion;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Diagnostics;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Pipeline;
using AirLearning.Writing.Rendering;

namespace AirLearning.Tv.Pipeline;

/// <summary>A stream of per-frame hand-tracking results on the TV clock, from either camera path.</summary>
internal interface IHandFeed : IAsyncDisposable
{
    ChannelReader<HandTrackingResult> Results { get; }
    /// <summary>Frame size of the tracked frames (for the display transform).</summary>
    (int Width, int Height) FrameSize { get; }
    /// <summary>True when frame timestamps already use the TV clock (direct path).</summary>
    bool SameClock { get; }
}

/// <summary>Companion path: Observations from the wire, timestamps moved to the TV clock via Ping/Pong.</summary>
internal sealed class CompanionHandFeed : IHandFeed
{
    private readonly CompanionCameraSession _session;
    private readonly Channel<HandTrackingResult> _out = Channel.CreateBounded<HandTrackingResult>(new BoundedChannelOptions(4) { FullMode = BoundedChannelFullMode.DropOldest });
    private readonly CancellationTokenSource _cts = new();
    private readonly LatencyTracker _latency;
    private readonly Task _pump;
    private readonly Task _pinger;

    public CompanionHandFeed(CompanionCameraSession session, LatencyTracker latency)
    {
        _session = session;
        _latency = latency;
        FrameSize = (session.NegotiatedMode.Width, session.NegotiatedMode.Height);
        _session.PongReceived += OnPong;
        _pump = Task.Run(PumpAsync);
        _pinger = Task.Run(PingLoopAsync);
    }

    public ChannelReader<HandTrackingResult> Results => _out.Reader;
    public (int Width, int Height) FrameSize { get; private set; }
    public bool SameClock => false;

    private void OnPong(Capture.Companion.Protocol.PongMessage pong, long receivedUs) =>
        _latency.OnPong(pong.TimestampUs, pong.PeerTimestampUs, receivedUs);

    private async Task PingLoopAsync()
    {
        try
        {
            // Several quick pings first (best round trip wins), then one every 5 s to follow drift.
            for (var i = 0; !_cts.IsCancellationRequested; i++)
            {
                await _session.PingAsync().ConfigureAwait(false);
                await Task.Delay(i < 8 ? 200 : 5000, _cts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task PumpAsync()
    {
        try
        {
            await foreach (var m in _session.Observations.ReadAllAsync(_cts.Token).ConfigureAwait(false))
            {
                FrameSize = (m.FrameWidth, m.FrameHeight);
                _out.Writer.TryWrite(FingertipPipeline.FromWire(m, _latency.HasOffset ? _latency.OffsetUs : 0));
            }
            _out.Writer.TryComplete();
        }
        catch (OperationCanceledException) { _out.Writer.TryComplete(); }
        catch (Exception e) { _out.Writer.TryComplete(e); }
    }

    public async ValueTask DisposeAsync()
    {
        _session.PongReceived -= OnPong;
        _cts.Cancel();
        try { await Task.WhenAll(_pump, _pinger).ConfigureAwait(false); } catch (Exception) { }
    }
}

/// <summary>
/// Direct path (T078): the same tracking pipeline runs on the TV with <c>TizenSingleShotRuntime</c>,
/// on a worker thread (never the UI thread). Frames are disposed right after tracking.
/// </summary>
internal sealed class DirectTrackingLoop : IHandFeed
{
    private readonly ICameraSession _capture;
    private readonly IHandTracker _tracker;
    private readonly Channel<HandTrackingResult> _out = Channel.CreateBounded<HandTrackingResult>(new BoundedChannelOptions(4) { FullMode = BoundedChannelFullMode.DropOldest });
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    private readonly IDiagnosticsSink _diag;

    private readonly BackgroundInkPicker? _ink;

    public DirectTrackingLoop(ICameraSession capture, IHandTracker tracker, IDiagnosticsSink diagnostics, BackgroundInkPicker? ink = null)
    {
        _capture = capture;
        _ink = ink;
        _tracker = tracker;
        _diag = diagnostics;
        FrameSize = (capture.NegotiatedMode.Width, capture.NegotiatedMode.Height);
        _loop = Task.Factory.StartNew(RunAsync, _cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();
    }

    public ChannelReader<HandTrackingResult> Results => _out.Reader;
    public (int Width, int Height) FrameSize { get; }
    public bool SameClock => true;

    private async Task RunAsync()
    {
        try
        {
            await foreach (var frame in _capture.Frames.ReadAllAsync(_cts.Token).ConfigureAwait(false))
            {
                using (frame)
                {
                    var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    var result = _tracker.Process(frame);
                    if (_ink is { IsLearning: true }) LearnColours(frame.Pixels);
                    _diag.ObserveLatency("tracking", (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                    _out.Writer.TryWrite(result);
                }
            }
            _out.Writer.TryComplete();
        }
        catch (OperationCanceledException) { _out.Writer.TryComplete(); }
        catch (Exception e) { _out.Writer.TryComplete(e); }
    }

    private void LearnColours(Pxr.Core.PxrMatrix pixels)
    {
        if (_ink is not { } ink || pixels.IsDisposed || pixels.BytesPerPixel < 3) return;
        for (var y = 0; y < pixels.Height; y += ink.SampleStep) ink.ObserveRow(pixels.GetRow(y), pixels.Width, pixels.BytesPerPixel);
        ink.EndFrame();
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try { await _loop.ConfigureAwait(false); } catch (Exception) { }
    }
}
