using System.Net;
using System.Text;
using AirLearning.Capture.Companion.Protocol;

namespace AirLearning.Capture.Tests;

/// <summary>LAN discovery messages: well-formed replies parse; anything else is ignored (untrusted UDP input).</summary>
public class CompanionDiscoveryTests
{
    private static readonly IPAddress From = IPAddress.Parse("192.168.0.199");

    [Fact]
    public void Reply_RoundTrips_WithPortAndShortId()
    {
        var reply = CompanionDiscovery.Reply(47800, "3F9A0B7C11223344556677889900AABB");
        var c = CompanionDiscovery.ParseReply(reply, From);
        Assert.NotNull(c);
        Assert.Equal("192.168.0.199", c!.Host);
        Assert.Equal(47800, c.Port);
        Assert.Equal("3f9a0b", c.ShortId);
    }

    [Fact]
    public void Query_IsRecognised_OnlyExactly()
    {
        Assert.True(CompanionDiscovery.IsQuery(CompanionDiscovery.QueryBytes));
        Assert.False(CompanionDiscovery.IsQuery(Encoding.ASCII.GetBytes("PXR-DISCOVER 2")));
        Assert.False(CompanionDiscovery.IsQuery(Encoding.ASCII.GetBytes("PXR-DISCOVER 1 extra")));
    }

    [Theory]
    [InlineData("PXR-COMPANION 1 0 abcdef")]
    [InlineData("PXR-COMPANION 1 70000 abcdef")]
    [InlineData("PXR-COMPANION 1 -5 abcdef")]
    [InlineData("PXR-COMPANION 1 47800 not-hex!")]
    [InlineData("PXR-COMPANION 1 47800")]
    [InlineData("PXR-COMPANION 2 47800 abcdef")]
    [InlineData("hello")]
    public void MalformedReplies_AreIgnored(string text) =>
        Assert.Null(CompanionDiscovery.ParseReply(Encoding.ASCII.GetBytes(text), From));

    [Fact]
    public void OversizedReply_IsIgnored() =>
        Assert.Null(CompanionDiscovery.ParseReply(Encoding.ASCII.GetBytes("PXR-COMPANION 1 47800 " + new string('a', 200)), From));
}
