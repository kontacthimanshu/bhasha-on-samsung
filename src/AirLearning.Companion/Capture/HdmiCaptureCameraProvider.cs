using System.Runtime.CompilerServices;
using System.Text.Json;
using AirLearning.Capture.Contracts;

namespace AirLearning.Companion.Capture;

/// <summary>One HDMI-to-USB (UVC) capture adapter carrying a camera's clean-HDMI live view.</summary>
public sealed record CaptureAdapter(int Index, string Name, CameraCategory Category = CameraCategory.Dslr, string? CameraModel = null);

/// <summary>
/// DSLR / mirrorless cameras through an HDMI-UVC capture adapter (T044). Only adapters listed in
/// <c>capture-adapters.json</c> are reported, as Dslr/Mirrorless with <see cref="CapturePath.CompanionHdmiUvc"/>.
/// A DSLR plugged in directly over USB is never treated as a webcam: unless it exposes a real UVC
/// webcam mode it does not appear as a video device at all, and it is never classified Dslr unless configured here.
/// </summary>
public sealed class HdmiCaptureCameraProvider : ICameraProvider
{
    private readonly IReadOnlyList<CaptureAdapter> _adapters;

    public HdmiCaptureCameraProvider(IReadOnlyList<CaptureAdapter> adapters) => _adapters = adapters;

    public static IReadOnlyList<CaptureAdapter> LoadConfig(string configDir)
    {
        var path = Path.Combine(configDir, "capture-adapters.json");
        if (!File.Exists(path)) return Array.Empty<CaptureAdapter>();
        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        opts.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        var list = JsonSerializer.Deserialize<List<CaptureAdapter>>(File.ReadAllText(path), opts) ?? new();
        foreach (var a in list)
            if (a.Category is not (CameraCategory.Dslr or CameraCategory.Mirrorless))
                throw new InvalidDataException($"capture-adapters.json: adapter '{a.Name}' must have category Dslr or Mirrorless.");
        return list;
    }

    public IEnumerable<int> ClaimedIndices => _adapters.Select(a => a.Index);
    public string ProviderId => "hdmi-uvc";
    public event EventHandler<CameraDeviceEvent>? DeviceChanged;

    public async IAsyncEnumerable<CameraDevice> DiscoverAsync([EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var a in _adapters)
        {
            var exists = await Task.Run(() => UvcDevices.Exists(a.Index), ct);
            if (exists)
                yield return new CameraDevice($"hdmi:{a.Index}", $"{a.CameraModel ?? "Camera"} via {a.Name}", a.Category, CapturePath.CompanionHdmiUvc);
        }
    }

    public Task<CameraCapabilities> GetCapabilitiesAsync(CameraDevice device, CancellationToken ct) =>
        Task.Run(() => UvcDevices.ProbeModes(UvcCameraProvider.IndexOf(device)) with
        {
            Notes = "HDMI capture: the camera must output clean HDMI (no overlays) and have auto power-off disabled.",
        }, ct);

    public Task<ICameraSession> OpenAsync(CameraDevice device, CaptureRequest request, CancellationToken ct)
    {
        if (!request.Authorization.IsAuthorized)
        {
            DeviceChanged?.Invoke(this, new CameraDeviceEvent(device, CameraDeviceEventKind.Unauthorized));
            throw new CameraUnauthorizedException();
        }
        return Task.Run(() => UvcDevices.Open(UvcCameraProvider.IndexOf(device), request), ct);
    }

    public ValueTask DisposeAsync() => default;
}
