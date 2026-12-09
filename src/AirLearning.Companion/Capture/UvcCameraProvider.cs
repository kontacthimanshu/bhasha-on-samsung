using System.Runtime.CompilerServices;
using AirLearning.Capture.Contracts;

namespace AirLearning.Companion.Capture;

/// <summary>
/// USB webcams / UVC cameras on the companion (T043). Device indices claimed by an HDMI capture adapter
/// (capture-adapters.json) are excluded here and reported by <see cref="HdmiCaptureCameraProvider"/>.
/// </summary>
public sealed class UvcCameraProvider : ICameraProvider
{
    private readonly int _maxIndex;
    private readonly HashSet<int> _excluded;

    public UvcCameraProvider(int maxIndex = 6, IEnumerable<int>? excludedIndices = null)
    {
        _maxIndex = maxIndex;
        _excluded = new HashSet<int>(excludedIndices ?? Array.Empty<int>());
    }

    public string ProviderId => "uvc";
    public event EventHandler<CameraDeviceEvent>? DeviceChanged;

    public static int IndexOf(CameraDevice device) =>
        int.Parse(device.Id.Substring(device.Id.IndexOf(':') + 1), System.Globalization.CultureInfo.InvariantCulture);

    public async IAsyncEnumerable<CameraDevice> DiscoverAsync([EnumeratorCancellation] CancellationToken ct)
    {
        for (var i = 0; i <= _maxIndex; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (_excluded.Contains(i)) continue;
            var exists = await Task.Run(() => UvcDevices.Exists(i), ct);
            if (exists) yield return new CameraDevice($"uvc:{i}", $"USB camera {i}", CameraCategory.Webcam, CapturePath.CompanionUvc);
        }
    }

    public Task<CameraCapabilities> GetCapabilitiesAsync(CameraDevice device, CancellationToken ct) =>
        Task.Run(() => UvcDevices.ProbeModes(IndexOf(device)), ct);

    public Task<ICameraSession> OpenAsync(CameraDevice device, CaptureRequest request, CancellationToken ct)
    {
        if (!request.Authorization.IsAuthorized)
        {
            DeviceChanged?.Invoke(this, new CameraDeviceEvent(device, CameraDeviceEventKind.Unauthorized));
            throw new CameraUnauthorizedException();
        }
        return Task.Run(() => UvcDevices.Open(IndexOf(device), request), ct);
    }

    public ValueTask DisposeAsync() => default;
}
