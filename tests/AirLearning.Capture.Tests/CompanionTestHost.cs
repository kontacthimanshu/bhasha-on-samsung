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

/// <summary>A real companion server on loopback with a test-only fake camera (shared by the companion integration tests).</summary>
public abstract class CompanionTestHost : IAsyncLifetime
{
    protected sealed class AutoOperator : IOperatorConsole
    {
        public bool Answer = true;
        public string? SasShown;
        public Task<bool> ConfirmSasAsync(string sas, CancellationToken ct) { SasShown = sas; return Task.FromResult(Answer); }
        public void Info(string message) { }
    }

    protected readonly string _dir = Path.Combine(Path.GetTempPath(), "pxr-companion-test-" + Guid.NewGuid().ToString("N"));
    protected readonly AutoOperator _operator = new();
    protected CancellationTokenSource _cts = new();
    protected FakeCameraProvider _camera = null!;
    protected CompanionConfig _config = null!;
    protected Task _server = null!;
    protected int _port;

    public async Task InitializeAsync()
    {
        _port = FreePort();
        _config = CompanionConfig.LoadOrCreate(_dir);
        _camera = new FakeCameraProvider(
            seq => { var m = PxrMatrix.Allocate(64, 48, PixelFormat.Rgb24); m.GetWritableRow(0)[0] = (byte)seq; m.Freeze(); return m; },
            autoEmitIntervalMs: 20);
        await StartServerAsync(_config);
    }

    /// <summary>(Re)starts the server on the same port with the given identity.</summary>
    protected async Task StartServerAsync(CompanionConfig config)
    {
        _cts = new CancellationTokenSource();
        var server = new CompanionServer(config, new ICameraProvider[] { _camera }, _operator);
        var token = _cts.Token;
        _server = Task.Run(() => server.RunAsync(_port, token, IPAddress.Loopback));
        await WaitForPortAsync(_port);
    }

    /// <summary>Simulates the companion vanishing from the network.</summary>
    protected async Task StopServerAsync()
    {
        _cts.Cancel();
        try { await _server; } catch (Exception) { }
    }

    public async Task DisposeAsync()
    {
        _cts.Cancel();
        try { await _server; } catch (Exception) { }
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    protected static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var p = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return p;
    }

    protected static async Task WaitForPortAsync(int port)
    {
        for (var i = 0; i < 100; i++)
        {
            try { using var c = new TcpClient(); await c.ConnectAsync(IPAddress.Loopback, port); return; }
            catch (SocketException) { await Task.Delay(100); }
        }
        throw new TimeoutException("Companion server did not start.");
    }

    protected async Task<(PairedCompanion companion, FakeSecretStore secrets, string tvSas)> PairAsync()
    {
        var secrets = new FakeSecretStore();
        string? tvSas = null;
        var outcome = await new CompanionPairingClient(secrets).PairAsync("127.0.0.1", _port,
            (sas, _) => { tvSas = sas; return Task.FromResult(true); }, CancellationToken.None);
        return (outcome.Companion, secrets, tvSas!);
    }

}
