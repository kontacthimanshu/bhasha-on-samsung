using AirLearning.Capture.Companion.Protocol;
using AirLearning.TestKit.Fakes;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Pen;
using AirLearning.Vision.Pipeline;
using AirLearning.Vision.Tracking;

namespace AirLearning.Vision.Tests;

public class FingertipPipelineTests
{
    [Fact]
    public void OnlyTheLockedLearner_ProducesAFingertip()
    {
        var learner = new ActiveLearnerTracker();
        var p = new FingertipPipeline(learner, new RemotePenSource());
        var child = SyntheticHands.Hand(1, new(0.3, 0.4), 0.1);
        var parent = SyntheticHands.Hand(2, new(0.8, 0.5), 0.12);
        learner.SelectByParent(child);
        var r = p.Process(SyntheticHands.Frame(1, 33_000, child, parent), new RemoteKeyState(true, TimeSpan.Zero));
        Assert.NotNull(r.Fingertip);
        Assert.Equal(1, r.Fingertip!.TrackId);
        Assert.Equal(child.IndexFingertip, r.Fingertip.Position);

        var onlyParent = p.Process(SyntheticHands.Frame(2, 66_000, parent), default);
        Assert.Null(onlyParent.Fingertip);
    }

    [Fact]
    public void WireObservations_RoundTripToHandObservations()
    {
        var lms = Enumerable.Range(0, 21).Select(i => new[] { i / 21.0, 0.5, 0.0 }).ToList();
        var m = new ObservationsMessage(7, 1_000_000, 640, 480, new[] { new WireHand(3, lms, "Right", 0.9, 0.8) });
        var r = FingertipPipeline.FromWire(m, companionMinusTvUs: 400_000);
        var h = Assert.Single(r.Hands);
        Assert.Equal(7, r.FrameSequence);
        Assert.Equal(600_000, r.Timestamp.Microseconds);
        Assert.Equal(Handedness.Right, h.Handedness);
        Assert.Equal(8 / 21.0, h.IndexFingertip.X, 9);
    }
}
