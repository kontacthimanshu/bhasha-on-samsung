using System.Net.WebSockets;
using System.Threading.Channels;
using AirLearning.Capture.Companion.Protocol;
using OpenCvSharp;
using Pxr.Core;

namespace AirLearning.Companion.Server;

public sealed record PreviewOptions(int MaxWidth = 960, int JpegQuality = 70);

/// <summary>
/// The single writer to the TV WebSocket (T046). Previews: at most 2 unsent, oldest dropped.
/// Observations: at most 5 queued, oldest dropped and counted. Control messages are never dropped.
/// </summary>
public sealed class PreviewStreamer
{
    private readonly Channel<CompanionMessage> _control = Channel.CreateUnbounded<CompanionMessage>();
    private readonly Channel<CompanionMessage> _observations;
    private readonly Channel<CompanionMessage> _previews;
    private readonly PreviewOptions _options;
    private long _droppedPreviews;
    private long _droppedObservations;

    public PreviewStreamer(PreviewOptions? options = null)
    {
        _options = options ?? new PreviewOptions();
        _previews = Channel.CreateBounded<CompanionMessage>(new BoundedChannelOptions(2) { FullMode = BoundedChannelFullMode.DropOldest },
            _ => Interlocked.Increment(ref _droppedPreviews));
        _observations = Channel.CreateBounded<CompanionMessage>(new BoundedChannelOptions(5) { FullMode = BoundedChannelFullMode.DropOldest },
            _ => Interlocked.Increment(ref _droppedObservations));
    }

    public long DroppedPreviews => Interlocked.Read(ref _droppedPreviews);
    public long DroppedObservations => Interlocked.Read(ref _droppedObservations);

    public void SendControl(CompanionMessage m) => _control.Writer.TryWrite(m);
    public void SendObservations(ObservationsMessage m) => _observations.Writer.TryWrite(m);

    /// <summary>JPEG-encodes a preview of the frame (RGB → BGR for the encoder) and queues it.</summary>
    public void SendPreview(long seq, long timestampUs, PxrMatrix rgb)
    {
        _previews.Writer.TryWrite(new PreviewFrameMessage(seq, timestampUs, EncodeJpeg(rgb, _options)));
    }

    public static byte[] EncodeJpeg(PxrMatrix rgb, PreviewOptions options)
    {
        if (rgb.Format != PixelFormat.Rgb24) throw new ArgumentException("Preview expects Rgb24.", nameof(rgb));
        using var mat = new Mat(rgb.Height, rgb.Width, MatType.CV_8UC3);
        var rowBytes = rgb.Width * 3;
        var buffer = new byte[rowBytes];
        for (var y = 0; y < rgb.Height; y++)
        {
            rgb.GetRow(y).Slice(0, rowBytes).CopyTo(buffer);
            System.Runtime.InteropServices.Marshal.Copy(buffer, 0, mat.Ptr(y), rowBytes);
        }
        using var bgr = new Mat();
        Cv2.CvtColor(mat, bgr, ColorConversionCodes.RGB2BGR);
        Mat toEncode = bgr;
        using var resized = new Mat();
        if (bgr.Cols > options.MaxWidth)
        {
            var h = (int)Math.Round(bgr.Rows * (options.MaxWidth / (double)bgr.Cols));
            Cv2.Resize(bgr, resized, new Size(options.MaxWidth, h), 0, 0, InterpolationFlags.Area);
            toEncode = resized;
        }
        Cv2.ImEncode(".jpg", toEncode, out var jpeg, new ImageEncodingParam(ImwriteFlags.JpegQuality, options.JpegQuality));
        return jpeg;
    }

    /// <summary>Writes queued messages to the socket until cancelled: control, then observations, then previews.</summary>
    public async Task RunAsync(WebSocket socket, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            CompanionMessage? next = null;
            if (_control.Reader.TryRead(out var c)) next = c;
            else if (_observations.Reader.TryRead(out var o)) next = o;
            else if (_previews.Reader.TryRead(out var p)) next = p;
            if (next is null)
            {
                var waits = new[]
                {
                    _control.Reader.WaitToReadAsync(ct).AsTask(),
                    _observations.Reader.WaitToReadAsync(ct).AsTask(),
                    _previews.Reader.WaitToReadAsync(ct).AsTask(),
                };
                try { await Task.WhenAny(waits); } catch (OperationCanceledException) { break; }
                continue;
            }
            await socket.SendAsync(MessageCodec.Encode(next), WebSocketMessageType.Binary, true, ct);
        }
    }

    /// <summary>Drops every queued preview and observation (capture stopped).</summary>
    public void Clear()
    {
        while (_previews.Reader.TryRead(out _)) { }
        while (_observations.Reader.TryRead(out _)) { }
    }
}
