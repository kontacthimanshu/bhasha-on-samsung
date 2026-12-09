using System.Net;
using AirLearning.Capture.Companion;
using AirLearning.Capture.Contracts;
using AirLearning.Companion.Server;
using AirLearning.Core.Session;
using AirLearning.TestKit.Fakes;

namespace AirLearning.Capture.Tests;

/// <summary>T164: the companion's security contract, tested against the real in-process server.</summary>
public sealed class CompanionSecurityContractTests : CompanionTestHost
{
    [Fact]
    public async Task NoToken_Gets401_AndZeroMediaBytes()
    {
        using var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true };
        using var http = new HttpClient(handler);
        foreach (var auth in new[] { null, "PXR garbage", "Bearer x" })
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://127.0.0.1:{_port}/session");
            req.Headers.Connection.Add("Upgrade");
            req.Headers.Upgrade.Add(new System.Net.Http.Headers.ProductHeaderValue("websocket"));
            req.Headers.Add("Sec-WebSocket-Version", "13");
            req.Headers.Add("Sec-WebSocket-Key", Convert.ToBase64String(Guid.NewGuid().ToByteArray()));
            if (auth is not null) req.Headers.TryAddWithoutValidation("Authorization", auth);
            using var resp = await http.SendAsync(req);
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            Assert.Empty(await resp.Content.ReadAsByteArrayAsync());
        }
        Assert.Empty(_camera.Sessions);
    }

    [Fact]
    public async Task WrongPinnedFingerprint_ClientRefuses()
    {
        var (companion, secrets, _) = await PairAsync();
        await using var provider = new CompanionCameraProvider(CompanionEndpoint.From(companion) with { FingerprintHex = new string('f', 64) }, secrets);
        await Assert.ThrowsAsync<CameraDisconnectedException>(async () => { await foreach (var _ in provider.DiscoverAsync(CancellationToken.None)) { } });
        Assert.Empty(_camera.Sessions);
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("1.1.1.1")]
    [InlineData("100.64.0.1")]
    [InlineData("2001:4860::8888")]
    public void NonLanSource_IsRejected(string ip) => Assert.False(LanFilter.IsAllowed(IPAddress.Parse(ip)));

    [Fact]
    public void DefaultBinding_IsLanOnly()
    {
        var addresses = LanFilter.LanBindAddresses();
        Assert.Contains(IPAddress.Loopback, addresses);
        Assert.All(addresses, a => Assert.True(LanFilter.IsAllowed(a), a.ToString()));
        Assert.DoesNotContain(IPAddress.Any, addresses);
    }

    [Fact]
    public async Task SecondConcurrentTvSession_IsRejected()
    {
        var (companion, secrets, _) = await PairAsync();
        await using var first = new CompanionCameraProvider(CompanionEndpoint.From(companion), secrets);
        await foreach (var _ in first.DiscoverAsync(CancellationToken.None)) { }
        await using var second = new CompanionCameraProvider(CompanionEndpoint.From(companion), secrets);
        await Assert.ThrowsAsync<CameraDisconnectedException>(async () => { await foreach (var _ in second.DiscoverAsync(CancellationToken.None)) { } });
    }

    [Fact]
    public async Task StreamingSession_WritesNoFramesOrLandmarksToDisk()
    {
        var before = Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories).ToHashSet();
        var (companion, secrets, _) = await PairAsync();
        await using var provider = new CompanionCameraProvider(CompanionEndpoint.From(companion), secrets);
        var devices = new List<CameraDevice>();
        await foreach (var d in provider.DiscoverAsync(CancellationToken.None)) devices.Add(d);
        var caps = await provider.GetCapabilitiesAsync(devices[0], CancellationToken.None);
        var session = await provider.OpenAsync(devices[0], new CaptureRequest(caps.Modes[0], new StaticCameraAuthorization(true)), CancellationToken.None);
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await ((ICompanionStream)session).Previews.ReadAsync(wait.Token);
        await session.StopAsync();

        var added = Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories).Where(f => !before.Contains(f)).Select(Path.GetFileName).ToList();
        Assert.All(added, f => Assert.Matches(@"^(companion|pairings?)[\w.-]*\.(json|pfx)$", f!));
        Assert.All(Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories), f => Assert.DoesNotMatch(@"\.(jpe?g|png|pxr|bin|raw)$", f));
    }
}
