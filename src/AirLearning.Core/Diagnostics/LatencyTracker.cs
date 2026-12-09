using AirLearning.Core.Primitives;

namespace AirLearning.Core.Diagnostics;

/// <summary>
/// Capture → trail-visible latency (T086, NFR-004). Ping/Pong gives the offset between the
/// companion's monotonic clock and the TV's; the sample with the smallest round trip is used
/// (NTP-style). Each trail point drawn for a frame records <c>tvNow − (captureTs − offset)</c>.
/// </summary>
public sealed class LatencyTracker
{
    public const string Stage = "capture-to-trail";
    private readonly IDiagnosticsSink _sink;
    private double _bestRttUs = double.MaxValue;

    public LatencyTracker(IDiagnosticsSink sink) => _sink = sink;

    /// <summary>companionClock − tvClock in µs; 0 until a Pong arrives (direct path: same clock).</summary>
    public double OffsetUs { get; private set; }
    public bool HasOffset { get; private set; }

    /// <param name="tvSentUs">TV time when Ping was sent.</param>
    /// <param name="companionUs">Companion time in the Pong.</param>
    /// <param name="tvReceivedUs">TV time when Pong arrived.</param>
    public void OnPong(long tvSentUs, long companionUs, long tvReceivedUs)
    {
        var rtt = tvReceivedUs - tvSentUs;
        if (rtt < 0 || rtt > _bestRttUs) return;
        _bestRttUs = rtt;
        OffsetUs = companionUs - (tvSentUs + rtt / 2.0);
        HasOffset = true;
    }

    /// <summary>Records latency for a frame whose trail point just became visible. Returns the value in ms.</summary>
    public double OnTrailVisible(long captureTimestampUs, MonotonicTimestamp tvNow, bool sameClock = false)
    {
        if (!sameClock && !HasOffset) return double.NaN;
        var captureOnTvClock = captureTimestampUs - (sameClock ? 0 : OffsetUs);
        var ms = (tvNow.Microseconds - captureOnTvClock) / 1000.0;
        if (ms >= 0 && ms < 10_000) _sink.ObserveLatency(Stage, ms);
        return ms;
    }
}
