using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;

namespace AirLearning.Tv;

/// <summary>
/// Developer log for DEBUG builds only. Retail Samsung TVs give no dlog, shell or file access, so the app sends
/// short text lines (startup steps, exceptions) over UDP to the companion PC (run it with <c>--tv-log</c>).
/// The target host is fixed at build time: <c>dotnet build -p:DevLogHost=192.168.0.199</c>.
/// Release builds contain no sender. No camera data or personal data is ever logged.
/// </summary>
internal static class DevLog
{
#if DEBUG
    private const int Port = 47801;
    private static readonly object Gate = new();
    private static UdpClient? _udp;
    private static IPEndPoint? _target;

    static DevLog()
    {
        var host = typeof(DevLog).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "DevLogHost")?.Value;
        if (!string.IsNullOrWhiteSpace(host) && IPAddress.TryParse(host, out var ip))
        {
            _target = new IPEndPoint(ip, Port);
            try { _udp = new UdpClient(); } catch (SocketException) { _udp = null; }
        }
    }
#endif

    public static void Info(string message)
    {
#if DEBUG
        if (_udp is null || _target is null) return;
        var bytes = Encoding.UTF8.GetBytes(message.Length > 3800 ? message.Substring(0, 3800) : message);
        lock (Gate)
        {
            try { _udp.Send(bytes, bytes.Length, _target); } catch (Exception) { /* logging must never fail the app */ }
        }
#endif
    }

    public static void Error(string where, Exception ex) => Info($"ERROR in {where}: {ex}");

    /// <summary>Unhandled and unobserved exceptions are reported before the process dies.</summary>
    public static void HookGlobalHandlers()
    {
#if DEBUG
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Info($"UNHANDLED (terminating={e.IsTerminating}): {e.ExceptionObject}");
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>
            Info($"UNOBSERVED TASK: {e.Exception}");
#endif
    }
}
