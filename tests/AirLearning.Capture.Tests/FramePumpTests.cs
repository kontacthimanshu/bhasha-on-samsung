using AirLearning.Capture;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using Pxr.Core;

namespace AirLearning.Capture.Tests;

/// <summary>T033 — bounded frame queue behaviour.</summary>
public class FramePumpTests
{
    internal static CapturedFrame Frame(long seq) =>
        new(seq, new MonotonicTimestamp(seq * 33_333), new CaptureMode(4, 4, 30, PixelFormat.Rgb24),
            PxrMatrix.Allocate(4, 4, PixelFormat.Rgb24));

    [Fact]
    public void Capacity_IsBounded_AndOldestIsDroppedAndDisposed()
    {
        var pump = new FramePump(capacity: 2);
        var frames = Enumerable.Range(1, 5).Select(i => Frame(i)).ToList();
        foreach (var f in frames) Assert.True(pump.Publish(f));

        Assert.Equal(3, pump.Dropped);
        Assert.True(frames[0].IsDisposed && frames[1].IsDisposed && frames[2].IsDisposed);
        Assert.True(pump.Reader.TryRead(out var a));
        Assert.True(pump.Reader.TryRead(out var b));
        Assert.Equal(4, a!.Sequence);
        Assert.Equal(5, b!.Sequence);
        Assert.False(pump.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Completion_PropagatesDisconnect()
    {
        var pump = new FramePump();
        pump.Complete(new CameraDisconnectedException());
        await Assert.ThrowsAsync<CameraDisconnectedException>(async () => await pump.Reader.Completion);
        var late = Frame(9);
        Assert.False(pump.Publish(late));
        Assert.True(late.IsDisposed);
    }

    [Fact]
    public void StopAndDrain_DisposesQueuedFrames()
    {
        var pump = new FramePump(capacity: 3);
        var frames = Enumerable.Range(1, 3).Select(i => Frame(i)).ToList();
        foreach (var f in frames) pump.Publish(f);
        pump.StopAndDrain();
        Assert.All(frames, f => Assert.True(f.IsDisposed));
        Assert.True(pump.IsCompleted);
    }
}
