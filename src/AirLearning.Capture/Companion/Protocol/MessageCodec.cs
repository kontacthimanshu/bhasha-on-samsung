using System.Buffers.Binary;
using System.Text.Json;

namespace AirLearning.Capture.Companion.Protocol;

/// <summary>
/// Binary framing: 1-byte type + 4-byte big-endian payload length + payload.
/// Control messages carry UTF-8 JSON; PreviewFrame carries a 16-byte header plus raw JPEG bytes (T041).
/// </summary>
public static class MessageCodec
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static byte[] Encode(CompanionMessage message)
    {
        byte[] payload;
        if (message is PreviewFrameMessage p)
        {
            payload = new byte[16 + p.Jpeg.Length];
            BinaryPrimitives.WriteInt64BigEndian(payload.AsSpan(0, 8), p.Seq);
            BinaryPrimitives.WriteInt64BigEndian(payload.AsSpan(8, 8), p.TimestampUs);
            p.Jpeg.CopyTo(payload, 16);
        }
        else
        {
            payload = JsonSerializer.SerializeToUtf8Bytes(message, message.GetType(), Json);
        }
        if (payload.Length > ProtocolInfo.MaxPayload) throw new ProtocolException("Payload too large.");
        var frame = new byte[ProtocolInfo.HeaderSize + payload.Length];
        frame[0] = (byte)message.Type;
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1, 4), payload.Length);
        payload.CopyTo(frame, ProtocolInfo.HeaderSize);
        return frame;
    }

    public static CompanionMessage Decode(ReadOnlySpan<byte> frame)
    {
        if (frame.Length < ProtocolInfo.HeaderSize) throw new ProtocolException("Frame shorter than header.");
        var type = (MessageType)frame[0];
        var length = BinaryPrimitives.ReadInt32BigEndian(frame.Slice(1, 4));
        if (length < 0 || length > ProtocolInfo.MaxPayload) throw new ProtocolException("Invalid payload length.");
        if (frame.Length != ProtocolInfo.HeaderSize + length) throw new ProtocolException("Length does not match frame size.");
        var payload = frame.Slice(ProtocolInfo.HeaderSize, length);

        if (type == MessageType.PreviewFrame)
        {
            if (payload.Length < 16) throw new ProtocolException("PreviewFrame too short.");
            return new PreviewFrameMessage(
                BinaryPrimitives.ReadInt64BigEndian(payload.Slice(0, 8)),
                BinaryPrimitives.ReadInt64BigEndian(payload.Slice(8, 8)),
                payload.Slice(16).ToArray());
        }

        var target = type switch
        {
            MessageType.Hello => typeof(HelloMessage),
            MessageType.Capabilities => typeof(CapabilitiesMessage),
            MessageType.SelectCamera => typeof(SelectCameraMessage),
            MessageType.CaptureState => typeof(CaptureStateMessage),
            MessageType.Observations => typeof(ObservationsMessage),
            MessageType.Stats => typeof(StatsMessage),
            MessageType.StopCapture => typeof(StopCaptureMessage),
            MessageType.Ping => typeof(PingMessage),
            MessageType.Pong => typeof(PongMessage),
            MessageType.Error => typeof(ErrorMessage),
            MessageType.PairCommit => typeof(PairCommitMessage),
            MessageType.PairNonce => typeof(PairNonceMessage),
            MessageType.PairReveal => typeof(PairRevealMessage),
            MessageType.PairConfirm => typeof(PairConfirmMessage),
            MessageType.PairComplete => typeof(PairCompleteMessage),
            _ => throw new ProtocolException($"Unknown message type 0x{(byte)type:X2}."),
        };
        try
        {
            return (CompanionMessage)(JsonSerializer.Deserialize(payload, target, Json)
                ?? throw new ProtocolException("Empty message."));
        }
        catch (JsonException e)
        {
            throw new ProtocolException("Malformed payload: " + e.Message);
        }
    }

    /// <summary>Returns an Error message when the peer's protocol version is unsupported, else null.</summary>
    public static ErrorMessage? CheckHello(HelloMessage hello) =>
        hello.Protocol == ProtocolInfo.Version
            ? null
            : new ErrorMessage(ErrorMessage.ProtocolVersion, $"Protocol {hello.Protocol} is not supported; expected {ProtocolInfo.Version}.");
}
