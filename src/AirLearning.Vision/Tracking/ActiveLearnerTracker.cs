using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;

namespace AirLearning.Vision.Tracking;

public enum LearnerSelectionMode { Parent, AutoSingleHand }

public enum LearnerStatus
{
    /// <summary>No learner selected yet.</summary>
    None,
    /// <summary>The locked hand is visible and unambiguous.</summary>
    Locked,
    /// <summary>Another hand overlaps the locked hand; writing is suspended, never transferred.</summary>
    Ambiguous,
    /// <summary>The locked hand is temporarily not visible (re-association still possible).</summary>
    Lost,
    /// <summary>The learner could not be re-associated; a parent must select again.</summary>
    NeedsSelection,
}

public sealed record LearnerUpdate(LearnerStatus Status, HandObservation? Hand, int? TrackId);

/// <summary>
/// Keeps writing attached to one learner's hand (T075). Other hands, such as a parent's, are ignored.
/// Overlap suspends rather than transfers. After a short loss, the hand may be re-associated only if
/// exactly one hand is near the last position; otherwise a parent must select again.
/// </summary>
public sealed class ActiveLearnerTracker
{
    private int? _trackId;
    private Point2 _lastCenter;
    private double _lastScale = 0.1;
    private MonotonicTimestamp _lastSeen;
    private Handedness _handedness = Handedness.Unknown;

    public ActiveLearnerTracker(TimeSpan? reassociationWindow = null, double reassociationRadiusScales = 2.5, double overlapRadiusScales = 1.2)
    {
        ReassociationWindow = reassociationWindow ?? TimeSpan.FromSeconds(2);
        ReassociationRadiusScales = reassociationRadiusScales;
        OverlapRadiusScales = overlapRadiusScales;
    }

    public TimeSpan ReassociationWindow { get; }
    /// <summary>
    /// When set, a lost learner is followed again as soon as exactly ONE hand is in view and it is the same hand
    /// (left/right) as the learner's, wherever it is and however long it was gone. With two or more hands in view
    /// nothing is adopted: a parent selects again. Off by default (strict: only a short, nearby loss re-associates).
    /// </summary>
    public bool RelockSoleMatchingHand { get; init; }
    public double ReassociationRadiusScales { get; }
    public double OverlapRadiusScales { get; }
    public LearnerSelectionMode? SelectedBy { get; private set; }
    public int? LockedTrackId => _trackId;
    public LearnerStatus Status { get; private set; } = LearnerStatus.None;

    /// <summary>Explicit parent selection of the hand to follow.</summary>
    public void SelectByParent(HandObservation hand)
    {
        Lock(hand, LearnerSelectionMode.Parent);
        Status = LearnerStatus.Locked;
    }

    /// <summary>Selects automatically only when exactly one hand is visible and nothing is selected yet.</summary>
    public bool TryAutoSelect(HandTrackingResult frame)
    {
        if (_trackId is not null || Status == LearnerStatus.NeedsSelection || frame.Hands.Count != 1) return false;
        Lock(frame.Hands[0], LearnerSelectionMode.AutoSingleHand);
        Status = LearnerStatus.Locked;
        return true;
    }

    public void Release()
    {
        _trackId = null;
        SelectedBy = null;
        Status = LearnerStatus.None;
    }

    private void Lock(HandObservation hand, LearnerSelectionMode by)
    {
        _trackId = hand.TrackId;
        SelectedBy = by;
        Remember(hand);
    }

    private void Remember(HandObservation hand)
    {
        _lastCenter = hand.Center;
        _lastScale = Math.Max(0.02, hand.Scale);
        _lastSeen = hand.Timestamp;
        if (hand.Handedness != Handedness.Unknown) _handedness = hand.Handedness;
    }

    private bool SameHand(HandObservation h) =>
        h.Handedness == Handedness.Unknown || _handedness == Handedness.Unknown || h.Handedness == _handedness;

    public LearnerUpdate Process(HandTrackingResult frame)
    {
        if (_trackId is null) return new LearnerUpdate(Status, null, null);

        var mine = frame.Hands.FirstOrDefault(h => h.TrackId == _trackId);
        if (mine is not null)
        {
            var overlapping = frame.Hands.Any(h => h.TrackId != _trackId &&
                h.Center.DistanceTo(mine.Center) < OverlapRadiusScales * Math.Max(mine.Scale, h.Scale));
            Remember(mine);
            Status = overlapping ? LearnerStatus.Ambiguous : LearnerStatus.Locked;
            return new LearnerUpdate(Status, overlapping ? null : mine, _trackId);
        }

        // The locked id is not visible.
        if (RelockSoleMatchingHand && frame.Hands.Count == 1 && SameHand(frame.Hands[0]))
        {
            _trackId = frame.Hands[0].TrackId;
            Remember(frame.Hands[0]);
            Status = LearnerStatus.Locked;
            return new LearnerUpdate(Status, frame.Hands[0], _trackId);
        }
        if (Status == LearnerStatus.NeedsSelection) return new LearnerUpdate(Status, null, _trackId);
        if (frame.Timestamp - _lastSeen > ReassociationWindow)
        {
            Status = LearnerStatus.NeedsSelection;
            return new LearnerUpdate(Status, null, _trackId);
        }
        var near = frame.Hands.Where(h => h.Center.DistanceTo(_lastCenter) < ReassociationRadiusScales * _lastScale
                                       && (h.Handedness == Handedness.Unknown || _handedness == Handedness.Unknown || h.Handedness == _handedness)).ToList();
        if (near.Count == 1 && frame.Hands.Count(h => h.Center.DistanceTo(_lastCenter) < 2 * ReassociationRadiusScales * _lastScale) == 1)
        {
            _trackId = near[0].TrackId;
            Remember(near[0]);
            Status = LearnerStatus.Locked;
            return new LearnerUpdate(Status, near[0], _trackId);
        }
        Status = near.Count > 1 ? LearnerStatus.Ambiguous : LearnerStatus.Lost;
        return new LearnerUpdate(Status, null, _trackId);
    }
}
