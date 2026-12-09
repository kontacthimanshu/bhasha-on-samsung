using AirLearning.Capture.Contracts;
using AirLearning.Companion.Capture;

namespace AirLearning.Capture.Tests;

/// <summary>Runs only with a real webcam attached and PXR_TEST_CAMERA=1 (tests never switch a camera on unexpectedly).</summary>
public sealed class CameraFactAttribute : FactAttribute
{
    public CameraFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("PXR_TEST_CAMERA") != "1")
            Skip = "Set PXR_TEST_CAMERA=1 with a webcam attached to run real-camera contract tests.";
    }
}

/// <summary>T043 — the camera-provider contract against a real UVC webcam.</summary>
public class UvcCameraProviderContractTests
{
    private sealed class Impl : CameraProviderContractTests
    {
        protected override ICameraProvider CreateProvider() => new UvcCameraProvider();
    }

    private readonly Impl _impl = new();

    [CameraFact] public Task Open_WithoutAuthorization_Throws() => _impl.Open_WithoutAuthorization_Throws();
    [CameraFact] public Task Open_ReportsNegotiatedMode_AndDeliversFrames() => _impl.Open_ReportsNegotiatedMode_AndDeliversFrames();
    [CameraFact] public Task AfterStop_NoFramesArriveWithin500ms() => _impl.AfterStop_NoFramesArriveWithin500ms();
}
