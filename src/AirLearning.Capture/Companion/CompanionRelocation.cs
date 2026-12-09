using AirLearning.Capture.Companion.Protocol;
using AirLearning.Core.Settings;

namespace AirLearning.Capture.Companion;

/// <summary>
/// Finds a paired companion that has moved to a new address (for example, the router gave the PC a new IP by DHCP),
/// so the TV can follow it without pairing again.
/// The match only picks the address. Trust is unchanged: the new address must still present the certificate pinned
/// at pairing and accept the pairing secret. A false discovery answer can make the connection fail, but it cannot
/// make the TV trust another device.
/// </summary>
public static class CompanionRelocation
{
    /// <summary>
    /// The discovery answer for <paramref name="paired"/> at a different address, or null. Null also when several
    /// answers carry the same short ID, because the TV can't tell which one is the paired companion.
    /// </summary>
    public static DiscoveredCompanion? FindMoved(PairedCompanion paired, IReadOnlyList<DiscoveredCompanion> found)
    {
        var id = CompanionDiscovery.ShortId(paired.CompanionId);
        var matches = found.Where(c => string.Equals(c.ShortId, id, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count != 1) return null;
        var m = matches[0];
        return string.Equals(m.Host, paired.Host, StringComparison.OrdinalIgnoreCase) && m.Port == paired.Port ? null : m;
    }

    /// <summary>The pairing record with the new address; fingerprint, name and ID are kept.</summary>
    public static PairedCompanion MovedTo(PairedCompanion paired, DiscoveredCompanion moved) =>
        paired with { Host = moved.Host, Port = moved.Port };
}
