using System.Net.WebSockets;

namespace AirLearning.Capture.Companion.Protocol;

/// <summary>Sends and receives whole protocol messages over a WebSocket (binary frames only).</summary>
public static class WebSocketMessaging
{
    public static Task SendAsync(WebSocket socket, CompanionMessage message, CancellationToken ct) =>
        socket.SendAsync(new ArraySegment<byte>(MessageCodec.Encode(message)), WebSocketMessageType.Binary, true, ct);

    /// <summary>Returns the next message, or null when the peer closed the connection.</summary>
    public static async Task<CompanionMessage?> ReceiveAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        using var ms = new MemoryStream();
        while (true)
        {
            var r = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            if (r.MessageType != WebSocketMessageType.Binary) throw new ProtocolException("Text frames are not part of the protocol.");
            ms.Write(buffer, 0, r.Count);
            if (ms.Length > ProtocolInfo.MaxPayload + ProtocolInfo.HeaderSize) throw new ProtocolException("Message too large.");
            if (r.EndOfMessage) break;
        }
        return MessageCodec.Decode(new ReadOnlySpan<byte>(ms.GetBuffer(), 0, (int)ms.Length));
    }

    public static async Task CloseQuietlyAsync(WebSocket socket, WebSocketCloseStatus status, string reason)
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await socket.CloseAsync(status, reason, cts.Token).ConfigureAwait(false);
            }
        }
        catch (Exception) { /* peer already gone */ }
    }
}
