using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;

namespace AirLearning.TestKit.Fakes;

/// <summary>TEST-ONLY synthetic hand landmarks (SYNTHETIC; never evidence).</summary>
public static class SyntheticHands
{
    /// <summary>An upright hand: wrist at (cx, cy+scale), index tip at <paramref name="indexTip"/>, thumb tip offset by <paramref name="pinch"/>×scale.</summary>
    public static HandObservation Hand(int trackId, Point2 indexTip, double scale = 0.12, double pinch = 1.0, long seq = 0, long tUs = 0,
        Handedness handedness = Handedness.Right, double confidence = 0.95)
    {
        var lm = new Point3[21];
        var wrist = new Point2(indexTip.X, indexTip.Y + 1.6 * scale);
        var middleMcp = new Point2(indexTip.X, indexTip.Y + 0.6 * scale);
        for (var i = 0; i < 21; i++)
        {
            var t = i / 20.0;
            lm[i] = new Point3(wrist.X + (indexTip.X - wrist.X) * t + 0.01 * (i % 5), wrist.Y + (indexTip.Y - wrist.Y) * t, 0);
        }
        lm[HandObservation.Wrist] = new Point3(wrist.X, wrist.Y, 0);
        lm[HandObservation.MiddleMcp] = new Point3(middleMcp.X, middleMcp.Y, 0);
        lm[HandObservation.IndexTip] = new Point3(indexTip.X, indexTip.Y, 0);
        lm[HandObservation.ThumbTip] = new Point3(indexTip.X - pinch * scale, indexTip.Y, 0);
        return new HandObservation(seq, new MonotonicTimestamp(tUs), lm, handedness, 0.9, confidence, trackId);
    }

    public static HandTrackingResult Frame(long seq, long tUs, params HandObservation[] hands) =>
        new(seq, new MonotonicTimestamp(tUs), hands.Select(h => h with { FrameSequence = seq, Timestamp = new MonotonicTimestamp(tUs) }).ToList());
}
