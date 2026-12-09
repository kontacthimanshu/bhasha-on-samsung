using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AirLearning.Companion.Server;

/// <summary>
/// Developer aid, opt-in with <c>--tv-log</c>. It receives the plain-text startup and diagnostic lines that a
/// DEBUG build of the TV app sends over UDP. Retail Samsung TVs give developers no log or file access, so this is
/// the only way to see why the app fails on a real TV.
/// Only LAN senders are accepted (<see cref="LanFilter"/>). Each line is printed with a [TV] prefix and appended
/// to a local text file. The data is text only, never camera frames, and Release TV builds never send it.
/// </summary>
public sealed class TvLogListener
{
    public const int DefaultPort = 47801;
    private const int MaxLine = 4096;

    public static async Task RunAsync(int port, string logFile, CancellationToken ct)
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
        Directory.CreateDirectory(Path.GetDirectoryName(logFile)!);
        Console.WriteLine($"  TV log:       listening on UDP {port}, writing {logFile}");
        while (!ct.IsCancellationRequested)
        {
            UdpReceiveResult r;
            try { r = await udp.ReceiveAsync(ct); }
            catch (OperationCanceledException) { break; }
            catch (SocketException) { continue; }
            if (!LanFilter.IsAllowed(r.RemoteEndPoint.Address)) continue;
            var text = Encoding.UTF8.GetString(r.Buffer, 0, Math.Min(r.Buffer.Length, MaxLine));
            var line = $"[TV {r.RemoteEndPoint.Address} {DateTime.Now:HH:mm:ss.fff}] {Sanitize(text)}";
            Console.WriteLine(line);
            try { await File.AppendAllTextAsync(logFile, line + Environment.NewLine, ct); }
            catch (IOException) { }
        }
    }

    /// <summary>Strips control characters except newline and tab, so a sender cannot rewrite the operator console.</summary>
    internal static string Sanitize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s) sb.Append(char.IsControl(c) && c != '\n' && c != '\t' ? '?' : c);
        return sb.ToString();
    }
}
