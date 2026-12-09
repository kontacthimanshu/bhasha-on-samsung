using System.Text.Json;
using AirLearning.TestKit.Fixtures;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Inference;
using AirLearning.Vision.Onnx;
using AirLearning.Vision.Preprocessing;
using AirLearning.Vision.Tracking;
using Pxr.Core;

namespace AirLearning.Vision.Tests;

/// <summary>T066 — the real ONNX models through <see cref="OnnxInferenceRuntime"/>.</summary>
public class InferenceRuntimeConformanceTests
{
    private static string ModelsDir => Path.Combine(Path.GetDirectoryName(FixtureLoader.FixturesRoot)!, "..", "models");

    private static IReadOnlyDictionary<string, ModelDescriptor> Manifest() => ModelVerification.LoadManifest(ModelsDir);

    [Fact]
    public void Models_LoadWithVerifiedHashAndTensorSpecs()
    {
        using var rt = new OnnxInferenceRuntime();
        foreach (var d in Manifest().Values)
        {
            using var m = rt.Load(d);
            Assert.Equal(d.Name, m.Descriptor.Name);
        }
    }

    [Fact]
    public void WrongHash_IsRefused()
    {
        var d = Manifest()["palm-detection"] with { Sha256 = new string('0', 64) };
        using var rt = new OnnxInferenceRuntime();
        Assert.Throws<ModelVerificationException>(() => rt.Load(d));
    }

    [Fact]
    public void WrongTensorSpec_IsRefused()
    {
        var d = Manifest()["palm-detection"];
        var bad = d with { Inputs = new[] { new TensorSpec("input_1", new[] { 1, 256, 256, 3 }, TensorElementType.Float32) } };
        using var rt = new OnnxInferenceRuntime();
        Assert.Throws<ModelVerificationException>(() => rt.Load(bad));
    }

    [Fact]
    public void EmptyScene_DetectsNoHands()
    {
        // A uniform grey frame contains no hand: the real tracker must report none (no fabrication).
        using var rt = new OnnxInferenceRuntime();
        var man = Manifest();
        using var palm = rt.Load(man["palm-detection"]);
        using var lm = rt.Load(man["hand-landmark"]);
        var tracker = new HandTracker(palm, lm);
        using var px = PxrMatrix.Allocate(640, 480, PixelFormat.Rgb24);
        for (var y = 0; y < 480; y++) px.GetWritableRow(y).Fill(128);
        px.Freeze();
        using var frame = new Capture.Contracts.CapturedFrame(1, default, new Capture.Contracts.CaptureMode(640, 480, 30, PixelFormat.Rgb24), px);
        Assert.Empty(tracker.Process(frame).Hands);
        Assert.Equal(1, tracker.PalmRuns);
    }

    [Fact]
    public void Landmark_Outputs_HaveExpectedShapeAndAreFinite()
    {
        using var rt = new OnnxInferenceRuntime();
        using var lm = rt.Load(Manifest()["hand-landmark"]);
        var input = new float[224 * 224 * 3];
        new Random(4).NextBytes(new byte[1]);
        for (var i = 0; i < input.Length; i++) input[i] = (i % 7) / 7f;
        var o = new[] { new float[63], new float[1], new float[1], new float[63] };
        lm.Run(new[] { new TensorInput("input_1", input) },
            lm.Descriptor.Outputs.Select((t, i) => new TensorOutput(t.Name, o[i])).ToArray());
        Assert.All(o.SelectMany(a => a), v => Assert.True(float.IsFinite(v)));
        Assert.InRange(o[1][0], 0f, 1f);
    }

    /// <summary>
    /// Compares ONNX landmark outputs with reference outputs stored next to RECORDED fixtures
    /// (tests/fixtures/landmark-references/*.json: input crop + expected 63 values). These are captured
    /// from the TV TFLite path during Gate D; until they exist this check is skipped.
    /// </summary>
    [ReferencesFact]
    public void OnnxMatchesRecordedReferenceOutputs_WithinEpsilon()
    {
        using var rt = new OnnxInferenceRuntime();
        using var lm = rt.Load(Manifest()["hand-landmark"]);
        foreach (var file in ReferencesFactAttribute.Files())
        {
            var doc = JsonDocument.Parse(File.ReadAllText(file)).RootElement;
            var input = doc.GetProperty("input").EnumerateArray().Select(e => e.GetSingle()).ToArray();
            var expected = doc.GetProperty("landmarks").EnumerateArray().Select(e => e.GetSingle()).ToArray();
            var eps = doc.TryGetProperty("epsilon", out var e) ? e.GetSingle() : 2.0f;
            var o = new[] { new float[63], new float[1], new float[1], new float[63] };
            lm.Run(new[] { new TensorInput("input_1", input) }, lm.Descriptor.Outputs.Select((t, i) => new TensorOutput(t.Name, o[i])).ToArray());
            for (var i = 0; i < 63; i++) Assert.True(Math.Abs(o[0][i] - expected[i]) <= eps, $"{Path.GetFileName(file)}[{i}]");
        }
    }
}

public sealed class ReferencesFactAttribute : FactAttribute
{
    public static IReadOnlyList<string> Files()
    {
        var dir = Path.Combine(FixtureLoader.FixturesRoot, "landmark-references");
        return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json") : Array.Empty<string>();
    }

    public ReferencesFactAttribute()
    {
        if (Files().Count == 0) Skip = "No recorded landmark reference outputs yet (captured during Gate D).";
    }
}
