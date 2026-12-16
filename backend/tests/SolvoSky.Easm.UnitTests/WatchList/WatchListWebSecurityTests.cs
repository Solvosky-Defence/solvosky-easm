using SolvoSky.Easm.Application.WatchList.Profile;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.UnitTests.WatchList;

public sealed class WatchListWebSecurityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 5, 0, 0, TimeSpan.Zero);

    private static WatchListHostDto Host(int? http = 200, int? https = 200, DateTimeOffset? expires = null, DateTimeOffset? probed = null) =>
        new(AssetState.Active, ["9.9.9.9"], [], false, http, https, true, "Bank", "nginx", "Let's Encrypt", expires ?? Now.AddDays(71), probed ?? Now);

    private static WatchListWebCheckRow Row(string check, string json, string site = "bank.in") =>
        new(check, site, FindingSeverity.Low, json);

    [Fact]
    public void Build_ReadsTheSitesCertificateFirewallAndHeaders()
    {
        var rows = new[]
        {
            Row("certpulse", """{"facets":{"certState":["Valid"],"sslState":["Protected"],"issuer":["R11"]}}"""),
            Row("waflyzer", """{"facets":{"waf":["Detected"],"vendor":["Cloudflare"],"blocking":["Blocking"]}}"""),
            Row("header-health", """{"grade":"B","checks":[{"name":"Content-Security-Policy"}],"facets":{"check":["Missing"]}}"""),
            Row("header-health", """{"grade":"B","checks":[{"name":"Referrer-Policy"}],"facets":{"check":["Weak"]}}"""),
            Row("waflyzer", """{"facets":{"waf":["Not detected"]}}""", site: "shop.bank.in"), // another host: not the site
        };

        var web = WatchListWebSecurity.Build("bank.in", Host(), rows, Now);

        web.Certificate.ShouldBe(new WebCertificateDto("Valid", "Let's Encrypt", Now.AddDays(71), 71, "Protected"));
        web.Firewall.ShouldBe(new WebFirewallDto("Detected", "Cloudflare", "Blocking"));
        web.Headers.Grade.ShouldBe("B");
        web.Headers.Missing.ShouldBe(new[] { "Content-Security-Policy" });
        web.Headers.Weak.ShouldBe(new[] { "Referrer-Policy" });
        web.Https.ShouldBe(new WebHttpsDto("Enabled", 200, true));
        web.Availability.State.ShouldBe("Reachable");
    }

    [Fact]
    public void Build_CountsAdminPagesOnEveryHost_AndThoseOpenWithoutLogin()
    {
        var rows = new[]
        {
            Row("admin-portal", """{"facets":{"portal":["phpMyAdmin"],"access":["Open without login"]}}""", "db.bank.in"),
            Row("admin-portal", """{"facets":{"portal":["Jenkins"],"access":["Login page exposed"]}}""", "ci.bank.in"),
        };

        var admin = WatchListWebSecurity.Build("bank.in", Host(), rows, Now).Admin;

        admin.Total.ShouldBe(2);
        admin.Open.ShouldBe(1);
        admin.Portals.ShouldBe(new[] { "Jenkins", "phpMyAdmin" });
    }

    [Fact]
    public void Build_WorksOutCertificateExpiryFromTheProbe_WhenTheCheckHasNotRun()
    {
        WatchListWebSecurity.Build("bank.in", Host(expires: Now.AddDays(10)), [], Now).Certificate.State.ShouldBe("Expiring");
        WatchListWebSecurity.Build("bank.in", Host(expires: Now.AddDays(-1)), [], Now).Certificate.State.ShouldBe("Expired");
    }

    [Fact]
    public void Build_SaysNotCheckedOrUnreachable_InsteadOfGuessing()
    {
        var nothing = WatchListWebSecurity.Build("bank.in", null, [], Now);
        nothing.Certificate.State.ShouldBe(WatchListWebSecurity.NotChecked);
        nothing.Firewall.State.ShouldBe(WatchListWebSecurity.NotChecked);
        nothing.Headers.Checked.ShouldBeFalse();
        nothing.Https.State.ShouldBe(WatchListWebSecurity.NotChecked);
        nothing.Availability.State.ShouldBe(WatchListWebSecurity.NotChecked);
        nothing.Admin.Total.ShouldBe(0);

        var down = WatchListWebSecurity.Build("bank.in", Host(http: null, https: null), [], Now);
        down.Availability.State.ShouldBe("Unreachable");
        down.Https.State.ShouldBe("Not available");
        WatchListWebSecurity.Build("bank.in", Host(https: 503), [], Now).Availability.State.ShouldBe("Server error");
    }

    [Fact]
    public void Evidence_ThatIsMissingOrBroken_IsIgnored()
    {
        WatchListWebSecurity.Facet(null, "waf").ShouldBeNull();
        WatchListWebSecurity.Facet("{broken", "waf").ShouldBeNull();
        WatchListWebSecurity.Facet("""{"facets":{"waf":[]}}""", "waf").ShouldBeNull();
        WatchListWebSecurity.CardName("""{"checks":"nope"}""").ShouldBeNull();
        var row = new WatchListWebCheckRow("waflyzer", "bank.in", FindingSeverity.Low, "[1,2]");
        WatchListWebSecurity.Build("bank.in", null, [row], Now).Firewall.State.ShouldBe(WatchListWebSecurity.NotChecked);
    }
}