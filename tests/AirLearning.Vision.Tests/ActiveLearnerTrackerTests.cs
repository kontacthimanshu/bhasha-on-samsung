using AirLearning.Core.Primitives;
using AirLearning.TestKit.Fakes;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Tracking;
using static AirLearning.TestKit.Fakes.SyntheticHands;

namespace AirLearning.Vision.Tests;

/// <summary>T064.</summary>
public class ActiveLearnerTrackerTests
{
    [Fact]
    public void OnlyTheLockedTrack_FeedsObservations_SecondHandIgnored()
    {
        var t = new ActiveLearnerTracker();
        var child = Hand(1, new Point2(0.3, 0.5));
        t.SelectByParent(child);
        var parent = Hand(2, new Point2(0.8, 0.4));
        var u = t.Process(Frame(1, 33_000, child, parent));
        Assert.Equal(LearnerStatus.Locked, u.Status);
        Assert.Equal(1, u.Hand!.TrackId);
    }

    [Fact]
    public void Overlap_Suspends_NeverTransfers()
    {
        var t = new ActiveLearnerTracker();
        t.SelectByParent(Hand(1, new Point2(0.3, 0.5)));
        var u = t.Process(Frame(1, 33_000, Hand(1, new Point2(0.30, 0.5)), Hand(2, new Point2(0.33, 0.52))));
        Assert.Equal(LearnerStatus.Ambiguous, u.Status);
        Assert.Null(u.Hand);
        Assert.Equal(1, t.LockedTrackId);
        // Once separated, the same learner continues.
        var v = t.Process(Frame(2, 66_000, Hand(1, new Point2(0.30, 0.5)), Hand(2, new Point2(0.8, 0.5))));
        Assert.Equal(LearnerStatus.Locked, v.Status);
        Assert.Equal(1, v.Hand!.TrackId);
    }

    [Fact]
    public void AfterLoss_ADifferentFarHand_IsNotAdopted_AndParentMustReselect()
    {
        var t = new ActiveLearnerTracker(TimeSpan.FromSeconds(2));
        t.SelectByParent(Hand(1, new Point2(0.3, 0.5)));
        var u = t.Process(Frame(1, 100_000, Hand(7, new Point2(0.85, 0.4))));
        Assert.Equal(LearnerStatus.Lost, u.Status);
        Assert.Null(u.Hand);
        var v = t.Process(Frame(2, 2_600_000, Hand(7, new Point2(0.85, 0.4))));
        Assert.Equal(LearnerStatus.NeedsSelection, v.Status);
        // Even with a single hand near the old spot, no automatic transfer now.
        Assert.Null(t.Process(Frame(3, 2_700_000, Hand(9, new Point2(0.3, 0.5)))).Hand);
        Assert.False(t.TryAutoSelect(Frame(4, 2_800_000, Hand(9, new Point2(0.3, 0.5)))));
        t.SelectByParent(Hand(9, new Point2(0.3, 0.5)));
        Assert.Equal(LearnerStatus.Locked, t.Process(Frame(5, 2_900_000, Hand(9, new Point2(0.3, 0.5)))).Status);
    }

    [Fact]
    public void RelockSoleMatchingHand_ResumesAfterALongLoss_OnlyWhenItIsTheOnlyHand()
    {
        var t = new ActiveLearnerTracker(TimeSpan.FromSeconds(2)) { RelockSoleMatchingHand = true };
        t.SelectByParent(Hand(1, new Point2(0.3, 0.5)));
        Assert.Equal(LearnerStatus.Lost, t.Process(Frame(1, 100_000)).Status);
        Assert.Equal(LearnerStatus.NeedsSelection, t.Process(Frame(2, 2_600_000)).Status);
        // Two hands come into view: nothing is adopted, a parent must choose.
        Assert.Null(t.Process(Frame(3, 2_700_000, Hand(8, new Point2(0.2, 0.5)), Hand(9, new Point2(0.8, 0.5)))).Hand);
        // Only one hand, same side, far from where it was lost: writing continues with it.
        var u = t.Process(Frame(4, 2_800_000, Hand(9, new Point2(0.8, 0.5))));
        Assert.Equal(LearnerStatus.Locked, u.Status);
        Assert.Equal(9, t.LockedTrackId);
    }

    [Fact]
    public void RelockSoleMatchingHand_NeverAdoptsTheOtherHand()
    {
        var t = new ActiveLearnerTracker { RelockSoleMatchingHand = true };
        t.SelectByParent(Hand(1, new Point2(0.3, 0.5)));
        var other = Hand(5, new Point2(0.3, 0.5)) with { Handedness = Handedness.Left };
        Assert.Null(t.Process(Frame(1, 100_000, other)).Hand);
    }

    [Fact]
    public void ShortLoss_SameHandNearby_IsReassociated()
    {
        var t = new ActiveLearnerTracker();
        t.SelectByParent(Hand(1, new Point2(0.3, 0.5)));
        Assert.Equal(LearnerStatus.Lost, t.Process(Frame(1, 100_000)).Status);
        var u = t.Process(Frame(2, 400_000, Hand(4, new Point2(0.32, 0.5))));
        Assert.Equal(LearnerStatus.Locked, u.Status);
        Assert.Equal(4, t.LockedTrackId);
    }

    [Fact]
    public void AutoSelect_OnlyWithExactlyOneHand()
    {
        var t = new ActiveLearnerTracker();
        Assert.False(t.TryAutoSelect(Frame(1, 0, Hand(1, new Point2(0.3, 0.5)), Hand(2, new Point2(0.7, 0.5)))));
        Assert.True(t.TryAutoSelect(Frame(2, 0, Hand(1, new Point2(0.3, 0.5)))));
        Assert.Equal(LearnerSelectionMode.AutoSingleHand, t.SelectedBy);
    }
}
