using System.Net;
using System.Net.Sockets;
using AirLearning.Capture.Companion.Protocol;

namespace AirLearning.Companion.Server;

/// <summary>
/// Answers TV discovery broadcasts (<see cref="CompanionDiscovery"/>) so the parent picks the companion from a list
/// instead of typing its IP address with the remote. Only LAN senders get an answer. Queries are rate-limited.
/// </summary>
public static class DiscoveryResponder
{
    public static async Task RunAsync(int wssPort, string companionId, Action<string> log, CancellationToken ct)
    {
        UdpClient udp;
        try { udp = new UdpClient(new IPEndPoint(IPAddress.Any, CompanionDiscovery.Port)); }
        catch (SocketException e)
        {
            log($"TV discovery unavailable (UDP {CompanionDiscovery.Port}: {e.Message}). Enter the address on the TV instead.");
            return;
        }
        using (udp)
        {
            var reply = CompanionDiscovery.Reply(wssPort, companionId);
            var lastReply = new Dictionary<IPAddress, DateTime>();
            while (!ct.IsCancellationRequested)
            {
                UdpReceiveResult r;
                try { r = await udp.ReceiveAsync(ct); }
                catch (OperationCanceledException) { break; }
                catch (SocketException) { continue; }
                var from = r.RemoteEndPoint.Address;
                if (!LanFilter.IsAllowed(from) || !CompanionDiscovery.IsQuery(r.Buffer)) continue;
                var now = DateTime.UtcNow;
                if (lastReply.TryGetValue(from, out var t) && now - t < TimeSpan.FromMilliseconds(200)) continue;
                lastReply[from] = now;
                if (lastReply.Count > 256) lastReply.Clear();
                try { await udp.SendAsync(reply, r.RemoteEndPoint, ct); } catch (SocketException) { }
            }
        }
    }
}
