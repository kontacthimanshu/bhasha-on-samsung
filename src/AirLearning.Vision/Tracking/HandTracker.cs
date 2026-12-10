using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Preprocessing;

namespace AirLearning.Vision.Tracking;

public sealed record HandTrackerOptions
{
    public double PalmScoreThreshold { get; init; } = 0.5;
    public double PresenceThreshold { get; init; } = 0.6;
    public int MaxHands { get; init; } = 2;
    /// <summary>Run palm detection at least every N frames to find new hands (while below MaxHands).</summary>
    public int RedetectInterval { get; init; } = 10;
    /// <summary>True when frames are NOT mirrored: MediaPipe handedness assumes a mirrored (selfie) image.</summary>
    public bool FramesAreUnmirrored { get; init; } = true;
    /// <summary>
    /// Also run palm detection on overlapping zoomed tiles of the frame, so hands that are small in the picture (young
    /// children, people far from the camera) are found. Costs several palm runs per detection; only while hands are missing.
    /// </summary>
    public bool TiledPalmDetection { get; init; }
    /// <summary>At most this many palm detections are checked with the landmark model per search (best score first).</summary>
    public int MaxCandidates { get; init; } = 6;
}

/// <summary>
/// Two-stage hand tracker (T074), the MediaPipe Hands architecture:
/// - palm detection on the letterboxed full frame, used on start, on loss, and periodically to find new hands;
/// - landmark regression on a rotated ROI carried from frame to frame.
///
/// Track ids are session-local and never a biometric identity. Low presence drops the hand: no
/// observation is fabricated. Landmarks are returned in NormalizedTracking space (un-mirrored).
/// </summary>
public sealed class HandTracker : IHandTracker
{
    public const int LandmarkInputSize = 224;
    private static readonly int[] RoiLandmarks = { 0, 1, 2, 3, 5, 6, 9, 10, 13, 14, 17, 18 };

    private readonly IInferenceModel _palm;
    private readonly IInferenceModel _landmark;
    private readonly HandTrackerOptions _options;
    private readonly float[] _palmInput = new float[PalmDecoder.InputSize * PalmDecoder.InputSize * 3];
    private readonly float[] _palmBoxes = new float[PalmDecoder.AnchorCount * PalmDecoder.Regressors];
    private readonly float[] _palmScores = new float[PalmDecoder.AnchorCount];
    private readonly float[] _lmInput = new float[LandmarkInputSize * LandmarkInputSize * 3];
    private readonly float[] _lmOut = new float[63];
    private readonly float[] _lmPresence = new float[1];
    private readonly float[] _lmHandedness = new float[1];
    private readonly float[] _lmWorld = new float[63];
    /// <summary>Roi = where to look in the next frame (predicted); Seen = the hand's measured box centre in the last frame,
    /// or null right after palm detection (no motion known yet).</summary>
    private readonly List<(int TrackId, Roi Roi, Point2? Seen)> _tracks = new();
    private int _nextTrackId = 1;
    private long _frames;

    private readonly record struct Roi(Point2 Center, double Size, double Rotation);

    public HandTracker(IInferenceModel palm, IInferenceModel landmark, HandTrackerOptions? options = null)
    {
        _palm = palm;
        _landmark = landmark;
        _options = options ?? new HandTrackerOptions();
        _palmIn = new[] { new TensorInput(palm.Descriptor.Inputs[0].Name, _palmInput) };
        _palmOut = new[]
        {
            new TensorOutput(palm.Descriptor.Outputs[0].Name, _palmBoxes),
            new TensorOutput(palm.Descriptor.Outputs[1].Name, _palmScores),
        };
        _lmIn = new[] { new TensorInput(landmark.Descriptor.Inputs[0].Name, _lmInput) };
        var buffers = new[] { _lmOut, _lmPresence, _lmHandedness, _lmWorld };
        _lmOuts = landmark.Descriptor.Outputs.Select((o, i) => new TensorOutput(o.Name, buffers[Math.Min(i, buffers.Length - 1)])).ToArray();
    }

    private readonly TensorInput[] _palmIn;
    private readonly TensorOutput[] _palmOut;
    private readonly TensorInput[] _lmIn;
    private readonly TensorOutput[] _lmOuts;

    public int PalmRuns { get; private set; }
    public int LandmarkRuns { get; private set; }

    // Diagnostics since the last TakeSummary(): no image data, only scores.
    private int _dPalmRuns, _dPalmHits, _dLmRuns, _dLmDrops, _dLeft, _dRight, _dRejected;
    private double _dBestPalm, _dPresenceSum, _dMinPresence = 1;

    /// <summary>One line about why hands are (not) found: palm detector scores and landmark presence. Resets the counters.</summary>
    public string TakeSummary()
    {
        var s = $"palm detector ran {_dPalmRuns}x, found a palm {_dPalmHits}x, best palm score {_dBestPalm:0.00} (needs {_options.PalmScoreThreshold:0.00}); " +
                $"landmarks ran {_dLmRuns}x, hand dropped {_dLmDrops}x (presence avg {(_dLmRuns == 0 ? 0 : _dPresenceSum / _dLmRuns):0.00}, min {_dMinPresence:0.00}, needs {_options.PresenceThreshold:0.00}); " +
                $"palms rejected as not-a-hand {_dRejected}x; seen as left {_dLeft}x, right {_dRight}x";
        _dPalmRuns = _dPalmHits = _dLmRuns = _dLmDrops = _dLeft = _dRight = _dRejected = 0;
        _dBestPalm = _dPresenceSum = 0;
        _dMinPresence = 1;
        return s;
    }

    public void Reset() => _tracks.Clear();

    public HandTrackingResult Process(CapturedFrame frame)
    {
        _frames++;
        var hands = TrackAll(frame);
        // Look for (more) hands when one is missing: at once when nothing is tracked (a fast hand can leave last frame's
        // search area, so it is searched for in this same frame), otherwise every RedetectInterval frames.
        if (_tracks.Count < _options.MaxHands && (hands.Count == 0 || _frames % _options.RedetectInterval == 0))
            hands.AddRange(DetectPalms(frame));
        RemoveDuplicates(hands);
        hands.Sort((a, b) => a.TrackId.CompareTo(b.TrackId));
        return new HandTrackingResult(frame.Sequence, frame.Timestamp, hands);
    }

    private List<HandObservation> TrackAll(CapturedFrame frame)
    {
        var hands = new List<HandObservation>(_tracks.Count);
        for (var i = _tracks.Count - 1; i >= 0; i--)
        {
            var (id, roi, seen) = _tracks[i];
            var obs = RunLandmarks(frame, roi, id);
            if (obs is null) { _tracks.RemoveAt(i); continue; }
            var measured = RoiFromLandmarks(obs.Value.FramePoints);
            _tracks[i] = (id, Predict(measured, seen), measured.Center);
            hands.Add(obs.Value.Observation);
        }
        return hands;
    }

    /// <summary>Removes duplicate tracks that converged onto the same hand.</summary>
    private void RemoveDuplicates(List<HandObservation> hands)
    {
        for (var i = 0; i < hands.Count; i++)
            for (var j = hands.Count - 1; j > i; j--)
                if (hands[i].Center.DistanceTo(hands[j].Center) < 0.5 * Math.Max(hands[i].Scale, hands[j].Scale))
                {
                    var drop = hands[j];
                    _tracks.RemoveAll(t => t.TrackId == drop.TrackId);
                    hands.RemoveAt(j);
                }
    }

    /// <summary>
    /// Finds palms (whole frame, then zoomed tiles) and CONFIRMS each with the landmark model before tracking it, best
    /// score first. Things that look like a palm to the detector (a face, a pattern in the room) are rejected by the
    /// landmark model's presence check and can no longer take the places of real hands. Returns the confirmed hands.
    /// </summary>
    private List<HandObservation> DetectPalms(CapturedFrame frame)
    {
        var px = frame.Pixels;
        var found = new List<(double Score, Roi Roi)>();
        // The whole frame, shrunk to the detector's 192 px: finds adult and older children's hands.
        DetectIn(px, Affine2D.LetterboxToFrame(px.Width, px.Height, PalmDecoder.InputSize), found);
        // Overlapping zoomed tiles: the same detector at about 2.7x magnification, for hands that are small in the picture
        // (a young child's hand, or anyone standing far back). Same model, same score threshold.
        if (_options.TiledPalmDetection)
            foreach (var tile in Tiles(px.Width, px.Height))
                DetectIn(px, tile, found);

        var confirmed = new List<HandObservation>();
        var tried = new List<Roi>();
        foreach (var (_, roi) in found.OrderByDescending(f => f.Score))
        {
            if (_tracks.Count >= _options.MaxHands || tried.Count >= _options.MaxCandidates) break;
            // One try per place: a hand seen in several windows, or a hand already tracked, is not tried again.
            if (_tracks.Any(t => t.Roi.Center.DistanceTo(roi.Center) < 0.5 * Math.Max(t.Roi.Size, roi.Size))) continue;
            if (tried.Any(r => r.Center.DistanceTo(roi.Center) < 0.5 * Math.Max(r.Size, roi.Size))) continue;
            tried.Add(roi);
            var obs = RunLandmarks(frame, roi, _nextTrackId);
            if (obs is null) { _dRejected++; continue; }
            var measured = RoiFromLandmarks(obs.Value.FramePoints);
            _tracks.Add((_nextTrackId++, measured, measured.Center));
            confirmed.Add(obs.Value.Observation);
        }
        return confirmed;
    }

    /// <summary>Square tiles of 2/3 of the frame's short side, overlapping by at least 15 %, covering the whole frame.
    /// Each maps tensor px → frame px.</summary>
    public static IEnumerable<Affine2D> Tiles(int width, int height)
    {
        var side = Math.Max(1, (int)Math.Round(Math.Min(width, height) * 2.0 / 3.0));
        var step = side * 0.85;
        int cols = width <= side ? 1 : (int)Math.Ceiling((width - side) / step) + 1;
        int rows = height <= side ? 1 : (int)Math.Ceiling((height - side) / step) + 1;
        var scale = side / (double)PalmDecoder.InputSize;
        for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                var x0 = cols == 1 ? (width - side) / 2.0 : c * (width - side) / (double)(cols - 1);
                var y0 = rows == 1 ? (height - side) / 2.0 : r * (height - side) / (double)(rows - 1);
                yield return new Affine2D(scale, 0, x0, 0, scale, y0);
            }
    }

    private void DetectIn(Pxr.Core.PxrMatrix px, Affine2D map, List<(double Score, Roi Roi)> found)
    {
        FramePreprocessor.WarpToTensor(px, map, _palmInput, PalmDecoder.InputSize);
        _palm.Run(_palmIn, _palmOut);
        PalmRuns++;
        _dPalmRuns++;
        for (var i = 0; i < _palmScores.Length; i++) _dBestPalm = Math.Max(_dBestPalm, 1 / (1 + Math.Exp(-Math.Max(-100, Math.Min(100, _palmScores[i])))));

        foreach (var d in PalmDecoder.Decode(_palmBoxes, _palmScores, _options.PalmScoreThreshold, maxResults: _options.MaxCandidates))
        {
            Point2 ToFrame(Point2 n) => map.Apply(new Point2(n.X * PalmDecoder.InputSize, n.Y * PalmDecoder.InputSize));
            var c = ToFrame(new Point2(d.Box.X + d.Box.Width / 2, d.Box.Y + d.Box.Height / 2));
            var w = d.Box.Width * PalmDecoder.InputSize * map.A;
            var h = d.Box.Height * PalmDecoder.InputSize * map.E;
            var k0 = ToFrame(d.Keypoints[0]);
            var k2 = ToFrame(d.Keypoints[2]);
            var rotation = NormalizeAngle(Math.PI / 2 - Math.Atan2(-(k2.Y - k0.Y), k2.X - k0.X));
            // MediaPipe palm → hand rect: shift_y = −0.5, scale 2.6, square long side.
            var center = new Point2(c.X + 0.5 * h * Math.Sin(rotation), c.Y - 0.5 * h * Math.Cos(rotation));
            _dPalmHits++;
            found.Add((d.Score, new Roi(center, Math.Max(w, h) * 2.6, rotation)));
        }
    }

    private (HandObservation Observation, Point2[] FramePoints)? RunLandmarks(CapturedFrame frame, Roi roi, int trackId)
    {
        var px = frame.Pixels;
        var map = Affine2D.CropToFrame(roi.Center, roi.Size, roi.Rotation, LandmarkInputSize);
        FramePreprocessor.WarpToTensor(px, map, _lmInput, LandmarkInputSize);
        _landmark.Run(_lmIn, _lmOuts);
        LandmarkRuns++;

        var presence = _lmPresence[0];
        _dLmRuns++;
        _dPresenceSum += presence;
        _dMinPresence = Math.Min(_dMinPresence, presence);
        if (presence < _options.PresenceThreshold) { _dLmDrops++; return null; }

        var framePts = new Point2[21];
        var lms = new Point3[21];
        for (var i = 0; i < 21; i++)
        {
            var f = map.Apply(new Point2(_lmOut[i * 3], _lmOut[i * 3 + 1]));
            framePts[i] = f;
            lms[i] = new Point3(f.X / px.Width, f.Y / px.Height, _lmOut[i * 3 + 2] / LandmarkInputSize);
        }
        double right = _lmHandedness[0];
        if (_options.FramesAreUnmirrored) right = 1 - right;
        var handed = right >= 0.5 ? Handedness.Right : Handedness.Left;
        if (handed == Handedness.Right) _dRight++; else _dLeft++;
        var obs = new HandObservation(frame.Sequence, frame.Timestamp, lms, handed, Math.Max(right, 1 - right), presence, trackId);
        return (obs, framePts);
    }

    /// <summary>
    /// Where to look next: at a low camera frame rate a moving hand travels a large part of its own size between frames
    /// and leaves a box centred on its last position. Assume it keeps its speed, and widen the box with that speed.
    /// </summary>
    private static Roi Predict(Roi measured, Point2? previous)
    {
        if (previous is not { } prev) return measured;
        var vx = measured.Center.X - prev.X;
        var vy = measured.Center.Y - prev.Y;
        var speed = Math.Sqrt(vx * vx + vy * vy);
        // A jump larger than the box itself is more likely a bad frame than real motion: do not extrapolate it.
        if (speed > measured.Size) return measured;
        var grow = 1 + Math.Min(0.5, speed / measured.Size);
        return measured with { Center = new Point2(measured.Center.X + 0.8 * vx, measured.Center.Y + 0.8 * vy), Size = measured.Size * grow };
    }

    private static Roi RoiFromLandmarks(Point2[] pts)
    {
        var rotation = NormalizeAngle(Math.PI / 2 - Math.Atan2(-(pts[9].Y - pts[0].Y), pts[9].X - pts[0].X));
        var cos = Math.Cos(-rotation);
        var sin = Math.Sin(-rotation);
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var i in RoiLandmarks)
        {
            var p = pts[i];
            var rx = p.X * cos - p.Y * sin;
            var ry = p.X * sin + p.Y * cos;
            minX = Math.Min(minX, rx); maxX = Math.Max(maxX, rx); minY = Math.Min(minY, ry); maxY = Math.Max(maxY, ry);
        }
        var rcx = (minX + maxX) / 2;
        var rcy = (minY + maxY) / 2;
        var w = maxX - minX;
        var h = maxY - minY;
        // back to frame space
        var c2 = Math.Cos(rotation);
        var s2 = Math.Sin(rotation);
        var center = new Point2(rcx * c2 - rcy * s2, rcx * s2 + rcy * c2);
        // MediaPipe landmarks → ROI: shift_y = −0.1, scale 2.0, square long side.
        center = new Point2(center.X + 0.1 * h * Math.Sin(rotation), center.Y - 0.1 * h * Math.Cos(rotation));
        return new Roi(center, Math.Max(w, h) * 2.0, rotation);
    }

    private static double NormalizeAngle(double a) => a - 2 * Math.PI * Math.Floor((a + Math.PI) / (2 * Math.PI));
}
