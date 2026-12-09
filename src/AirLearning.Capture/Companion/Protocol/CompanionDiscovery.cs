using System.Globalization;
using System.Net;
using System.Text;

namespace AirLearning.Capture.Companion.Protocol;

/// <summary>
/// LAN discovery, so a parent never types an IP address with a TV remote. The TV broadcasts
/// <see cref="Query"/> on UDP <see cref="Port"/>. Each companion answers the sender directly with
/// "PXR-COMPANION 1 {wssPort} {shortId}".
/// The answer reveals only that a companion runs at that address, which a port scan of the LAN would show anyway.
/// Trust still comes from pairing: numeric comparison plus a pinned certificate. Discovery only fills in the address.
/// </summary>
public static class CompanionDiscovery
{
    public const int Port = 47802;
    public const string Query = "PXR-DISCOVER 1";
    private const string ReplyPrefix = "PXR-COMPANION 1 ";

    public static byte[] QueryBytes => Encoding.ASCII.GetBytes(Query);

    public static bool IsQuery(byte[] datagram) =>
        datagram.Length == Query.Length && Encoding.ASCII.GetString(datagram) == Query;

    public static byte[] Reply(int wssPort, string companionId) =>
        Encoding.ASCII.GetBytes(ReplyPrefix + wssPort.ToString(CultureInfo.InvariantCulture) + " " + ShortId(companionId));

    /// <summary>Parses a reply; null for anything else (wrong prefix, bad port, oversized).</summary>
    public static DiscoveredCompanion? ParseReply(byte[] datagram, IPAddress from)
    {
        if (datagram.Length > 128) return null;
        var s = Encoding.ASCII.GetString(datagram);
        if (!s.StartsWith(ReplyPrefix, StringComparison.Ordinal)) return null;
        var parts = s.Substring(ReplyPrefix.Length).Split(' ');
        if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535)
            return null;
        if (parts[1].Length is 0 or > 16) return null;
        foreach (var c in parts[1]) if (!Uri.IsHexDigit(c)) return null;
        return new DiscoveredCompanion(from.ToString(), port, parts[1]);
    }

    public static string ShortId(string companionId)
    {
        var hex = new StringBuilder();
        foreach (var c in companionId) if (Uri.IsHexDigit(c)) hex.Append(char.ToLowerInvariant(c));
        return hex.Length >= 6 ? hex.ToString(0, 6) : "000000";
    }
}

public sealed record DiscoveredCompanion(string Host, int Port, string ShortId);
