using SolvoSky.Easm.Api.Configuration;

namespace SolvoSky.Easm.IntegrationTests;

/// <summary>Trusted proxy settings: only private networks may be trusted as a whole (hosting platforms like Render).</summary>
public sealed class ForwardedHeadersSettingsTests
{
    [Theory]
    [InlineData("10.0.0.0/8", true)]
    [InlineData("10.20.0.0/16", true)]
    [InlineData("172.16.0.0/12", true)]
    [InlineData("192.168.1.0/24", true)]
    [InlineData("fd00::/8", true)]
    [InlineData("0.0.0.0/0", false)] // everything – anyone could forge their address
    [InlineData("8.0.0.0/7", false)] // public
    [InlineData("10.0.0.0/7", false)] // wider than the private range
    [InlineData("not-a-network", false)]
    public void KnownNetworks_AcceptsPrivateRangesOnly(string network, bool valid)
    {
        ForwardedHeadersSettings.IsPrivateNetwork(network).ShouldBe(valid);
        ForwardedHeadersSettings.IsValid(new ForwardedHeadersSettings { KnownNetworks = [network] }).ShouldBe(valid);
    }
}