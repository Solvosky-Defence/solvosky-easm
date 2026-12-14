using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.UnitTests.Scanning;

/// <summary>Address checks use every public address the Subdomain Mapper proved, and never a private one.</summary>
public sealed class HostScopeTests
{
    [Fact]
    public void KnownPublic_KeepsEveryPublicAddress_AndDropsPrivateOrBrokenOnes()
    {
        var host = Asset.Discover(Guid.NewGuid(), AssetKind.Subdomain, "vpn.example.com", "example.com", null, baseline: true, DateTimeOffset.UnixEpoch);
        host.ObserveAddresses(["8.8.8.8", "10.0.0.5", "1.1.1.1", "not an ip", "192.168.1.1", "2606:4700:4700::1111", "::1"], DateTimeOffset.UnixEpoch);

        HostScope.KnownPublic(host).Select(a => a.ToString()).Order(StringComparer.Ordinal)
            .ShouldBe(["1.1.1.1", "2606:4700:4700::1111", "8.8.8.8"]);
    }
}