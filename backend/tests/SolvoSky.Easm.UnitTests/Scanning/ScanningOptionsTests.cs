using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.UnitTests.Scanning;

/// <summary>Saved platform settings on top of the server's scanner configuration.</summary>
public sealed class ScanningOptionsTests
{
    private static LiveScanningOptions Live(ScanningOptions server) => new(new Factory(server));

    [Fact]
    public void WithoutSavedSettings_TheServerConfigurationApplies()
    {
        var live = Live(new ScanningOptions { AutoScans = false, MaxParallelScans = 1, AbuseIpDbKey = "test" });

        live.Apply(new Dictionary<string, string>());

        live.Value.AutoScans.ShouldBeFalse();
        live.Value.MaxParallelScans.ShouldBe(1);
        live.Value.AbuseIpDbKey.ShouldBe("test");
    }

    [Fact]
    public void SavedSettings_Win_AndOtherValuesStay()
    {
        var live = Live(new ScanningOptions { AutoScans = false, PortScan = true, MaxSubdomainsPerDomain = 1000 });

        live.Apply(new Dictionary<string, string>
        {
            [ScanSettingKeys.AutoScans] = "true",
            [ScanSettingKeys.PortScan] = "false",
            [ScanSettingKeys.DnsPerSecond] = "80",
        });

        live.Value.AutoScans.ShouldBeTrue();
        live.Value.PortScan.ShouldBeFalse();
        live.Value.DnsQueriesPerSecond.ShouldBe(80);
        live.Value.MaxSubdomainsPerDomain.ShouldBe(1000);
    }

    [Fact]
    public void ARemovedSetting_FallsBackToTheServerConfiguration()
    {
        var live = Live(new ScanningOptions { WafProbe = true });
        live.Apply(new Dictionary<string, string> { [ScanSettingKeys.WafProbe] = "false" });

        live.Apply(new Dictionary<string, string>());

        live.Value.WafProbe.ShouldBeTrue();
    }

    [Fact]
    public void UnreadableOrExtremeValues_NeverSpeedUpTheScanner()
    {
        var live = Live(new ScanningOptions());

        live.Apply(new Dictionary<string, string>
        {
            [ScanSettingKeys.HttpPerSecond] = "fast",
            [ScanSettingKeys.DnsPerSecond] = "100000",
        });

        live.Value.SafeHttpRate.ShouldBe(20);
        live.Value.SafeDnsRate.ShouldBe(200);
    }

    private sealed class Factory(ScanningOptions options) : IOptionsFactory<ScanningOptions>
    {
        public ScanningOptions Create(string name) => options;
    }
}