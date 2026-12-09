namespace AirLearning.Capture.Companion.Protocol;

/// <summary>Wire message types (contracts/companion-protocol.md v1). Values are part of the protocol.</summary>
public enum MessageType : byte
{
    Hello = 0x01,
    Capabilities = 0x02,
    SelectCamera = 0x03,
    CaptureState = 0x04,
    PreviewFrame = 0x05,
    Observations = 0x06,
    Stats = 0x07,
    StopCapture = 0x08,
    Ping = 0x09,
    Pong = 0x0A,
    Error = 0x0B,
    PairCommit = 0x20,
    PairNonce = 0x21,
    PairReveal = 0x22,
    PairConfirm = 0x23,
    PairComplete = 0x24,
}

public static class ProtocolInfo
{
    public const int Version = 1;
    public const int HeaderSize = 5;
    /// <summary>Upper bound for one message (a 4K JPEG preview stays far below this).</summary>
    public const int MaxPayload = 16 * 1024 * 1024;
}

public abstract record CompanionMessage
{
    public abstract MessageType Type { get; }
}

public sealed record WireMode(int Width, int Height, double Fps, string PixelFormat);

public sealed record WireCamera(string Id, string Name, string Category, string CapturePath, IReadOnlyList<WireMode> Modes);

public sealed record HelloMessage(int Protocol, string AppVersion, IReadOnlyList<string> TvCapabilities) : CompanionMessage
{
    public override MessageType Type => MessageType.Hello;
}

public sealed record CapabilitiesMessage(IReadOnlyList<WireCamera> Cameras, string CapturePath) : CompanionMessage
{
    public override MessageType Type => MessageType.Capabilities;
}

public sealed record SelectCameraMessage(string CameraId, WireMode Mode, bool Mirror) : CompanionMessage
{
    public override MessageType Type => MessageType.SelectCamera;
}

public sealed record CaptureStateMessage(bool Active, WireMode? NegotiatedMode, string? Reason = null) : CompanionMessage
{
    public override MessageType Type => MessageType.CaptureState;
}

/// <summary>Preview image. Payload: 8-byte seq (BE) + 8-byte ts µs (BE) + JPEG bytes.</summary>
public sealed record PreviewFrameMessage(long Seq, long TimestampUs, byte[] Jpeg) : CompanionMessage
{
    public override MessageType Type => MessageType.PreviewFrame;
}

public sealed record WireHand(int TrackId, IReadOnlyList<double[]> Landmarks, string Handedness, double HandednessConf, double Conf);

public sealed record ObservationsMessage(long Seq, long TimestampUs, int FrameWidth, int FrameHeight, IReadOnlyList<WireHand> Hands) : CompanionMessage
{
    public override MessageType Type => MessageType.Observations;
}

public sealed record StageLatency(double Capture, double Pxr, double Track);

public sealed record StatsMessage(double Fps, long Dropped, StageLatency LatencyMs) : CompanionMessage
{
    public override MessageType Type => MessageType.Stats;
}

public sealed record StopCaptureMessage : CompanionMessage
{
    public override MessageType Type => MessageType.StopCapture;
}

public sealed record PingMessage(long TimestampUs) : CompanionMessage
{
    public override MessageType Type => MessageType.Ping;
}

public sealed record PongMessage(long TimestampUs, long PeerTimestampUs) : CompanionMessage
{
    public override MessageType Type => MessageType.Pong;
}

public sealed record ErrorMessage(string Code, string Message) : CompanionMessage
{
    public override MessageType Type => MessageType.Error;

    public const string ProtocolVersion = "ProtocolVersion";
    public const string CameraDisconnected = "CameraDisconnected";
    public const string Overloaded = "Overloaded";
    public const string Unauthorized = "Unauthorized";
    public const string PairingAborted = "PairingAborted";
    public const string PairingLocked = "PairingLocked";
}

public sealed record PairCommitMessage(byte[] C) : CompanionMessage
{
    public override MessageType Type => MessageType.PairCommit;
}

public sealed record PairNonceMessage(byte[] NC) : CompanionMessage
{
    public override MessageType Type => MessageType.PairNonce;
}

public sealed record PairRevealMessage(byte[] NTv) : CompanionMessage
{
    public override MessageType Type => MessageType.PairReveal;
}

public sealed record PairConfirmMessage(bool Accepted) : CompanionMessage
{
    public override MessageType Type => MessageType.PairConfirm;
}

public sealed record PairCompleteMessage(byte[] PairingSecret, string CompanionId) : CompanionMessage
{
    public override MessageType Type => MessageType.PairComplete;
}

public sealed class ProtocolException : Exception
{
    public ProtocolException(string message) : base(message) { }
}
