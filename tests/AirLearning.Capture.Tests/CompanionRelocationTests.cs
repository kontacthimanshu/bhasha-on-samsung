using AirLearning.Capture.Companion;
using AirLearning.Capture.Companion.Protocol;
using AirLearning.Core.Settings;

namespace AirLearning.Capture.Tests;

/// <summary>A paired companion whose PC got a new IP is followed by its ID; nothing else is picked.</summary>
public class CompanionRelocationTests
{
    private const string Id = "3F9A0B7C11223344556677889900AABB";
    private static readonly PairedCompanion Paired = new("AB12", "Living-room PC", Id, "192.168.0.199", 47800);
    private static readonly string Short = CompanionDiscovery.ShortId(Id);

    [Fact]
    public void SameCompanion_AtNewAddress_IsFound()
    {
        var moved = CompanionRelocation.FindMoved(Paired, new[]
        {
            new DiscoveredCompanion("192.168.0.50", 47800, "aaaaaa"),
            new DiscoveredCompanion("192.168.0.191", 47800, Short),
        });
        Assert.NotNull(moved);
        Assert.Equal("192.168.0.191", moved!.Host);

        var updated = CompanionRelocation.MovedTo(Paired, moved);
        Assert.Equal(("192.168.0.191", 47800), (updated.Host, updated.Port));
        Assert.Equal((Paired.Fingerprint, Paired.CompanionId, Paired.Name), (updated.Fingerprint, updated.CompanionId, updated.Name));
    }

    [Fact]
    public void NewPort_CountsAsMoved() =>
        Assert.NotNull(CompanionRelocation.FindMoved(Paired, new[] { new DiscoveredCompanion("192.168.0.199", 47900, Short) }));

    [Fact]
    public void SameAddress_IsNotAMove() =>
        Assert.Null(CompanionRelocation.FindMoved(Paired, new[] { new DiscoveredCompanion("192.168.0.199", 47800, Short) }));

    [Fact]
    public void OtherCompanionsOnly_AreIgnored() =>
        Assert.Null(CompanionRelocation.FindMoved(Paired, new[] { new DiscoveredCompanion("192.168.0.191", 47800, "bbbbbb") }));

    [Fact]
    public void AmbiguousShortId_PicksNothing() =>
        Assert.Null(CompanionRelocation.FindMoved(Paired, new[]
        {
            new DiscoveredCompanion("192.168.0.191", 47800, Short),
            new DiscoveredCompanion("192.168.0.192", 47800, Short),
        }));

    [Fact]
    public void NoAnswers_PicksNothing() =>
        Assert.Null(CompanionRelocation.FindMoved(Paired, Array.Empty<DiscoveredCompanion>()));
}
