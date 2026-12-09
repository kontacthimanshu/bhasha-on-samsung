using AirLearning.Core.Diagnostics;
using AirLearning.Core.Primitives;

namespace AirLearning.Core.Tests;

public class LatencyTrackerTests
{
    [Fact]
    public void ClockOffset_FromBestRoundTrip_GivesTrueLatency()
    {
        var diag = new InMemoryDiagnostics();
        var t = new LatencyTracker(diag);
        const long offset = 5_000_000; // companion clock is 5 s ahead
        // Two pings: a slow one (asymmetric, 40 ms) and a fast one (4 ms). The fast one wins.
        t.OnPong(tvSentUs: 1_000_000, companionUs: 1_000_000 + offset + 35_000, tvReceivedUs: 1_040_000);
        t.OnPong(tvSentUs: 2_000_000, companionUs: 2_000_000 + offset + 2_000, tvReceivedUs: 2_004_000);
        Assert.Equal(offset, t.OffsetUs, 0);

        // A frame captured at TV-time 3.000 s becomes visible at 3.120 s → 120 ms.
        var ms = t.OnTrailVisible(captureTimestampUs: 3_000_000 + offset, new MonotonicTimestamp(3_120_000));
        Assert.Equal(120, ms, 1);
        Assert.Equal(1, diag.Snapshot().Latencies[LatencyTracker.Stage].Count);
    }

    [Fact]
    public void WithoutOffset_NothingIsRecorded_UnlessSameClock()
    {
        var diag = new InMemoryDiagnostics();
        var t = new LatencyTracker(diag);
        Assert.True(double.IsNaN(t.OnTrailVisible(1000, new MonotonicTimestamp(2000))));
        Assert.Equal(1, t.OnTrailVisible(1000, new MonotonicTimestamp(2000), sameClock: true), 3);
    }
}
