using AirLearning.Capture.Companion.Protocol;
using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Tracking;

namespace AirLearning.Vision.Pipeline;

/// <summary>One frame's result for the writing layer.</summary>
public sealed record FingertipFrame(LearnerUpdate Learner, FingertipObservation? Fingertip, HandTrackingResult Frame);

/// <summary>
/// Turns a frame's hand-tracking result into the active learner's fingertip and pen state. Shared by
/// the companion path (observations from the wire) and the direct path (local tracker). Only the
/// locked learner's hand produces a fingertip; other hands, such as a parent's, never do.
/// </summary>
public sealed class FingertipPipeline
{
    public FingertipPipeline(ActiveLearnerTracker learner, IPenStateSource pen)
    {
        Learner = learner;
        Pen = pen;
    }

    public ActiveLearnerTracker Learner { get; }
    public IPenStateSource Pen { get; set; }

    public FingertipFrame Process(HandTrackingResult frame, RemoteKeyState keys)
    {
        var update = Learner.Process(frame);
        if (update.Status != LearnerStatus.Locked || update.Hand is null)
        {
            if (update.Status is LearnerStatus.Lost or LearnerStatus.None) Pen.Reset();
            return new FingertipFrame(update, null, frame);
        }
        var hand = update.Hand;
        var pen = Pen.Evaluate(hand, keys, frame.Timestamp.ToTimeSpan());
        var tip = new FingertipObservation(frame.FrameSequence, frame.Timestamp, hand.IndexFingertip, hand.DetectionConfidence, hand.TrackId, pen);
        return new FingertipFrame(update, tip, frame);
    }

    /// <summary>Converts a companion <c>Observations</c> message to a tracking result. Timestamps are
    /// moved onto the TV clock with <paramref name="companionMinusTvUs"/>.</summary>
    public static HandTrackingResult FromWire(ObservationsMessage m, double companionMinusTvUs = 0)
    {
        var ts = new MonotonicTimestamp(m.TimestampUs - (long)companionMinusTvUs);
        var hands = m.Hands.Select(h => new HandObservation(m.Seq, ts,
            h.Landmarks.Select(l => new Point3(l[0], l[1], l.Length > 2 ? l[2] : 0)).ToArray(),
            Enum.TryParse<Handedness>(h.Handedness, out var hd) ? hd : Handedness.Unknown,
            h.HandednessConf, h.Conf, h.TrackId)).ToList();
        return new HandTrackingResult(m.Seq, ts, hands);
    }
}
