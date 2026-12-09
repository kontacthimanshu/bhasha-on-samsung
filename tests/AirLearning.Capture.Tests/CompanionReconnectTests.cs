using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using AirLearning.Capture.Companion;
using AirLearning.Capture.Contracts;
using AirLearning.Companion.Server;
using AirLearning.Core.Session;

namespace AirLearning.Capture.Tests;

/// <summary>T174: losing the companion is a recoverable error; reconnecting needs the same pinned identity; stale frames never reappear.</summary>
public sealed class CompanionReconnectTests : CompanionTestHost
{
    /// <summary>A TCP forwarder whose connections can be cut, which simulates Wi-Fi loss between the TV and the companion.</summary>
    private sealed class TcpProxy : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly List<TcpClient> _open = new();
        private readonly CancellationTokenSource _cts = new();
        public TcpProxy(int target)
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _ = Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    TcpClient inbound;
                    try { inbound = await _listener.AcceptTcpClientAsync(_cts.Token); } catch { return; }
                    var outbound = new TcpClient();
                    await outbound.ConnectAsync(IPAddress.Loopback, target);
                    lock (_open) { _open.Add(inbound); _open.Add(outbound); }
                    _ = Pump(inbound.GetStream(), outbound.GetStream());
                    _ = Pump(outbound.GetStream(), inbound.GetStream());
                }
            });
        }
        public int Port { get; }
        private static async Task Pump(Stream from, Stream to)
        {
            try { await from.CopyToAsync(to); } catch { }
        }
        /// <summary>Drops every live connection (the link goes down).</summary>
        public void Cut() { lock (_open) { foreach (var c in _open) { try { c.Client.LingerState = new LingerOption(true, 0); c.Close(); } catch { } } _open.Clear(); } }
        public void Dispose() { _cts.Cancel(); _listener.Stop(); Cut(); }
    }

    private static async Task<ICameraSession> OpenAsync(CompanionCameraProvider provider)
    {
        var devices = new List<CameraDevice>();
        await foreach (var d in provider.DiscoverAsync(CancellationToken.None)) devices.Add(d);
        var caps = await provider.GetCapabilitiesAsync(devices[0], CancellationToken.None);
        return await provider.OpenAsync(devices[0], new CaptureRequest(caps.Modes[0], new StaticCameraAuthorization(true)), CancellationToken.None);
    }

    [Fact]
    public async Task NetworkLoss_IsARecoverableDisconnect_AndReconnectWorksWithTheSameIdentity()
    {
        var (companion, secrets, _) = await PairAsync();
        using var proxy = new TcpProxy(_port);
        await using (var provider = new CompanionCameraProvider(CompanionEndpoint.From(companion) with { Port = proxy.Port }, secrets))
        {
            var session = await OpenAsync(provider);
            var previews = ((ICompanionStream)session).Previews;
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var lastBefore = await previews.ReadAsync(wait.Token);

            proxy.Cut();
            // The stream ends with a disconnect error (the TV shows RecoverableError + Retry), never with silent fabricated frames.
            var ex = await Assert.ThrowsAnyAsync<Exception>(async () => { while (true) await previews.ReadAsync(wait.Token); });
            Assert.True(ex is CameraDisconnectedException or ChannelClosedException, ex.GetType().Name);
            Assert.True(previews.Completion.IsCompleted);
            await session.DisposeAsync();

            // The link comes back to the same companion identity: reconnect succeeds, with a brand-new stream.
            var again = await OpenAsync(provider);
            var fresh = await ((ICompanionStream)again).Previews.ReadAsync(wait.Token);
            Assert.NotSame(previews, ((ICompanionStream)again).Previews);
            Assert.False(previews.TryRead(out _)); // the old stream never yields stale frames
            Assert.NotNull(fresh);
            await again.StopAsync();
            _ = lastBefore;
        }
    }

    [Fact]
    public async Task Reconnect_ToADifferentIdentity_IsRefused()
    {
        var (companion, secrets, _) = await PairAsync();
        await StopServerAsync();
        // A different machine (new certificate) appears at the same address.
        var impostor = CompanionConfig.LoadOrCreate(Path.Combine(_dir, "impostor"));
        Assert.NotEqual(_config.FingerprintHex, impostor.FingerprintHex);
        await StartServerAsync(impostor);
        await using var provider = new CompanionCameraProvider(CompanionEndpoint.From(companion), secrets);
        await Assert.ThrowsAsync<CameraDisconnectedException>(async () => { await foreach (var _ in provider.DiscoverAsync(CancellationToken.None)) { } });
        Assert.Empty(_camera.Sessions);
    }
}
