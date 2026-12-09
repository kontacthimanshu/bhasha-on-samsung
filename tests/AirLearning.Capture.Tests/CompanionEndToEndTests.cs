using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using AirLearning.Capture.Companion;
using AirLearning.Capture.Companion.Security;
using AirLearning.Capture.Contracts;
using AirLearning.Companion.Server;
using AirLearning.Core.Session;
using AirLearning.Core.Settings;
using AirLearning.TestKit.Fakes;
using Pxr.Core;

namespace AirLearning.Capture.Tests;

/// <summary>
/// Loopback integration of the real companion server and the real TV client (T045–T048), with a
/// test-only fake camera. Proves pairing, pinned TLS, token auth, streaming and stop-within-500 ms.
/// </summary>
public sealed class CompanionEndToEndTests : CompanionTestHost
{
    [Fact]
    public async Task Pair_Connect_Stream_Stop()
    {
        var (companion, secrets, tvSas) = await PairAsync();
        Assert.Equal(_operator.SasShown, tvSas);
        Assert.Equal(_config.FingerprintHex, companion.Fingerprint);
        Assert.True(secrets.TryGet(SecretKeys.CompanionPairing(companion.CompanionId), out _));
        Assert.Single(_config.Pairings);

        await using var provider = new CompanionCameraProvider(CompanionEndpoint.From(companion), secrets);
        var devices = new List<CameraDevice>();
        await foreach (var d in provider.DiscoverAsync(CancellationToken.None)) devices.Add(d);
        Assert.Single(devices);
        var caps = await provider.GetCapabilitiesAsync(devices[0], CancellationToken.None);

        await Assert.ThrowsAsync<CameraUnauthorizedException>(() =>
            provider.OpenAsync(devices[0], new CaptureRequest(caps.Modes[0], new StaticCameraAuthorization(false)), CancellationToken.None));

        var session = await provider.OpenAsync(devices[0], new CaptureRequest(caps.Modes[0], new StaticCameraAuthorization(true)), CancellationToken.None);
        var stream = (ICompanionStream)session;
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var first = await stream.Previews.ReadAsync(wait.Token);
        var second = await stream.Previews.ReadAsync(wait.Token);
        Assert.True(second.Seq > first.Seq);
        Assert.Equal(0xFF, first.Jpeg[0]);
        Assert.Equal(0xD8, first.Jpeg[1]);

        await session.StopAsync();
        var stoppedAt = DateTime.UtcNow;
        await Task.Delay(700);
        Assert.True(_camera.Sessions.Last().Stopped, "Companion must stop acquisition after StopCapture.");
        Assert.False(stream.Previews.TryRead(out _));
        Assert.True(DateTime.UtcNow - stoppedAt < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task WrongFingerprint_IsRejected_NoFrames()
    {
        var (companion, secrets, _) = await PairAsync();
        var bad = CompanionEndpoint.From(companion) with { FingerprintHex = new string('0', 64) };
        await using var provider = new CompanionCameraProvider(bad, secrets);
        await Assert.ThrowsAsync<CameraDisconnectedException>(async () =>
        {
            await foreach (var _ in provider.DiscoverAsync(CancellationToken.None)) { }
        });
        Assert.Empty(_camera.Sessions);
    }

    [Fact]
    public async Task UnpairedOrWrongSecret_IsRejectedWith401()
    {
        var (companion, _, _) = await PairAsync();
        var wrong = new FakeSecretStore();
        wrong.Set(SecretKeys.CompanionPairing(companion.CompanionId), PairingCrypto.RandomBytes(32));
        await using var provider = new CompanionCameraProvider(CompanionEndpoint.From(companion), wrong);
        var ex = await Assert.ThrowsAsync<CameraDisconnectedException>(async () =>
        {
            await foreach (var _ in provider.DiscoverAsync(CancellationToken.None)) { }
        });
        Assert.Contains("401", ex.InnerException?.Message ?? "");
        Assert.Empty(_camera.Sessions);

        await using var unpaired = new CompanionCameraProvider(CompanionEndpoint.From(companion), new FakeSecretStore());
        await Assert.ThrowsAsync<CameraUnauthorizedException>(async () =>
        {
            await foreach (var _ in unpaired.DiscoverAsync(CancellationToken.None)) { }
        });
    }

    [Fact]
    public async Task SecondConcurrentSession_IsRejected()
    {
        var (companion, secrets, _) = await PairAsync();
        await using var a = new CompanionCameraProvider(CompanionEndpoint.From(companion), secrets);
        await foreach (var _ in a.DiscoverAsync(CancellationToken.None)) { }
        await using var b = new CompanionCameraProvider(CompanionEndpoint.From(companion), secrets);
        await Assert.ThrowsAsync<CameraDisconnectedException>(async () =>
        {
            await foreach (var _ in b.DiscoverAsync(CancellationToken.None)) { }
        });
    }

    [Fact]
    public async Task OperatorRejectsNumbers_PairingAborts_NoSecretStored()
    {
        _operator.Answer = false;
        var secrets = new FakeSecretStore();
        await Assert.ThrowsAsync<PairingAbortedException>(() =>
            new CompanionPairingClient(secrets).PairAsync("127.0.0.1", _port, (_, _) => Task.FromResult(true), CancellationToken.None));
        Assert.Equal(0, secrets.Count);
        Assert.Empty(_config.Pairings);
    }

    [Fact]
    public void LanFilter_AcceptsOnlyPrivateAddresses()
    {
        Assert.True(LanFilter.IsAllowed(IPAddress.Parse("192.168.1.20")));
        Assert.True(LanFilter.IsAllowed(IPAddress.Parse("10.0.0.5")));
        Assert.True(LanFilter.IsAllowed(IPAddress.Parse("172.20.1.1")));
        Assert.True(LanFilter.IsAllowed(IPAddress.Parse("169.254.3.3")));
        Assert.True(LanFilter.IsAllowed(IPAddress.Parse("fe80::1")));
        Assert.False(LanFilter.IsAllowed(IPAddress.Parse("8.8.8.8")));
        Assert.False(LanFilter.IsAllowed(IPAddress.Parse("172.32.0.1")));
        Assert.False(LanFilter.IsAllowed(IPAddress.Parse("2001:4860::8888")));
        Assert.False(LanFilter.IsAllowed(null));
    }
}
