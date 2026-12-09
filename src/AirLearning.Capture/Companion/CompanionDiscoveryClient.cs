using System.Net;
using System.Net.Sockets;
using AirLearning.Capture.Companion.Protocol;

namespace AirLearning.Capture.Companion;

/// <summary>TV side of <see cref="CompanionDiscovery"/>: broadcasts a few queries and collects the answers.</summary>
public static class CompanionDiscoveryClient
{
    public static async Task<IReadOnlyList<DiscoveredCompanion>> FindAsync(TimeSpan listen, CancellationToken ct)
    {
        var found = new Dictionary<string, DiscoveredCompanion>(StringComparer.Ordinal);
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
        var query = CompanionDiscovery.QueryBytes;
        var target = new IPEndPoint(IPAddress.Broadcast, CompanionDiscovery.Port);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(listen);

        // Broadcasts are lossy on Wi-Fi: send three times, spread over the listening window.
        _ = Task.Run(async () =>
        {
            for (var i = 0; i < 3 && !timeout.IsCancellationRequested; i++)
            {
                try { await udp.SendAsync(query, query.Length, target).ConfigureAwait(false); }
                catch (Exception e) when (e is SocketException or ObjectDisposedException) { return; }
                try { await Task.Delay(TimeSpan.FromMilliseconds(listen.TotalMilliseconds / 3), timeout.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        });

        while (!timeout.IsCancellationRequested)
        {
            var receive = udp.ReceiveAsync();
            var done = await Task.WhenAny(receive, Task.Delay(Timeout.Infinite, timeout.Token)).ConfigureAwait(false);
            if (done != receive)
            {
                // Disposing the socket faults this pending receive ("Operation cancelled"); observe it so it
                // doesn't surface later as an unobserved task exception.
                _ = receive.ContinueWith(t => _ = t.Exception, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                break;
            }
            UdpReceiveResult r;
            try { r = await receive.ConfigureAwait(false); }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { break; }
            if (CompanionDiscovery.ParseReply(r.Buffer, r.RemoteEndPoint.Address) is { } c) found[c.Host + ":" + c.Port] = c;
        }
        ct.ThrowIfCancellationRequested();
        return found.Values.OrderBy(c => c.Host, StringComparer.Ordinal).ToList();
    }
}
