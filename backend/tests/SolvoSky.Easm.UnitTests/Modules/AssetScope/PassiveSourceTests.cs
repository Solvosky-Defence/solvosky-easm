using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;

namespace SolvoSky.Easm.UnitTests.Modules.AssetScope;

/// <summary>The one parser behind HackerTarget, AlienVault, Anubis, Wayback and urlscan: host names inside the domain only.</summary>
public sealed class PassiveSourceTests
{
    [Fact]
    public void ExtractNames_ReadsCsvJsonAndUrls()
    {
        const string body = """
            mail.example.com,203.0.113.5
            {"passive_dns":[{"hostname":"VPN.Example.com","address":"203.0.113.6"}]}
            ["api.example.com","*.dev.example.com"]
            http://www.example.com:80/about?x=1
            https://shop.example.com/cart
            """;

        TextSubdomainSource.ExtractNames(body, "example.com", 100)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ShouldBe(["api.example.com", "dev.example.com", "mail.example.com", "shop.example.com", "vpn.example.com", "www.example.com"]);
    }

    [Theory]
    [InlineData("evil-example.com")]
    [InlineData("www.notexample.com")]
    [InlineData("www.example.community")]
    [InlineData("example.com.attacker.net")]
    public void ExtractNames_IgnoresLookAlikes(string text) =>
        TextSubdomainSource.ExtractNames(text, "example.com", 100).Where(n => n != "example.com").ShouldBeEmpty();

    [Fact]
    public void ExtractNames_StopsAtTheCap()
    {
        var body = string.Join('\n', Enumerable.Range(1, 50).Select(i => $"h{i}.example.com"));
        TextSubdomainSource.ExtractNames(body, "example.com", 10).Count.ShouldBe(10);
    }

    [Fact]
    public void CommonHostNames_AreValidAndUnique()
    {
        CommonHostNames.Labels.Distinct(StringComparer.Ordinal).Count().ShouldBe(CommonHostNames.Labels.Count);
        foreach (var label in CommonHostNames.Labels)
        {
            CandidateNames.TryNormalize(label + ".example.com", "example.com", out _).ShouldBeTrue(label);
        }
    }
}
