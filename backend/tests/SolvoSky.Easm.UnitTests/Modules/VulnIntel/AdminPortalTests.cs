using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AdminPortal;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.UnitTests.Modules.VulnIntel;

/// <summary>VulnIntel › Admin Portal: recognising admin pages safely (no false alarms on soft-404 sites) and the severity.</summary>
public sealed class AdminPortalTests
{
    private static readonly PageResult NotFound = Page(404, "<title>Not found</title>");

    [Fact]
    public void AdminPortal_IsASurfaceIntelligenceSubModule()
    {
        ScanModules.SubModulesOf(ScanModules.SurfaceWatch).ShouldContain(ScanModules.AdminPortal);
        ScanModules.SubModulesOf(ScanModules.VulnIntel).ShouldNotContain(ScanModules.AdminPortal);
        ScanModules.ReferencePrefix(ScanModules.AdminPortal).ShouldBe("SI-AE");
        AdminPortals.Paths.ShouldContain("/phpmyadmin/");
        AdminPortals.Paths.Distinct().Count().ShouldBe(AdminPortals.Paths.Count);
        AdminPortals.All.ShouldAllBe(c => c.Path.StartsWith('/'));
    }

    [Fact]
    public void LoginPages_AreRecognisedByTheirToolAndAPasswordField()
    {
        var pages = Pages(("/phpmyadmin/", Page(200, "<title>phpMyAdmin</title><input type=\"password\" name=\"pma_password\">")));

        var hit = AdminPortals.Find("www.example.com", pages, NotFound).ShouldHaveSingleItem();
        hit.Check.Product.ShouldBe("phpMyAdmin");
        hit.Access.ShouldBe(PortalAccess.LoginPage);

        var outcome = AdminPortalRules.Evaluate("www.example.com", hit);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Key.ShouldBe("phpmyadmin:/phpmyadmin/");
        outcome.Evidence.Columns["path"].Text.ShouldBe("/phpmyadmin/");
        outcome.Evidence.Columns["access"].Text.ShouldBe(AdminPortalRules.LoginAccess);
    }

    [Fact]
    public void ATool_WithoutLogin_IsCritical()
    {
        var pages = Pages(("/manager/html", Page(200, "<title>/manager</title><h1>Tomcat Web Application Manager</h1>")));

        var hit = AdminPortals.Find("app.example.com", pages, NotFound).ShouldHaveSingleItem();
        hit.Access.ShouldBe(PortalAccess.Open);
        AdminPortalRules.Evaluate("app.example.com", hit).Rule.Severity.ShouldBe(FindingSeverity.Critical);
    }

    [Fact]
    public void SitesThatAnswerEveryAddressAlike_GiveNoFalseAlarm()
    {
        // The unknown address gets the same login page: nothing can be told from these answers.
        const string html = "<title>Sign in</title><form><input type=\"password\"></form> wp-login.php phpmyadmin";
        var soft = Page(200, html);
        var pages = Pages(("/phpmyadmin/", Page(200, html)), ("/wp-login.php", Page(200, html)), ("/admin/", Page(200, html)));

        AdminPortals.Find("www.example.com", pages, soft).ShouldBeEmpty();
    }

    [Fact]
    public void BlockedOrMissingPages_AreNotFindings()
    {
        var pages = Pages(("/phpmyadmin/", Page(403, "Forbidden")), ("/adminer.php", Page(404, "Not found")), ("/admin/", Page(500, "Error")));

        AdminPortals.Find("www.example.com", pages, NotFound).ShouldBeEmpty();
    }

    [Fact]
    public void Redirects_AndPasswordPrompts_AreRead()
    {
        var pages = Pages(
            ("/wp-admin/", Page(302, string.Empty, ("location", "https://blog.example.com/wp-login.php?redirect_to=x"))),
            ("/admin/", Page(401, string.Empty, ("www-authenticate", "Basic realm=\"Restricted\""))));

        var hits = AdminPortals.Find("blog.example.com", pages, NotFound);
        hits.Select(h => (h.Check.Code, h.Access)).ShouldBe([("wordpress", PortalAccess.LoginPage), ("admin-login", PortalAccess.PasswordPrompt)], ignoreOrder: true);
        hits.Select(h => AdminPortalRules.Evaluate("blog.example.com", h).Rule.Severity).ShouldAllBe(s => s == FindingSeverity.Medium);
    }

    [Fact]
    public void ALogin_OverPlainHttp_IsAtLeastHigh()
    {
        var page = Page(200, "<title>Joomla</title><input type=\"password\">") with { Url = new Uri("http://www.example.com/administrator/") };
        var hit = AdminPortals.Find("www.example.com", Pages(("/administrator/", page)), NotFound).ShouldHaveSingleItem();

        hit.Check.Code.ShouldBe("joomla"); // the specific tool wins over the generic admin login
        var outcome = AdminPortalRules.Evaluate("www.example.com", hit);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Rule.Note!.ShouldContain("plain HTTP");
    }

    [Fact]
    public void TheHomePageLogin_CountsOnlyOnAdminHosts()
    {
        var pages = Pages(("/", Page(200, "<title>Welcome</title><input type=\"password\">")));

        AdminPortals.Find("netbanking.example.com", pages, NotFound).ShouldBeEmpty(); // a customer login is not an admin portal
        AdminPortals.Find("admin.example.com", pages, NotFound).ShouldHaveSingleItem().Check.Code.ShouldBe("admin-login");
        AdminPortals.IsAdminHost("cpanel.example.com").ShouldBeTrue();
        AdminPortals.IsAdminHost("www.example.com").ShouldBeFalse();
    }

    [Fact]
    public void ACpanelRedirect_PointsToTheRealLogin_OnlyOnTheSameHost()
    {
        var pages = Pages(("/cpanel", Page(301, string.Empty, ("location", "https://www.example.com:2083/"))));
        var hit = AdminPortals.Find("www.example.com", pages, NotFound).ShouldHaveSingleItem();

        var target = AdminPortals.PanelTarget("www.example.com", hit).ShouldNotBeNull();
        target.Port.ShouldBe(2083);
        target.PathAndQuery.ShouldBe("/");

        // Another server, or a port that is not a panel port, is never opened.
        var other = Pages(("/cpanel", Page(301, string.Empty, ("location", "https://server9.hosting.example:2083/"))));
        AdminPortals.PanelTarget("www.example.com", AdminPortals.Find("www.example.com", other, NotFound).Single()).ShouldBeNull();
        var badPort = Pages(("/cpanel", Page(301, string.Empty, ("location", "https://www.example.com:22/?x=:2083"))));
        AdminPortals.PanelTarget("www.example.com", AdminPortals.Find("www.example.com", badPort, NotFound).Single()).ShouldBeNull();
    }

    [Fact]
    public void AConfirmedPanel_ShowsTheRealLoginAddress_AndTheCertificateProblem()
    {
        var pages = Pages(("/cpanel", Page(301, string.Empty, ("location", "https://www.example.com:2083/"))));
        var hit = AdminPortals.Find("www.example.com", pages, NotFound).Single();
        var login = Page(200, "<title>cPanel Login</title><input type=\"password\" name=\"pass\">") with { Url = new Uri("https://www.example.com:2083/"), CertificateProblem = "issued for another name" };
        AdminPortals.IsPanelLogin(hit.Check, login).ShouldBeTrue();

        var outcome = AdminPortalRules.Evaluate("www.example.com", hit with { LoginUrl = login.Url, Panel = PanelState.Confirmed, PanelPage = login });
        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Key.ShouldBe("cpanel:/cpanel");
        outcome.Evidence.Columns["path"].Text.ShouldBe("/cpanel → :2083");
        var lines = outcome.Evidence.Checks.Single().Lines;
        lines.ShouldContain("Login address: https://www.example.com:2083/");
        lines.ShouldContain("Certificate: issued for another name");
    }

    [Fact]
    public void ARedirect_ToAClosedLoginPort_IsOnlyLow()
    {
        var pages = Pages(("/whm", Page(301, string.Empty, ("location", "https://www.example.com:2087/"))));
        var hit = AdminPortals.Find("www.example.com", pages, NotFound).Single();

        var outcome = AdminPortalRules.Evaluate("www.example.com", hit with { LoginUrl = new Uri("https://www.example.com:2087/"), Panel = PanelState.NoAnswer, PanelPage = PageResult.Failed("timeout") });
        outcome.Rule.Severity.ShouldBe(FindingSeverity.Low);
        outcome.Evidence.Columns["access"].Text.ShouldBe(AdminPortalRules.RedirectOnly);
    }

    [Fact]
    public void PanelPorts_NeedTheToolsNameAndAPasswordField()
    {
        var cpanel = AdminPortals.PanelChecks.Single(c => c.Port == 2083);
        cpanel.Key.ShouldBe("cpanel::2083/");

        AdminPortals.MatchPanel(cpanel, Page(200, "<title>Welcome</title><input type=\"password\">")).ShouldBeNull();
        AdminPortals.MatchPanel(cpanel, Page(200, "<title>cPanel</title> no form")).ShouldBeNull();
        AdminPortals.MatchPanel(cpanel, Page(404, "cpanel <input type=\"password\">")).ShouldBeNull();

        var page = Page(200, "<title>cPanel Login</title><input type=\"password\">") with { Url = new Uri("https://www.example.com:2083/") };
        var hit = AdminPortals.MatchPanel(cpanel, page).ShouldNotBeNull();
        var outcome = AdminPortalRules.Evaluate("www.example.com", hit);
        outcome.Rule.Severity.ShouldBe(FindingSeverity.High);
        outcome.Evidence.Columns["path"].Text.ShouldBe(":2083/");
        outcome.Title.ShouldBe("cPanel on www.example.com:2083/");
        SafeHttpProbe.PanelPorts.ShouldNotContain(22);
        AdminPortals.PanelChecks.ShouldAllBe(c => SafeHttpProbe.PanelPorts.Contains(c.Port!.Value));
    }

    [Fact]
    public void ARedirect_ToTheLoginOnTheSameSite_IsFollowed()
    {
        var pages = Pages(("/admin/", Page(302, string.Empty, ("location", "/admin/login.php"))));
        AdminPortals.SameHostRedirect("www.example.com", pages["/admin/"], NotFound).ShouldBe("/admin/login.php");

        var login = Page(200, "<title>Control panel</title><input type=\"password\">") with { Url = new Uri("https://www.example.com/admin/login.php") };
        var hit = AdminPortals.Find("www.example.com", pages, NotFound, new Dictionary<string, PageResult> { ["/admin/"] = login }).ShouldHaveSingleItem();
        hit.Check.Code.ShouldBe("admin-login");
        hit.LoginUrl.ShouldBe(login.Url);
        hit.Proof.ShouldStartWith("HTTP 302 → /admin/login.php");
    }

    [Fact]
    public void Redirects_ThatEveryAddressGets_OrThatLeaveTheAdminArea_AreNotFindings()
    {
        // The unknown address is sent to the same login: nothing can be told.
        var missing = Page(302, string.Empty, ("location", "/login")) with { Url = new Uri("https://www.example.com" + AdminPortals.MissingPath) };
        var pages = Pages(("/admin/", Page(302, string.Empty, ("location", "/login"))));
        AdminPortals.SameHostRedirect("www.example.com", pages["/admin/"], missing).ShouldBeNull();

        // Another site, or another port, is never followed.
        AdminPortals.SameHostRedirect("www.example.com", Pages(("/admin/", Page(302, string.Empty, ("location", "https://evil.example.net/admin/"))))["/admin/"], NotFound).ShouldBeNull();
        AdminPortals.SameHostRedirect("www.example.com", Pages(("/admin/", Page(302, string.Empty, ("location", "https://www.example.com:8080/admin/"))))["/admin/"], NotFound).ShouldBeNull();

        // /admin/ → a customer login outside /admin is not an admin portal.
        var customer = Page(200, "<title>Sign in</title><input type=\"password\">") with { Url = new Uri("https://www.example.com/customer/login") };
        AdminPortals.Find("www.example.com", pages, NotFound, new Dictionary<string, PageResult> { ["/admin/"] = customer }).ShouldBeEmpty();
    }

    private static Dictionary<string, PageResult> Pages(params (string Path, PageResult Page)[] pages) =>
        pages.ToDictionary(p => p.Path, p => p.Page with { Url = p.Page.Url ?? new Uri($"https://www.example.com{p.Path}") }, StringComparer.Ordinal);

    private static PageResult Page(int status, string html, params (string Name, string Value)[] headers) =>
        new(null, status, headers.ToDictionary(h => h.Name, h => h.Value, StringComparer.Ordinal), [], html, null, null, null);
}