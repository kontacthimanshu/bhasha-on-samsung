using System.Threading.Channels;
using AirLearning.Core.Primitives;
using AirLearning.Core.Privacy;
using AirLearning.Core.Session;
using Pxr.Core;

namespace AirLearning.Capture.Contracts;

public enum CameraCategory { Webcam, Uvc, Integrated, Dslr, Mirrorless, Network, Unknown }

/// <summary>How the frames reach the engine (Principle II).</summary>
public enum CapturePath { TvDirect, CompanionUvc, CompanionHdmiUvc }

[DataLifetime(DataLifetime.Session)]
public sealed record CameraDevice(string Id, string Name, CameraCategory Category, CapturePath CapturePath);

public sealed record CaptureMode(int Width, int Height, double Fps, PixelFormat PixelFormat)
{
    public override string ToString() => $"{Width}x{Height}@{Fps:0.#} {PixelFormat}";
}

public sealed record CameraCapabilities(IReadOnlyList<CaptureMode> Modes, bool SupportsMirroring, string? Notes = null);

public sealed record CaptureRequest(CaptureMode Preferred, ICameraAuthorization Authorization, bool Mirror = false, int QueueCapacity = 3);

public enum CameraDeviceEventKind { Connected, Disconnected, Unauthorized }

public sealed record CameraDeviceEvent(CameraDevice Device, CameraDeviceEventKind Kind);

public readonly record struct CaptureStats(long Delivered, long Dropped, double Fps);

/// <summary>
/// One decoded camera frame as a frozen PXR source matrix (Transient-frame).
/// Dispose returns the pooled pixel buffer.
/// </summary>
[DataLifetime(DataLifetime.TransientFrame)]
public sealed class CapturedFrame : IDisposable
{
    public CapturedFrame(long sequence, MonotonicTimestamp timestamp, CaptureMode mode, PxrMatrix pixels, int orientationDegrees = 0, bool mirrored = false)
    {
        Sequence = sequence;
        Timestamp = timestamp;
        Mode = mode;
        Pixels = pixels;
        OrientationDegrees = orientationDegrees;
        Mirrored = mirrored;
    }

    public long Sequence { get; }
    public MonotonicTimestamp Timestamp { get; }
    public CaptureMode Mode { get; }
    public PxrMatrix Pixels { get; }
    public int OrientationDegrees { get; }
    public bool Mirrored { get; }
    public bool IsDisposed => Pixels.IsDisposed;

    public void Dispose() => Pixels.Dispose();
}

public interface ICameraProvider : IAsyncDisposable
{
    /// <summary>e.g. "tizen-direct", "companion", "uvc", "hdmi-uvc".</summary>
    string ProviderId { get; }
    IAsyncEnumerable<CameraDevice> DiscoverAsync(CancellationToken ct);
    Task<CameraCapabilities> GetCapabilitiesAsync(CameraDevice device, CancellationToken ct);

    /// <summary>Opens the device. Throws <see cref="CameraUnauthorizedException"/> unless the parent authorized capture.</summary>
    Task<ICameraSession> OpenAsync(CameraDevice device, CaptureRequest request, CancellationToken ct);

    event EventHandler<CameraDeviceEvent>? DeviceChanged;
}

public interface ICameraSession : IAsyncDisposable
{
    /// <summary>The mode actually delivered, which may differ from the request.</summary>
    CaptureMode NegotiatedMode { get; }
    /// <summary>Bounded; the oldest frames are dropped under overload.</summary>
    ChannelReader<CapturedFrame> Frames { get; }
    CaptureStats Stats { get; }
    /// <summary>Stops acquisition immediately (FR-086).</summary>
    Task StopAsync();
}

public sealed class CameraUnauthorizedException : Exception
{
    public CameraUnauthorizedException(string message = "The parent has not authorized camera capture.") : base(message) { }
}

public sealed class CameraDisconnectedException : Exception
{
    public CameraDisconnectedException(string message = "The camera was disconnected.", Exception? inner = null) : base(message, inner) { }
}

/// <summary>The platform or device does not support the requested capability; recorded, never hidden.</summary>
public sealed class CameraNotSupportedException : Exception
{
    public CameraNotSupportedException(string message, Exception? inner = null) : base(message, inner) { }
}
