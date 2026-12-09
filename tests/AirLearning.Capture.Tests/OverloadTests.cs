using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using Pxr.Core;

namespace AirLearning.Capture.Tests;

/// <summary>
/// T173: a 60 fps producer against a 10 fps consumer for 60 simulated seconds. The queue stays
/// bounded, drops are counted, memory does not grow (NFR-007: ≤ 5 MB/hour after warm-up,
/// research R12), and no frame is fabricated.
/// </summary>
[CollectionDefinition("Serial memory measurements", DisableParallelization = true)]
public sealed class SerialMemoryCollection { }

[Collection("Serial memory measurements")]
public class OverloadTests
{
    [Fact]
    public void SixtyFpsIntoTenFps_StaysBounded_CountsDrops_AndDoesNotLeak()
    {
        var pump = new FramePump(capacity: 3);
        var mode = new CaptureMode(320, 240, 60, PixelFormat.Rgb24);
        const int fps = 60, seconds = 60, warmupSeconds = 10;
        // Bookkeeping is preallocated so that it does not count as growth.
        var published = new bool[fps * seconds + 1];
        var consumed = new long[fps * seconds];
        var consumedCount = 0;
        var samples = new List<(double Seconds, double Bytes)>();

        for (long seq = 1; seq <= fps * seconds; seq++)
        {
            var frame = new CapturedFrame(seq, new MonotonicTimestamp(seq * 1_000_000 / fps), mode, PxrMatrix.Allocate(320, 240, PixelFormat.Rgb24));
            pump.Publish(frame);
            published[seq] = true;
            Assert.InRange(pump.Reader.Count, 0, pump.Capacity);

            if (seq % (fps / 10) == 0 && pump.Reader.TryRead(out var f)) // the consumer manages 10 fps
            {
                consumed[consumedCount++] = f.Sequence;
                pump.MarkDelivered();
                f.Dispose();
            }
            // After warm-up, sample the heap every 5 simulated seconds (the fitted linear trend of research R12).
            if (seq >= fps * warmupSeconds && seq % (fps * 5) == 0)
                samples.Add((seq / (double)fps, GC.GetTotalMemory(forceFullCollection: true)));
        }

        Assert.True(pump.Dropped > 0);
        var remaining = 0;
        while (pump.Reader.TryRead(out var r)) { remaining++; r.Dispose(); }
        var taken = consumed.Take(consumedCount).ToList();
        Assert.Equal(fps * seconds, consumedCount + pump.Dropped + remaining);
        Assert.All(taken, s => Assert.True(published[s]));  // nothing fabricated
        Assert.Equal(taken.OrderBy(s => s), taken);          // order preserved, no replays
        Assert.Equal(taken.Distinct().Count(), taken.Count);

        double mx = samples.Average(p => p.Seconds), my = samples.Average(p => p.Bytes);
        var slope = samples.Sum(p => (p.Seconds - mx) * (p.Bytes - my)) / samples.Sum(p => (p.Seconds - mx) * (p.Seconds - mx));
        var growthPerHour = slope * 3600;
        Assert.True(growthPerHour <= 5 * 1024 * 1024, $"heap growth extrapolates to {growthPerHour / 1048576:F1} MB/hour");
    }
}
