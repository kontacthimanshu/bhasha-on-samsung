using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace AirLearning.Companion.Server;

/// <summary>Accepts only private-LAN peers: RFC 1918, link-local, IPv6 ULA/link-local and loopback (FR-087).</summary>
public static class LanFilter
{
    public static bool IsAllowed(IPAddress? address)
    {
        if (address is null) return false;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254);
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = address.GetAddressBytes();
            return address.IsIPv6LinkLocal || (b[0] & 0xFE) == 0xFC;
        }
        return false;
    }

    /// <summary>
    /// The addresses the server binds to by default: loopback plus this machine's private-LAN
    /// addresses (T169). It never binds to a public address, so even a host with a public interface
    /// does not expose the camera.
    /// </summary>
    public static IReadOnlyList<IPAddress> LanBindAddresses()
    {
        var list = new List<IPAddress> { IPAddress.Loopback };
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var u in nic.GetIPProperties().UnicastAddresses)
                if (u.Address.AddressFamily == AddressFamily.InterNetwork && IsAllowed(u.Address) && !list.Contains(u.Address))
                    list.Add(u.Address);
        }
        return list;
    }
}
