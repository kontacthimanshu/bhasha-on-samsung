using System.Diagnostics;
using AirLearning.Capture.Companion.Protocol;
using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;

namespace AirLearning.Companion.Tracking;

/// <summary>Where the loop's results go (the TV session's streamer).</summary>
public interface ITrackingSink
{
    void Observations(ObservationsMessage message);
    void Preview(long seq, long timestampUs, Pxr.Core.PxrMatrix rgb);
    void Stats(StatsMessage message);
    void Disconnected(string reason);
}

/// <summary>
/// Companion tracking loop (T077): consumes the camera session's bounded frame queue, runs the hand
/// tracker, and sends <c>Observations</c> for EVERY tracked frame (even when its preview is dropped),
/// sharing <c>seq</c> with <c>PreviewFrame</c>. Per-stage latency is reported once a second in <c>Stats</c>.
/// Frames are disposed (buffers returned) as soon as they are processed; nothing is stored.
/// </summary>
public sealed class TrackingLoop
{
    private readonly ICameraSession _capture;
    private readonly IHandTracker? _tracker;
    private readonly ITrackingSink _sink;

    public TrackingLoop(ICameraSession capture, IHandTracker? tracker, ITrackingSink sink)
    {
        _capture = capture;
        _tracker = tracker;
        _sink = sink;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        var window = Stopwatch.StartNew();
        long frames = 0;
        double captureMs = 0, pxrMs = 0, trackMs = 0;
        try
        {
            await foreach (var frame in _capture.Frames.ReadAllAsync(ct).ConfigureAwait(false))
            {
                using (frame)
                {
                    frames++;
                    captureMs = (MonotonicTimestamp.Now - frame.Timestamp).TotalMilliseconds;
                    if (_tracker is not null)
                    {
                        var t0 = Stopwatch.GetTimestamp();
                        var result = _tracker.Process(frame);
                        trackMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                        _sink.Observations(ToMessage(frame, result));
                    }
                    var t1 = Stopwatch.GetTimestamp();
                    _sink.Preview(frame.Sequence, frame.Timestamp.Microseconds, frame.Pixels);
                    pxrMs = (Stopwatch.GetTimestamp() - t1) * 1000.0 / Stopwatch.Frequency;
                }
                if (window.ElapsedMilliseconds >= 1000)
                {
                    _sink.Stats(new StatsMessage(frames * 1000.0 / window.ElapsedMilliseconds, _capture.Stats.Dropped,
                        new StageLatency(captureMs, pxrMs, trackMs)));
                    frames = 0;
                    window.Restart();
                }
            }
        }
        catch (CameraDisconnectedException e)
        {
            _sink.Disconnected(e.Message);
        }
        catch (OperationCanceledException) { }
    }

    public static ObservationsMessage ToMessage(CapturedFrame frame, HandTrackingResult result) =>
        new(frame.Sequence, frame.Timestamp.Microseconds, frame.Pixels.Width, frame.Pixels.Height,
            result.Hands.Select(h => new WireHand(h.TrackId, h.Landmarks.Select(l => new[] { l.X, l.Y, l.Z }).ToList(),
                h.Handedness.ToString(), h.HandednessConfidence, h.DetectionConfidence)).ToList());
}
