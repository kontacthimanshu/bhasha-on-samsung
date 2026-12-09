using System.Threading.Channels;
using AirLearning.Capture.Contracts;

namespace AirLearning.Capture;

/// <summary>
/// Bounded frame queue between acquisition and processing (T033, NFR-006).
/// Under overload the oldest frame is dropped (and disposed, returning its buffer); drops are counted.
/// No frame is ever fabricated to fill a gap.
/// </summary>
public sealed class FramePump
{
    private readonly Channel<CapturedFrame> _channel;
    private long _delivered;
    private long _dropped;
    private long _written;
    private readonly long _startTicks = System.Diagnostics.Stopwatch.GetTimestamp();

    public FramePump(int capacity = 3)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        Capacity = capacity;
        _channel = Channel.CreateBounded<CapturedFrame>(
            new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = false,
                SingleWriter = true,
            },
            dropped =>
            {
                Interlocked.Increment(ref _dropped);
                dropped.Dispose();
            });
    }

    public int Capacity { get; }
    public ChannelReader<CapturedFrame> Reader => _channel.Reader;
    public long Dropped => Interlocked.Read(ref _dropped);
    public long Written => Interlocked.Read(ref _written);
    public bool IsCompleted { get; private set; }

    /// <summary>Publishes a frame. Returns false (and disposes the frame) once the pump is completed.</summary>
    public bool Publish(CapturedFrame frame)
    {
        if (IsCompleted || !_channel.Writer.TryWrite(frame))
        {
            frame.Dispose();
            return false;
        }
        Interlocked.Increment(ref _written);
        return true;
    }

    /// <summary>Call after a consumer finished with a frame (for delivered-frame statistics).</summary>
    public void MarkDelivered() => Interlocked.Increment(ref _delivered);

    public CaptureStats Stats
    {
        get
        {
            var seconds = (System.Diagnostics.Stopwatch.GetTimestamp() - _startTicks) / (double)System.Diagnostics.Stopwatch.Frequency;
            return new CaptureStats(Interlocked.Read(ref _delivered), Dropped, seconds > 0 ? Written / seconds : 0);
        }
    }

    /// <summary>Completes the channel; readers observe <paramref name="error"/> (e.g. <see cref="CameraDisconnectedException"/>).</summary>
    public void Complete(Exception? error = null)
    {
        if (IsCompleted) return;
        IsCompleted = true;
        _channel.Writer.TryComplete(error);
    }

    /// <summary>Completes the pump and disposes every frame still queued, returning their buffers.</summary>
    public void StopAndDrain()
    {
        Complete();
        while (_channel.Reader.TryRead(out var frame)) frame.Dispose();
    }
}
