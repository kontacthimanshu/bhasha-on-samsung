using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Preprocessing;
using AirLearning.Vision.Tracking;
using Pxr.Core;

namespace AirLearning.Vision.Tests;

/// <summary>T065 — HandTracker with stub inference models returning known tensors (SYNTHETIC).</summary>
public class HandTrackerTests
{
    private sealed class StubModel : IInferenceModel
    {
        private readonly Action<TensorOutput[]> _fill;
        public StubModel(ModelDescriptor d, Action<TensorOutput[]> fill) { Descriptor = d; _fill = fill; }
        public ModelDescriptor Descriptor { get; }
        public int Runs { get; private set; }
        public void Run(ReadOnlySpan<TensorInput> inputs, Span<TensorOutput> outputs) { Runs++; _fill(outputs.ToArray()); }
        public void Dispose() { }
    }

    private static readonly ModelDescriptor PalmDesc = new("palm", "", "",
        new[] { new TensorSpec("input_1", new[] { 1, 192, 192, 3 }, TensorElementType.Float32) },
        new[] { new TensorSpec("Identity", new[] { 1, 2016, 18 }, TensorElementType.Float32), new TensorSpec("Identity_1", new[] { 1, 2016, 1 }, TensorElementType.Float32) });

    private static readonly ModelDescriptor LmDesc = new("lm", "", "",
        new[] { new TensorSpec("input_1", new[] { 1, 224, 224, 3 }, TensorElementType.Float32) },
        new[] { new TensorSpec("Identity", new[] { 1, 63 }, TensorElementType.Float32), new TensorSpec("Identity_1", new[] { 1, 1 }, TensorElementType.Float32),
                new TensorSpec("Identity_2", new[] { 1, 1 }, TensorElementType.Float32), new TensorSpec("Identity_3", new[] { 1, 63 }, TensorElementType.Float32) });

    /// <summary>Palm at tensor-normalized (0.5, 0.5), 0.2 wide, wrist keypoint below and middle-MCP keypoint above (upright).</summary>
    private static StubModel Palm(bool present = true) => new(PalmDesc, outs =>
    {
        var boxes = outs[0].Data.Span;
        var scores = outs[1].Data.Span;
        boxes.Clear();
        scores.Fill(-10f);
        if (!present) return;
        var k = Enumerable.Range(0, PalmDecoder.AnchorCount).First(i => PalmDecoder.Anchors[i].DistanceTo(new Point2(0.5, 0.5)) < 0.03);
        var a = PalmDecoder.Anchors[k];
        float Off(double target, double anchor) => (float)((target - anchor) * PalmDecoder.InputSize);
        var r = boxes.Slice(k * 18, 18);
        r[0] = Off(0.5, a.X); r[1] = Off(0.5, a.Y); r[2] = 0.2f * 192; r[3] = 0.2f * 192;
        r[4] = Off(0.5, a.X); r[5] = Off(0.58, a.Y);   // keypoint 0: wrist (below)
        r[8] = Off(0.5, a.X); r[9] = Off(0.44, a.Y);   // keypoint 2: middle-finger MCP (above)
        scores[k] = 6f;
    });

    /// <summary>Upright hand in the crop: wrist low, middle MCP above, index tip at the crop centre.</summary>
    private static StubModel Landmarks(Func<float> presence, float handedness = 0.9f) => new(LmDesc, outs =>
    {
        var lm = outs[0].Data.Span;
        for (var i = 0; i < 21; i++) { lm[i * 3] = 112; lm[i * 3 + 1] = 112 + (20 - i) * 3; lm[i * 3 + 2] = 0; }
        lm[0] = 112; lm[1] = 180;           // wrist
        lm[9 * 3] = 112; lm[9 * 3 + 1] = 130; // middle MCP
        lm[8 * 3] = 112; lm[8 * 3 + 1] = 112; // index tip at crop centre
        lm[4 * 3] = 80; lm[4 * 3 + 1] = 120;  // thumb tip
        outs[1].Data.Span[0] = presence();
        outs[2].Data.Span[0] = handedness;
    });

    private static CapturedFrame Frame(long seq) =>
        new(seq, new MonotonicTimestamp(seq * 33_333), new CaptureMode(640, 480, 30, PixelFormat.Rgb24), PxrMatrix.Allocate(640, 480, PixelFormat.Rgb24));

    /// <summary>A palm detector that, like the real one, only sees a palm that is big enough in ITS input: it reports the
    /// bright blob in the tensor as a palm when the blob is at least <paramref name="minPx"/> tensor pixels wide.</summary>
    private static StubModel SizeLimitedPalm(int minPx) => new(PalmDesc, outs =>
    {
        var boxes = outs[0].Data.Span;
        var scores = outs[1].Data.Span;
        boxes.Clear();
        scores.Fill(-10f);
        var input = LastInput!;
        int minX = int.MaxValue, maxX = -1, minY = int.MaxValue, maxY = -1;
        for (var y = 0; y < 192; y++)
            for (var x = 0; x < 192; x++)
                if (input[(y * 192 + x) * 3] > 0.5f) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
        if (maxX < 0 || maxX - minX + 1 < minPx) return;
        var cx = (minX + maxX + 1) / 2.0 / 192; var cy = (minY + maxY + 1) / 2.0 / 192; var size = (maxX - minX + 1) / 192.0;
        var k = Enumerable.Range(0, PalmDecoder.AnchorCount).OrderBy(i => PalmDecoder.Anchors[i].DistanceTo(new Point2(cx, cy))).First();
        var a = PalmDecoder.Anchors[k];
        float Off(double target, double anchor) => (float)((target - anchor) * PalmDecoder.InputSize);
        var r = boxes.Slice(k * 18, 18);
        r[0] = Off(cx, a.X); r[1] = Off(cy, a.Y); r[2] = (float)(size * 192); r[3] = (float)(size * 192);
        r[4] = Off(cx, a.X); r[5] = Off(cy + size * 0.4, a.Y);
        r[8] = Off(cx, a.X); r[9] = Off(cy - size * 0.3, a.Y);
        scores[k] = 6f;
    });

    [ThreadStatic] private static float[]? LastInput;

    private sealed class CapturingPalm : IInferenceModel
    {
        private readonly StubModel _inner;
        public CapturingPalm(StubModel inner) => _inner = inner;
        public ModelDescriptor Descriptor => _inner.Descriptor;
        public void Run(ReadOnlySpan<TensorInput> inputs, Span<TensorOutput> outputs) { LastInput = inputs[0].Data.ToArray(); _inner.Run(inputs, outputs); }
        public void Dispose() { }
    }

    private static CapturedFrame WideFrameWithSmallHand()
    {
        // 1280x720 frame, dark, with one bright 30x30 "hand" (a small child's palm far from the camera).
        var px = PxrMatrix.Allocate(1280, 720, PixelFormat.Rgb24);
        for (var y = 200; y < 230; y++)
        {
            var row = px.GetWritableRow(y);
            for (var x = 900; x < 930; x++) row[x * 3] = row[x * 3 + 1] = row[x * 3 + 2] = 255;
        }
        return new CapturedFrame(1, new MonotonicTimestamp(33_333), new CaptureMode(1280, 720, 30, PixelFormat.Rgb24), px);
    }

    [Fact]
    public void SmallHand_IsMissedInTheWholeFrame_ButFoundWithTiledDetection()
    {
        // Whole frame: 30 px → ~4.5 tensor px, below what the detector can see.
        using (var f = WideFrameWithSmallHand())
            Assert.Empty(new HandTracker(new CapturingPalm(SizeLimitedPalm(8)), Landmarks(() => 0.95f)).Process(f).Hands);
        // Tiles: 30 px → ~12 tensor px: found, with the SAME detector and threshold.
        using (var f = WideFrameWithSmallHand())
        {
            var tracker = new HandTracker(new CapturingPalm(SizeLimitedPalm(8)), Landmarks(() => 0.95f), new HandTrackerOptions { TiledPalmDetection = true });
            var hand = Assert.Single(tracker.Process(f).Hands);
            Assert.InRange(hand.Center.X, 800 / 1280.0, 1000 / 1280.0);
        }
    }

    /// <summary>Two palm detections in a 640x480 frame: a "palm" with a HIGH score where there is no hand (left), and the
    /// real hand with a LOWER score (right, bright). The landmark stub only reports a hand when its crop centre is bright.</summary>
    [Fact]
    public void FalsePalm_WithAHigherScore_DoesNotBlockTheRealHand()
    {
        var palm = new StubModel(PalmDesc, outs =>
        {
            var boxesM = outs[0].Data;
            var scoresM = outs[1].Data;
            boxesM.Span.Clear();
            scoresM.Span.Fill(-10f);
            void Put(double cx, double cy, float score)
            {
                var boxes = boxesM.Span;
                var scores = scoresM.Span;
                var k = Enumerable.Range(0, PalmDecoder.AnchorCount).OrderBy(i => PalmDecoder.Anchors[i].DistanceTo(new Point2(cx, cy))).First();
                var an = PalmDecoder.Anchors[k];
                float Off(double t, double anchor) => (float)((t - anchor) * PalmDecoder.InputSize);
                var r = boxes.Slice(k * 18, 18);
                r[0] = Off(cx, an.X); r[1] = Off(cy, an.Y); r[2] = 0.1f * 192; r[3] = 0.1f * 192;
                r[4] = Off(cx, an.X); r[5] = Off(cy + 0.04, an.Y); r[8] = Off(cx, an.X); r[9] = Off(cy - 0.03, an.Y);
                scores[k] = score;
            }
            Put(0.25, 0.5, 6f);  // false palm (a face, a pattern): high score
            Put(0.75, 0.5, 2f);  // the real, small hand: lower score
        });
        float[]? lmInput = null;
        var lmInner = Landmarks(() => lmInput is { } t && t[(112 * 224 + 112) * 3] > 0.5f ? 0.95f : 0.01f);
        var lm = new CallbackModel(lmInner, inputs => lmInput = inputs[0].Data.ToArray());
        var px = PxrMatrix.Allocate(640, 480, PixelFormat.Rgb24);
        for (var y = 0; y < 480; y++)
        {
            var row = px.GetWritableRow(y);
            for (var x = 400; x < 640; x++) row[x * 3] = row[x * 3 + 1] = row[x * 3 + 2] = 255; // right part bright
        }
        using var f = new CapturedFrame(1, new MonotonicTimestamp(33_333), new CaptureMode(640, 480, 30, PixelFormat.Rgb24), px);
        var tracker = new HandTracker(palm, lm, new HandTrackerOptions { MaxHands = 1 });
        var hand = Assert.Single(tracker.Process(f).Hands);
        Assert.True(hand.Center.X > 0.5, "the real hand on the right is tracked, not the false palm on the left");
    }

    private sealed class CallbackModel : IInferenceModel
    {
        private readonly IInferenceModel _inner;
        private readonly Action<TensorInput[]> _onRun;
        public CallbackModel(IInferenceModel inner, Action<TensorInput[]> onRun) { _inner = inner; _onRun = onRun; }
        public ModelDescriptor Descriptor => _inner.Descriptor;
        public void Run(ReadOnlySpan<TensorInput> inputs, Span<TensorOutput> outputs) { _onRun(inputs.ToArray()); _inner.Run(inputs, outputs); }
        public void Dispose() { }
    }

    [Fact]
    public void Tiles_CoverTheWholeFrame_AtAboutTwoPointSevenTimesTheWholeFrameZoom()
    {
        var tiles = HandTracker.Tiles(1280, 720).ToList();
        Assert.Equal(6, tiles.Count);
        foreach (var t in tiles) Assert.Equal(480.0 / 192, t.A, 6);
        for (var x = 0; x < 1280; x += 40)
            for (var y = 0; y < 720; y += 40)
                Assert.Contains(tiles, t => x >= t.C && x < t.C + 480 && y >= t.F && y < t.F + 480);
    }

    [Fact]
    public void IndexFingertip_IsLandmark8_MappedToNormalizedTracking()
    {
        var tracker = new HandTracker(Palm(), Landmarks(() => 0.95f));
        using var f = Frame(1);
        var result = tracker.Process(f);
        var hand = Assert.Single(result.Hands);
        // Palm centre in frame px: (320, 240); box height 128 px; ROI centre shifted up by 0.5·h → (320, 176).
        Assert.Equal(0.5, hand.IndexFingertip.X, 3);
        Assert.Equal(176.0 / 480, hand.IndexFingertip.Y, 3);
        Assert.Equal(1, result.FrameSequence);
    }

    [Fact]
    public void LowPresence_YieldsNoObservation_AndRedetects()
    {
        var palm = Palm();
        var tracker = new HandTracker(palm, Landmarks(() => 0.2f));
        using var f1 = Frame(1);
        Assert.Empty(tracker.Process(f1).Hands);
        using var f2 = Frame(2);
        tracker.Process(f2);
        Assert.Equal(2, palm.Runs);
    }

    [Fact]
    public void NoPalm_NoHand_NothingFabricated()
    {
        var tracker = new HandTracker(Palm(present: false), Landmarks(() => 0.99f));
        using var f = Frame(1);
        Assert.Empty(tracker.Process(f).Hands);
        Assert.Equal(0, tracker.LandmarkRuns);
    }

    [Fact]
    public void Roi_IsCarriedBetweenFrames_WithoutRerunningPalmDetection()
    {
        var palm = Palm();
        var tracker = new HandTracker(palm, Landmarks(() => 0.95f), new HandTrackerOptions { MaxHands = 1 });
        int? id = null;
        for (var i = 1; i <= 5; i++)
        {
            using var f = Frame(i);
            var h = Assert.Single(tracker.Process(f).Hands);
            id ??= h.TrackId;
            Assert.Equal(id, h.TrackId);
        }
        Assert.Equal(1, palm.Runs);
        Assert.Equal(5, tracker.LandmarkRuns);
    }

    [Fact]
    public void Handedness_IsFlipped_ForUnmirroredFrames()
    {
        var tracker = new HandTracker(Palm(), Landmarks(() => 0.95f, handedness: 0.9f), new HandTrackerOptions { FramesAreUnmirrored = true });
        using var f = Frame(1);
        Assert.Equal(Handedness.Left, Assert.Single(tracker.Process(f).Hands).Handedness);
    }

    [Fact]
    public void Preprocessor_IdentityMapping_CopiesPixelsExactly()
    {
        using var m = PxrMatrix.Allocate(192, 192, PixelFormat.Rgb24);
        var rng = new Random(2);
        for (var y = 0; y < 192; y++) rng.NextBytes(m.GetWritableRow(y));
        var t = new float[192 * 192 * 3];
        FramePreprocessor.WarpToTensor(m, Affine2D.LetterboxToFrame(192, 192, 192), t, 192);
        for (var y = 0; y < 192; y += 17)
            for (var x = 0; x < 192; x += 13)
                for (var c = 0; c < 3; c++)
                    Assert.Equal(m.GetValue(x, y, c) / 255f, t[(y * 192 + x) * 3 + c], 5);
    }

    [Fact]
    public void Affine_CropMapping_InvertsExactly()
    {
        var a = Affine2D.CropToFrame(new Point2(300, 200), 150, 0.7, 224);
        var p = new Point2(17, 201);
        var back = a.Inverse().Apply(a.Apply(p));
        Assert.Equal(p.X, back.X, 9);
        Assert.Equal(p.Y, back.Y, 9);
        Assert.Equal(new Point2(300, 200).X, a.Apply(new Point2(112, 112)).X, 9);
    }
}
