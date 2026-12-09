using System.Diagnostics;
using AirLearning.Capture.Contracts;

namespace AirLearning.Companion.Server;

/// <summary>
/// Cameras and their modes, probed once in the background and then served from memory.
/// Opening a camera to probe it is slow on Windows (Media Foundation took minutes for two webcams on the owner's PC,
/// 2026-12-09). Probing on every TV Hello made the TV give up after 15 s, and the busy session then refused
/// reconnects. The probe starts when the companion starts. A TV Hello waits for the probe already running,
/// never a new one. <see cref="Refresh"/> re-probes, for example after a USB camera is plugged in.
/// </summary>
public sealed class CameraCatalog
{
    public sealed record Entry(ICameraProvider Provider, CameraDevice Device, CameraCapabilities Capabilities);

    private readonly IReadOnlyList<ICameraProvider> _providers;
    private readonly Action<string> _log;
    private readonly object _gate = new();
    private Task<IReadOnlyList<Entry>>? _probe;

    public CameraCatalog(IReadOnlyList<ICameraProvider> providers, Action<string>? log = null)
    {
        _providers = providers;
        _log = log ?? (_ => { });
    }

    /// <summary>Starts a probe if none has run yet; returns immediately.</summary>
    public void Start() { lock (_gate) _probe ??= ProbeAsync(); }

    /// <summary>Discards the cached list and probes again (a probe already in flight is reused).</summary>
    public void Refresh()
    {
        lock (_gate)
            if (_probe is null || _probe.IsCompleted) _probe = ProbeAsync();
    }

    /// <summary>The cameras, waiting for the current probe if it is still running.</summary>
    public Task<IReadOnlyList<Entry>> GetAsync(CancellationToken ct)
    {
        Task<IReadOnlyList<Entry>> probe;
        lock (_gate) probe = _probe ??= ProbeAsync();
        return probe.IsCompleted ? probe : probe.WaitAsync(ct);
    }

    /// <summary>True when a finished probe found the camera; false triggers a refresh for the next request.</summary>
    public async Task<Entry?> FindAsync(string cameraId, CancellationToken ct)
    {
        var entry = (await GetAsync(ct)).FirstOrDefault(e => e.Device.Id == cameraId);
        if (entry is null) Refresh();
        return entry;
    }

    private Task<IReadOnlyList<Entry>> ProbeAsync() => Task.Run<IReadOnlyList<Entry>>(async () =>
    {
        var sw = Stopwatch.StartNew();
        var list = new List<Entry>();
        foreach (var p in _providers)
        {
            try
            {
                await foreach (var d in p.DiscoverAsync(CancellationToken.None))
                {
                    try { list.Add(new Entry(p, d, await p.GetCapabilitiesAsync(d, CancellationToken.None))); }
                    catch (Exception e) when (e is not OperationCanceledException) { _log($"Camera {d.Id} skipped: {e.Message}"); }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException) { _log($"Camera provider '{p.ProviderId}' failed: {e.Message}"); }
        }
        _log($"Cameras ready: {list.Count} found in {sw.Elapsed.TotalSeconds:N1} s" +
             (list.Count == 0 ? "" : $" ({string.Join(", ", list.Select(e => e.Device.Id))})") + ".");
        return list;
    });
}
