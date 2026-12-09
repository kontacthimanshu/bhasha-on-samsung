using AirLearning.Capture.Contracts;
using AirLearning.Core.Session;
using AirLearning.TestKit.Fakes;

namespace AirLearning.Capture.Tests;

/// <summary>
/// T037 — contract every ICameraProvider must satisfy. Subclasses supply the provider and a way to
/// make the device produce frames (real providers produce them on their own).
/// </summary>
public abstract class CameraProviderContractTests
{
    protected abstract ICameraProvider CreateProvider();
    /// <summary>Makes the session produce frames (no-op for real hardware).</summary>
    protected virtual void Pump(ICameraSession session, int count) { }
    protected virtual void Disconnect(ICameraProvider provider) => throw new NotSupportedException();
    protected virtual bool CanSimulateDisconnect => false;

    private static readonly ICameraAuthorization Allowed = new StaticCameraAuthorization(true);
    private static readonly ICameraAuthorization Denied = new StaticCameraAuthorization(false);

    private async Task<(ICameraProvider, CameraDevice, CaptureMode)> Setup()
    {
        var provider = CreateProvider();
        CameraDevice? device = null;
        await foreach (var d in provider.DiscoverAsync(CancellationToken.None)) { device = d; break; }
        Assert.NotNull(device);
        var caps = await provider.GetCapabilitiesAsync(device!, CancellationToken.None);
        Assert.NotEmpty(caps.Modes);
        return (provider, device!, caps.Modes[0]);
    }

    [Fact]
    public async Task Open_WithoutAuthorization_Throws()
    {
        var (provider, device, mode) = await Setup();
        await using var owned = provider;
        await Assert.ThrowsAsync<CameraUnauthorizedException>(() => provider.OpenAsync(device, new CaptureRequest(mode, Denied), CancellationToken.None));
    }

    [Fact]
    public async Task Open_ReportsNegotiatedMode_AndDeliversFrames()
    {
        var (provider, device, mode) = await Setup();
        await using var owned = provider;
        await using var session = await provider.OpenAsync(device, new CaptureRequest(mode, Allowed), CancellationToken.None);
        Assert.True(session.NegotiatedMode.Width > 0 && session.NegotiatedMode.Height > 0);
        Pump(session, 1);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var frame = await session.Frames.ReadAsync(cts.Token);
        Assert.Equal(session.NegotiatedMode.Width, frame.Pixels.Width);
        Assert.Equal(session.NegotiatedMode.Height, frame.Pixels.Height);
    }

    [Fact]
    public async Task AfterStop_NoFramesArriveWithin500ms()
    {
        var (provider, device, mode) = await Setup();
        await using var owned = provider;
        var session = await provider.OpenAsync(device, new CaptureRequest(mode, Allowed), CancellationToken.None);
        Pump(session, 2);
        await session.StopAsync();
        Pump(session, 2);
        await Task.Delay(500);
        Assert.False(session.Frames.TryRead(out _));
        await session.DisposeAsync();
    }

    [Fact]
    public async Task Disconnect_CompletesFramesWithCameraDisconnectedException()
    {
        if (!CanSimulateDisconnect) return;
        var (provider, device, mode) = await Setup();
        await using var owned = provider;
        await using var session = await provider.OpenAsync(device, new CaptureRequest(mode, Allowed), CancellationToken.None);
        Disconnect(provider);
        await Assert.ThrowsAsync<CameraDisconnectedException>(async () => await session.Frames.Completion);
    }
}

public sealed class FakeCameraProviderContractTests : CameraProviderContractTests
{
    private FakeCameraProvider? _last;
    protected override ICameraProvider CreateProvider() => _last = new FakeCameraProvider();
    protected override void Pump(ICameraSession session, int count) { for (var i = 0; i < count; i++) ((FakeCameraSession)session).Emit(); }
    protected override bool CanSimulateDisconnect => true;
    protected override void Disconnect(ICameraProvider provider) => ((FakeCameraProvider)provider).SimulateDisconnect();

    [Fact]
    public async Task Dispose_ReturnsAllPooledBuffers()
    {
        var provider = new FakeCameraProvider();
        var session = (FakeCameraSession)await provider.OpenAsync(provider.Device, new CaptureRequest(provider.Mode, new StaticCameraAuthorization(true)), CancellationToken.None);
        for (var i = 0; i < 10; i++) session.Emit();
        await provider.DisposeAsync();
        Assert.All(session.Produced, f => Assert.True(f.IsDisposed));
    }
}
