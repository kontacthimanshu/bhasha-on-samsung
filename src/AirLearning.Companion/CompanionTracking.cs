using AirLearning.Companion.Server;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Inference;
using AirLearning.Vision.Onnx;
using AirLearning.Vision.Tracking;

namespace AirLearning.Companion;

/// <summary>Creates the companion's hand tracker from verified ONNX models (models.json: sha256 + tensor specs).</summary>
internal static class CompanionTracking
{
    public static Func<IHandTracker?> CreateFactory(string? modelsDir, IOperatorConsole console)
    {
        modelsDir ??= Path.Combine(AppContext.BaseDirectory, "models");
        try
        {
            var manifest = ModelVerification.LoadManifest(modelsDir);
            var runtime = new OnnxInferenceRuntime(intraOpThreads: Math.Max(1, Environment.ProcessorCount / 2));
            // Verify once at start-up so a bad model is reported immediately.
            runtime.Load(manifest["palm-detection"]).Dispose();
            runtime.Load(manifest["hand-landmark"]).Dispose();
            console.Info($"Hand tracking: ready ({runtime.RuntimeId}, models verified).");
            // Tiled palm detection: small hands (a 3-year-old's) are too small for the detector in the whole-frame view.
            return () => new HandTracker(runtime.Load(manifest["palm-detection"]), runtime.Load(manifest["hand-landmark"]),
                new HandTrackerOptions { TiledPalmDetection = true });
        }
        catch (Exception e) when (e is IOException or ModelVerificationException or KeyNotFoundException or System.Text.Json.JsonException
                                    or UnauthorizedAccessException or Microsoft.ML.OnnxRuntime.OnnxRuntimeException)
        {
            console.Info($"Hand tracking UNAVAILABLE: {e.Message}. Preview only; writing will not work until this is fixed.");
            return () => null;
        }
    }
}
