using System.Buffers.Binary;
using System.Text.Json;
using AirLearning.Capture.Companion.Protocol;

namespace AirLearning.Capture.Tests;

/// <summary>T038 — framing and round-trip of every message type.</summary>
public class CompanionProtocolSerializationTests
{
    private static readonly WireMode Mode = new(1280, 720, 30, "Rgb24");

    public static IEnumerable<object[]> AllMessages() => new CompanionMessage[]
    {
        new HelloMessage(1, "1.0.0", new[] { "nui", "tts" }),
        new CapabilitiesMessage(new[] { new WireCamera("cam0", "USB Webcam", "Webcam", "CompanionUvc", new[] { Mode }) }, "CompanionUvc"),
        new SelectCameraMessage("cam0", Mode, true),
        new CaptureStateMessage(true, Mode),
        new CaptureStateMessage(false, null, "Stopped"),
        new PreviewFrameMessage(42, 123_456, new byte[] { 0xFF, 0xD8, 1, 2, 3, 0xFF, 0xD9 }),
        new ObservationsMessage(42, 123_456, 1280, 720, new[] { new WireHand(1, Enumerable.Range(0, 21).Select(i => new[] { i / 21.0, 0.5, 0.0 }).ToList(), "Right", 0.9, 0.95) }),
        new StatsMessage(29.7, 3, new StageLatency(4.1, 1.2, 18.5)),
        new StopCaptureMessage(),
        new PingMessage(1000),
        new PongMessage(1000, 2000),
        new ErrorMessage(ErrorMessage.CameraDisconnected, "Camera unplugged"),
        new PairCommitMessage(Enumerable.Repeat((byte)7, 32).ToArray()),
        new PairNonceMessage(Enumerable.Repeat((byte)8, 32).ToArray()),
        new PairRevealMessage(Enumerable.Repeat((byte)9, 32).ToArray()),
        new PairConfirmMessage(true),
        new PairCompleteMessage(Enumerable.Repeat((byte)1, 32).ToArray(), "companion-1"),
    }.Select(m => new object[] { m });

    [Theory]
    [MemberData(nameof(AllMessages))]
    public void EveryMessage_RoundTrips_WithHeaderFraming(CompanionMessage message)
    {
        var bytes = MessageCodec.Encode(message);
        Assert.Equal((byte)message.Type, bytes[0]);
        Assert.Equal(bytes.Length - 5, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(1, 4)));

        var decoded = MessageCodec.Decode(bytes);
        Assert.Equal(message.GetType(), decoded.GetType());
        // Records with collections compare by reference; compare canonical JSON + raw bytes instead.
        Assert.Equal(JsonSerializer.Serialize(message, message.GetType()), JsonSerializer.Serialize(decoded, decoded.GetType()));
        Assert.Equal(bytes, MessageCodec.Encode(decoded));
    }

    [Fact]
    public void PreviewFrame_CarriesRawJpegBytes_NotJson()
    {
        var jpeg = new byte[] { 0xFF, 0xD8, 0xAA, 0xFF, 0xD9 };
        var bytes = MessageCodec.Encode(new PreviewFrameMessage(1, 2, jpeg));
        Assert.Equal(5 + 16 + jpeg.Length, bytes.Length);
        Assert.Equal(jpeg, bytes.AsSpan(21).ToArray());
    }

    [Fact]
    public void ProtocolVersionMismatch_YieldsProtocolVersionError()
    {
        Assert.Null(MessageCodec.CheckHello(new HelloMessage(1, "1", Array.Empty<string>())));
        var err = MessageCodec.CheckHello(new HelloMessage(2, "1", Array.Empty<string>()));
        Assert.NotNull(err);
        Assert.Equal(ErrorMessage.ProtocolVersion, err!.Code);
    }

    [Fact]
    public void MalformedFrames_AreRejected()
    {
        Assert.Throws<ProtocolException>(() => MessageCodec.Decode(new byte[] { 1, 0, 0 }));
        Assert.Throws<ProtocolException>(() => MessageCodec.Decode(new byte[] { 0x7F, 0, 0, 0, 0 }));
        Assert.Throws<ProtocolException>(() => MessageCodec.Decode(new byte[] { 1, 0, 0, 0, 9, 1 }));
        Assert.Throws<ProtocolException>(() => MessageCodec.Decode(new byte[] { 1, 0, 0, 0, 1, (byte)'{' }));
    }
}
