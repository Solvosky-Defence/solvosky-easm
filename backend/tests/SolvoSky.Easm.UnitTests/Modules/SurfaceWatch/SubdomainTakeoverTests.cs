using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.SubdomainTakeover;

namespace SolvoSky.Easm.UnitTests.Modules.SurfaceWatch;

/// <summary>SurfaceWatch › Subdomain Takeover: provider matching, external CNAMEs and the takeover rules.</summary>
public sealed class SubdomainTakeoverTests
{
    private const string Root = "example.com";

    [Theory]
    [InlineData("shop.azurewebsites.net", "Microsoft Azure")]
    [InlineData("app.eu-west-1.elasticbeanstalk.com", "AWS Elastic Beanstalk")]
    [InlineData("bucket.s3.amazonaws.com", "AWS S3")]
    [InlineData("bucket.s3-website-us-east-1.amazonaws.com", "AWS S3")]
    [InlineData("bucket.s3.eu-west-1.amazonaws.com.", "AWS S3")]
    [InlineData("org.github.io", "GitHub Pages")]
    [InlineData("demo.herokuapp.com", "Heroku")]
    public void Providers_AreFoundByTheirCnameTarget(string target, string provider) =>
        TakeoverProviders.Find([target])!.Value.Provider.Name.ShouldBe(provider);

    [Theory]
    [InlineData("d111.cloudfront.net")]
    [InlineData("evilgithub.io")]
    [InlineData("ec2-1-2-3-4.compute-1.amazonaws.com")]
    [InlineData("www.example.org")]
    public void OtherTargets_AreNoKnownProvider(string target) => TakeoverProviders.Find([target]).HasValue.ShouldBeFalse();

    [Fact]
    public void OnlyTargetsOutsideTheDomain_Count()
    {
        TakeoverRules.ExternalTargets(["www.example.com.", "Shop.AzureWebsites.net."], Root).ShouldBe(["shop.azurewebsites.net"]);
        TakeoverRules.ExternalTargets(["web.example.com", "lb.example.com"], Root).ShouldBeEmpty();
        TakeoverRules.ExternalTargets([], Root).ShouldBeEmpty();
    }

    [Fact]
    public void ParentDomains_GoFromTheRegistrableDomainDown()
    {
        TakeoverRules.ParentDomains("a.b.example.net").ShouldBe(["example.net", "b.example.net"]);
        TakeoverRules.ParentDomains("example.net").ShouldBeEmpty();
    }

    [Fact]
    public void Dangling_AtAzure_IsCriticalTakeover()
    {
        var outcome = Evaluate(["app.azurewebsites.net"], dangling: true);

        outcome.State.ShouldBe(TakeoverRules.Vulnerable);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        outcome.Evidence.Columns["provider"].Text.ShouldBe("Microsoft Azure");
        outcome.Evidence.Columns["cname"].Text.ShouldBe("app.azurewebsites.net");
        outcome.Evidence.Facets!["state"].ShouldBe([TakeoverRules.Vulnerable]);
    }

    [Fact]
    public void Dangling_ToAnUnregisteredDomain_IsCriticalTakeover()
    {
        var outcome = Evaluate(["cdn.old-brand.net"], dangling: true, unregistered: "old-brand.net");

        outcome.State.ShouldBe(TakeoverRules.Vulnerable);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Critical);
        outcome.Rule.Note!.ShouldContain("old-brand.net");
    }

    [Fact]
    public void Dangling_ToAnUnknownService_IsHigh()
    {
        var outcome = Evaluate(["missing.partner.net"], dangling: true);

        outcome.State.ShouldBe(TakeoverRules.DanglingState);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Evidence.Columns["provider"].Text.ShouldBe("partner.net");
    }

    [Fact]
    public void UnclaimedProviderPage_IsATakeover_EdgeCaseProvidersOneLevelLower()
    {
        Evaluate(["org.github.io"], unclaimed: true).Rule.Severity.ShouldBe(FindingSeverity.Critical);
        var heroku = Evaluate(["demo.herokuapp.com"], unclaimed: true);
        heroku.State.ShouldBe(TakeoverRules.Vulnerable);
        heroku.Rule.Severity.ShouldBe(FindingSeverity.High);
    }

    [Fact]
    public void ClaimedTarget_IsSafe_AndNamesTheService()
    {
        var outcome = Evaluate(["d111.cloudfront.net"]);

        outcome.State.ShouldBe(TakeoverRules.Safe);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Columns["provider"].Text.ShouldBe("Amazon CloudFront");
        outcome.Evidence.Columns["subdomain"].Text.ShouldBe("shop.example.com");
    }

    [Fact]
    public void UnclaimedPages_AreMatchedExactly()
    {
        var github = TakeoverProviders.Find(["org.github.io"])!.Value.Provider;
        github.IsUnclaimedPage("<p>There isn't a GitHub Pages site here.</p>").ShouldBeTrue();
        github.IsUnclaimedPage("<h1>Welcome</h1>").ShouldBeFalse();
        github.IsUnclaimedPage(string.Empty).ShouldBeFalse();
    }

    [Theory]
    [InlineData("x.example.co.uk", "example.co.uk")]
    [InlineData("a.b.vendor.io", "vendor.io")]
    [InlineData("ghs.googlehosted.com", "Google")]
    public void ServiceName_IsReadable(string target, string name) => TakeoverRules.ServiceName(target).ShouldBe(name);

    [Fact]
    public void Takeover_and_waflyzer_are_surfacewatch_sub_modules()
    {
        var subModules = ScanModules.SubModulesOf(ScanModules.SurfaceWatch);
        subModules.ShouldContain(ScanModules.SubdomainTakeover);
        subModules.ShouldContain(ScanModules.Waflyzer);
        subModules[^1].ShouldBe(ScanModules.AdminPortal); // Admin Exposure moved here from VulnIntel and runs last
        ScanModules.ReferencePrefix(ScanModules.SubdomainTakeover).ShouldBe("SI-DD");
        ScanModules.ReferencePrefix(ScanModules.Waflyzer).ShouldBe("SI-WS");
    }

    private static TakeoverOutcome Evaluate(string[] chain, bool dangling = false, string? unregistered = null, bool unclaimed = false) =>
        TakeoverRules.Evaluate(new TakeoverObservation("shop.example.com", chain, dangling, unregistered, unclaimed), Root);
}