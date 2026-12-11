using System.Text.RegularExpressions;

using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AdminPortal;

/// <summary>What kind of tool a portal belongs to; it sets the severity.</summary>
internal enum PortalCategory
{
    /// <summary>Database administration (phpMyAdmin, Adminer).</summary>
    Database,

    /// <summary>Hosting and server control panels (cPanel, WHM, Plesk, Tomcat Manager).</summary>
    ServerPanel,

    /// <summary>Build, monitoring and logging tools (Jenkins, Grafana, Kibana).</summary>
    DevOps,

    /// <summary>Management endpoints that need no login page at all (Spring Boot Actuator, Apache server-status).</summary>
    ManagementEndpoint,

    /// <summary>Website administration (WordPress, Joomla, Drupal, a generic /admin login).</summary>
    WebsiteAdmin,

    /// <summary>Remote-access and mail sign-in pages that are meant to be reachable (VPN gateways, Outlook on the web).</summary>
    RemoteAccess,
}

/// <summary>How the portal answered.</summary>
internal enum PortalAccess
{
    /// <summary>The tool itself answered – no login was asked for.</summary>
    Open,

    /// <summary>A login page of the tool.</summary>
    LoginPage,

    /// <summary>A browser password prompt (HTTP 401 with WWW-Authenticate).</summary>
    PasswordPrompt,
}

/// <summary>Whether the real login page behind a redirect (/cpanel → :2083) was opened and is the tool.</summary>
internal enum PanelState
{
    /// <summary>No redirect to a panel port of the same host (or not a redirect at all).</summary>
    NotChecked,

    /// <summary>The login page on the panel port answered and is the tool.</summary>
    Confirmed,

    /// <summary>The panel port did not answer the scanner: only the redirect is reachable.</summary>
    NoAnswer,

    /// <summary>The panel port answered, but not with the tool's login page.</summary>
    NotTheTool,
}

/// <summary>
/// A portal found on one host: which check matched and what proves it. <paramref name="LoginUrl"/>: the real login
/// address (a redirect's target, or the panel page itself); <paramref name="PanelPage"/>: the answer of that address
/// when the scanner opened it.
/// </summary>
internal sealed record PortalHit(
    PortalCheck Check,
    PortalAccess Access,
    string Proof,
    PageResult Page,
    Uri? LoginUrl = null,
    PanelState Panel = PanelState.NotChecked,
    PageResult? PanelPage = null);

/// <summary>
/// One known admin address and how to recognise its tool. Matching is by our own markers only: a marker must be in the
/// page and NOT in the answer to an address that cannot exist (soft-404 sites answer every address the same way).
/// </summary>
/// <param name="Code">Stable short name of the tool, part of the finding key.</param>
/// <param name="Marker">Text in the page (case-insensitive) that names the tool; null for the generic admin login.</param>
/// <param name="OpenMarker">Text that only the working tool shows (after a login), so its presence without a password field means "open".</param>
/// <param name="RedirectMarker">A redirect to this place (same or other port) proves the tool (wp-admin → wp-login.php, /cpanel → :2083).</param>
/// <param name="Realm">The password prompt's realm that names the tool; a generic check accepts any prompt.</param>
/// <param name="NeedsPassword">The login page must contain a password field (false for script-drawn pages such as Grafana).</param>
/// <param name="AdminHostsOnly">Only on hosts whose name says admin (admin., panel., manage. …), e.g. a login on the home page.</param>
/// <param name="Port">A panel on its own port (<see cref="SafeHttpProbe.PanelPorts"/>, e.g. cPanel on 2083); null for 80/443.</param>
internal sealed record PortalCheck(
    string Path,
    string Code,
    string Product,
    PortalCategory Category,
    Regex? Marker,
    Regex? OpenMarker = null,
    Regex? RedirectMarker = null,
    Regex? Realm = null,
    bool NeedsPassword = true,
    bool AdminHostsOnly = false,
    int? Port = null)
{
    /// <summary>The finding key: tool and address ("phpmyadmin:/phpmyadmin/", "cpanel::2083/").</summary>
    public string Key => $"{Code}:{Where}";

    /// <summary>The address as shown: the path, with the port first for a panel on its own port (":2083/").</summary>
    public string Where => Port is { } port ? $":{port.ToString(System.Globalization.CultureInfo.InvariantCulture)}{Path}" : Path;
}

/// <summary>
/// The admin addresses the Admin Portal check asks for on each live web site (read-only GET requests, no login is ever
/// tried), and the rules that decide whether an answer is really that tool.
/// </summary>
internal static partial class AdminPortals
{
    /// <summary>An address no site has: its answer shows how the site treats unknown addresses.</summary>
    public const string MissingPath = "/solvosky-admin-check-not-a-page";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static Regex R(string pattern) => new(pattern, Options, TimeSpan.FromMilliseconds(200));

    /// <summary>Host labels that mean "an admin host" (admin.example.com, panel.example.com …).</summary>
    private static readonly HashSet<string> AdminLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "admin", "administrator", "adm", "panel", "cpanel", "whm", "plesk", "webmin", "manage", "manager", "management",
        "console", "dashboard", "backoffice", "backend", "cms", "control", "controlpanel", "pma", "phpmyadmin", "jenkins",
        "grafana", "kibana", "portal-admin", "siteadmin", "wp-admin",
    };

    public static readonly IReadOnlyList<PortalCheck> All =
    [
        // ── Database tools ──
        new("/phpmyadmin/", "phpmyadmin", "phpMyAdmin", PortalCategory.Database, R("phpmyadmin"), OpenMarker: R("pma_navigation|id=\"pma_navigation")),
        new("/pma/", "phpmyadmin", "phpMyAdmin", PortalCategory.Database, R("phpmyadmin"), OpenMarker: R("pma_navigation|id=\"pma_navigation")),
        new("/adminer.php", "adminer", "Adminer", PortalCategory.Database, R("adminer")),

        // ── Server and hosting panels ──
        new("/manager/html", "tomcat-manager", "Tomcat Manager", PortalCategory.ServerPanel, R("tomcat"), OpenMarker: R("Tomcat Web Application Manager"), Realm: R("tomcat")),
        new("/cpanel", "cpanel", "cPanel", PortalCategory.ServerPanel, R("cpanel"), RedirectMarker: R(":208[23]\\b")),
        new("/whm", "whm", "WHM", PortalCategory.ServerPanel, R("whm|webhost manager"), RedirectMarker: R(":208[67]\\b")),
        new("/login_up.php", "plesk", "Plesk", PortalCategory.ServerPanel, R("plesk")),
        new("/console/login/LoginForm.jsp", "weblogic", "Oracle WebLogic console", PortalCategory.ServerPanel, R("weblogic")),
        new("/webmail", "cpanel-webmail", "cPanel Webmail", PortalCategory.RemoteAccess, R("webmail|roundcube|cpanel"), RedirectMarker: R(":209[56]\\b")),

        // ── Build, monitoring and logging tools ──
        new("/login", "jenkins", "Jenkins", PortalCategory.DevOps, R("jenkins"), OpenMarker: R("Manage Jenkins")),
        new("/jenkins/login", "jenkins", "Jenkins", PortalCategory.DevOps, R("jenkins"), OpenMarker: R("Manage Jenkins")),
        new("/", "jenkins", "Jenkins", PortalCategory.DevOps, R("jenkins"), OpenMarker: R("Manage Jenkins")),
        new("/login", "grafana", "Grafana", PortalCategory.DevOps, R("<title>\\s*Grafana|grafana-app|window\\.grafanaBootData"), NeedsPassword: false),
        new("/", "grafana", "Grafana", PortalCategory.DevOps, R("<title>\\s*Grafana|grafana-app|window\\.grafanaBootData"), NeedsPassword: false),
        new("/login", "kibana", "Kibana", PortalCategory.DevOps, R("<title>\\s*(Elastic|Kibana)|kbn-injected-metadata|kbn-name"), NeedsPassword: false),
        new("/", "kibana", "Kibana", PortalCategory.DevOps, R("<title>\\s*(Elastic|Kibana)|kbn-injected-metadata|kbn-name"), NeedsPassword: false),
        new("/zabbix/", "zabbix", "Zabbix", PortalCategory.DevOps, R("zabbix")),
        new("/solr/", "solr", "Apache Solr admin", PortalCategory.DevOps, R("solr admin|solr\\.css|SolrCore"), OpenMarker: R("<title>\\s*Solr Admin"), NeedsPassword: false),

        // ── Management endpoints (they answer without a login page) ──
        new("/actuator", "spring-actuator", "Spring Boot Actuator", PortalCategory.ManagementEndpoint, null, OpenMarker: R("\"_links\"\\s*:\\s*\\{[^}]*\"self\"[^}]*actuator")),
        new("/server-status", "apache-status", "Apache server-status", PortalCategory.ManagementEndpoint, null, OpenMarker: R("Apache Server Status for")),

        // ── Website administration ──
        new("/wp-login.php", "wordpress", "WordPress admin", PortalCategory.WebsiteAdmin, R("wp-login\\.php|id=\"user_login\"|wp-submit")),
        new("/wp-admin/", "wordpress", "WordPress admin", PortalCategory.WebsiteAdmin, R("wp-login\\.php|id=\"user_login\""), RedirectMarker: R("wp-login\\.php")),
        new("/administrator/", "joomla", "Joomla administrator", PortalCategory.WebsiteAdmin, R("joomla")),
        new("/user/login", "drupal", "Drupal login", PortalCategory.WebsiteAdmin, R("drupal")),
        new("/umbraco/", "umbraco", "Umbraco back office", PortalCategory.WebsiteAdmin, R("umbraco"), NeedsPassword: false),
        new("/admin/", "magento", "Magento admin", PortalCategory.WebsiteAdmin, R("magento|mage/adminhtml")),
        new("/admin.php", "admin-login", "Admin login", PortalCategory.WebsiteAdmin, null, Realm: R(".")),
        new("/admin/", "admin-login", "Admin login", PortalCategory.WebsiteAdmin, null, Realm: R(".")),
        new("/admin/login", "admin-login", "Admin login", PortalCategory.WebsiteAdmin, null, Realm: R(".")),
        new("/administrator/", "admin-login", "Admin login", PortalCategory.WebsiteAdmin, null, Realm: R(".")),
        new("/", "admin-login", "Admin login", PortalCategory.WebsiteAdmin, null, Realm: R("."), AdminHostsOnly: true),

        // ── Remote access and mail sign-in pages ──
        new("/remote/login", "fortinet-vpn", "FortiGate SSL VPN", PortalCategory.RemoteAccess, R("fortinet|fortigate|ftnt-fortinet")),
        new("/vpn/index.html", "citrix-gateway", "Citrix Gateway", PortalCategory.RemoteAccess, R("citrix|netscaler")),
        new("/dana-na/auth/url_default/welcome.cgi", "ivanti-vpn", "Ivanti Connect Secure", PortalCategory.RemoteAccess, R("pulse secure|ivanti|dana-na")),
        new("/global-protect/login.esp", "globalprotect", "Palo Alto GlobalProtect", PortalCategory.RemoteAccess, R("globalprotect|global-protect")),
        new("/owa/auth/logon.aspx", "owa", "Outlook on the web", PortalCategory.RemoteAccess, R("outlook|owa")),
    ];

    /// <summary>
    /// Hosting panels on their own port, asked for once per server address (several sites on one server share them):
    /// the login page at "/" of the port. Only a page with the tool's name AND a password field counts.
    /// </summary>
    public static readonly IReadOnlyList<PortalCheck> PanelChecks =
    [
        new("/", "cpanel", "cPanel", PortalCategory.ServerPanel, R("cpanel"), Port: 2083),
        new("/", "whm", "WHM", PortalCategory.ServerPanel, R("\\bwhm\\b|webhost manager"), Port: 2087),
        new("/", "directadmin", "DirectAdmin", PortalCategory.ServerPanel, R("directadmin"), Port: 2222),
        new("/", "plesk", "Plesk", PortalCategory.ServerPanel, R("plesk"), Port: 8443),
        new("/", "webmin", "Webmin", PortalCategory.ServerPanel, R("webmin|usermin"), Port: 10000),
    ];

    /// <summary>Every address asked for, each once (several tools share one address).</summary>
    public static IReadOnlyList<string> Paths { get; } = All.Select(c => c.Path).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>Every finding key, for loading earlier results and resolving portals that are gone.</summary>
    public static IReadOnlyList<string> Keys { get; } = All.Concat(PanelChecks).Select(c => c.Key).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>
    /// The real login address a redirect points to, when it is a panel port of the SAME host ("/cpanel" →
    /// https://host:2083/): only then may the scanner open it. Null for any other place.
    /// </summary>
    public static (Uri Url, int Port, string PathAndQuery)? PanelTarget(string host, PortalHit hit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(hit);
        if (hit.Page.Status is not (>= 300 and < 400)
            || !hit.Page.Headers.TryGetValue("location", out var location)
            || hit.Page.Url is null
            || !Uri.TryCreate(hit.Page.Url, location, out var target)
            || (target.Scheme != Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(target.UserInfo)
            || !string.Equals(target.IdnHost, host, StringComparison.OrdinalIgnoreCase)
            || !SafeHttpProbe.PanelPorts.Contains(target.Port))
        {
            return null;
        }

        var path = target.PathAndQuery;
        return path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal) && path.Length <= 512
            ? (target, target.Port, path)
            : null;
    }

    /// <summary>The redirect's target as a link, for any target (shown even when the scanner may not open it).</summary>
    public static Uri? RedirectTarget(PortalHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        return hit.Page.Status is >= 300 and < 400
            && hit.Page.Headers.TryGetValue("location", out var location)
            && hit.Page.Url is not null
            && Uri.TryCreate(hit.Page.Url, location, out var target)
            && (target.Scheme == Uri.UriSchemeHttps || target.Scheme == Uri.UriSchemeHttp)
            && string.IsNullOrEmpty(target.UserInfo)
                ? target
                : null;
    }

    /// <summary>
    /// Whether a page on a panel port is the tool's login page: its name in the page and a password field (or the
    /// tool's password prompt). Used for <see cref="PanelChecks"/> and for the target of a redirect.
    /// </summary>
    public static bool IsPanelLogin(PortalCheck check, PageResult page)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(page);
        if (check.Marker is null)
        {
            return false;
        }

        return page.Status switch
        {
            >= 200 and < 300 => check.Marker.IsMatch(page.Html) && HasPassword(page.Html),
            401 => page.Headers.TryGetValue("www-authenticate", out var challenge) && check.Marker.IsMatch(challenge),
            _ => false,
        };
    }

    /// <summary>A panel found on its own port (<see cref="PanelChecks"/>); null when the page is not its login.</summary>
    public static PortalHit? MatchPanel(PortalCheck check, PageResult page)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(page);
        if (!IsPanelLogin(check, page))
        {
            return null;
        }

        var proof = page.Status == 401
            ? $"HTTP 401 · {page.Headers["www-authenticate"]}"
            : TitleOf(page.Html) is { } title ? $"Login page · title \"{title}\"" : "Login page with a password field";
        return new PortalHit(check, page.Status == 401 ? PortalAccess.PasswordPrompt : PortalAccess.LoginPage, proof, page, page.Url, PanelState.Confirmed, page);
    }

    /// <summary>True when the host name's first label says admin ("admin.example.com", "cpanel.example.com").</summary>
    public static bool IsAdminHost(string host)
    {
        var first = host.Split('.', 2)[0];
        return AdminLabels.Contains(first) || first.StartsWith("admin", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The portals found on one host. <paramref name="pages"/> holds the answer to each path; <paramref name="missing"/>
    /// the answer to <see cref="MissingPath"/>. At most one hit per tool (the clearest), a specific tool before the
    /// generic admin login on the same address.
    /// </summary>
    /// <param name="followed">
    /// For an address that redirected on the same site (/admin → /admin/login.php): the page it led to
    /// (<see cref="SameHostRedirect"/>). Checked only when the address itself is not the tool.
    /// </param>
    public static IReadOnlyList<PortalHit> Find(string host, IReadOnlyDictionary<string, PageResult> pages, PageResult missing, IReadOnlyDictionary<string, PageResult>? followed = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(missing);
        var adminHost = IsAdminHost(host);
        var hits = new List<PortalHit>();
        foreach (var check in All)
        {
            if ((check.AdminHostsOnly && !adminHost) || !pages.TryGetValue(check.Path, out var page))
            {
                continue;
            }

            // A specific tool already found on this address wins over the generic admin login.
            if (check.Code == "admin-login" && hits.Any(h => h.Check.Path == check.Path))
            {
                continue;
            }

            var hit = Match(check, page, missing);
            if (hit is null && followed is not null && followed.TryGetValue(check.Path, out var after) && FollowCounts(check, after)
                && Match(check, after, missing) is { } led)
            {
                hit = led with { Proof = $"HTTP {page.Status} → {after.Url?.PathAndQuery} · {led.Proof}", LoginUrl = after.Url };
            }

            if (hit is not null && hits.All(h => h.Check.Code != check.Code))
            {
                hits.Add(hit);
            }
        }

        return hits;
    }

    /// <summary>
    /// Where a same-site redirect leads (path and query), when the scanner should follow it: same host, default port,
    /// http/https, a different address than asked, and NOT where the unknown address is sent too (sites that send every
    /// unknown address to the home page or a login page give no false alarms). Null otherwise.
    /// </summary>
    public static string? SameHostRedirect(string host, PageResult page, PageResult missing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(missing);
        if (page.Status is not (>= 300 and < 400)
            || page.Url is null
            || !page.Headers.TryGetValue("location", out var location)
            || !Uri.TryCreate(page.Url, location, out var target)
            || (target.Scheme != Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttp)
            || !target.IsDefaultPort
            || !string.IsNullOrEmpty(target.UserInfo)
            || !string.Equals(target.IdnHost, host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var path = target.PathAndQuery;
        if (!path.StartsWith('/') || path.StartsWith("//", StringComparison.Ordinal) || path.Length > 512
            || string.Equals(path, page.Url.PathAndQuery, StringComparison.Ordinal))
        {
            return null;
        }

        // The unknown address is sent to the same place: the redirect says nothing about this address.
        if (missing.Status is >= 300 and < 400 && missing.Url is not null
            && missing.Headers.TryGetValue("location", out var missingLocation)
            && Uri.TryCreate(missing.Url, missingLocation, out var missingTarget)
            && string.Equals(missingTarget.AbsolutePath, target.AbsolutePath, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return path;
    }

    /// <summary>
    /// A page reached through a redirect counts for a tool with its own name marker; for the generic admin login only
    /// when it is still an admin address (/admin → /admin/login, never /admin → /customer/login).
    /// </summary>
    private static bool FollowCounts(PortalCheck check, PageResult after) =>
        check.RedirectMarker is null
        && (check.Marker is not null || (after.Url?.AbsolutePath.Contains("admin", StringComparison.OrdinalIgnoreCase) ?? false));

    /// <summary>Whether one answer is the check's tool; null when it is not (or cannot be told from an unknown address).</summary>
    public static PortalHit? Match(PortalCheck check, PageResult page, PageResult missing)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(missing);
        switch (page.Status)
        {
            case >= 200 and < 300:
                return MatchPage(check, page, missing);

            case 401 when page.Headers.TryGetValue("www-authenticate", out var challenge)
                && missing.Status != 401
                && check.Realm is { } realm && realm.IsMatch(challenge):
                return new PortalHit(check, PortalAccess.PasswordPrompt, $"HTTP 401 · {challenge}", page);

            case >= 300 and < 400 when check.RedirectMarker is { } redirect
                && page.Headers.TryGetValue("location", out var location)
                && redirect.IsMatch(location)
                && !(missing.Headers.TryGetValue("location", out var other) && redirect.IsMatch(other)):
                return new PortalHit(check, PortalAccess.LoginPage, $"HTTP {page.Status} → {location}", page);

            default:
                return null;
        }
    }

    private static PortalHit? MatchPage(PortalCheck check, PageResult page, PageResult missing)
    {
        var html = page.Html;
        if (html.Length == 0 || SameAsMissing(page, missing))
        {
            return null;
        }

        var missingHtml = missing.Status is >= 200 and < 300 ? missing.Html : string.Empty;
        var password = HasPassword(html);

        // The working tool, without a login.
        if (check.OpenMarker is { } open && open.Match(html) is { Success: true } openMatch && !open.IsMatch(missingHtml) && !password)
        {
            return new PortalHit(check, PortalAccess.Open, Snippet(html, openMatch.Index, openMatch.Length), page);
        }

        if (check.Marker is null)
        {
            // Generic admin login: a password form on an admin address that the unknown address does not show.
            return check.Code == "admin-login" && password && !HasPassword(missingHtml)
                ? new PortalHit(check, PortalAccess.LoginPage, TitleOf(html) is { } title ? $"Password form · title \"{title}\"" : "Password form", page)
                : null;
        }

        if (check.Marker.Match(html) is not { Success: true } marker || check.Marker.IsMatch(missingHtml))
        {
            return null;
        }

        return password || !check.NeedsPassword
            ? new PortalHit(check, PortalAccess.LoginPage, Snippet(html, marker.Index, marker.Length), page)
            : null;
    }

    /// <summary>The unknown address got the same page: the site answers every address alike, nothing can be told.</summary>
    private static bool SameAsMissing(PageResult page, PageResult missing) =>
        missing.Status is >= 200 and < 300
        && missing.Html.Length > 0
        && (missing.Html == page.Html
            || (TitleOf(missing.Html) is { } title && title == TitleOf(page.Html) && Math.Abs(missing.Html.Length - page.Html.Length) < Math.Max(200, page.Html.Length / 20)));

    public static bool HasPassword(string html) => PasswordField().IsMatch(html);

    public static string? TitleOf(string html)
    {
        var match = Title().Match(html);
        if (!match.Success)
        {
            return null;
        }

        var text = Clean(match.Groups[1].Value);
        return text.Length == 0 ? null : text.Length <= 80 ? text : string.Concat(text.AsSpan(0, 77), "…");
    }

    /// <summary>The text around a match, one line, at most 120 characters (shown as proof).</summary>
    private static string Snippet(string html, int index, int length)
    {
        var start = Math.Max(0, index - 30);
        var end = Math.Min(html.Length, index + length + 30);
        var text = Spaces().Replace(html[start..end], " ").Trim();
        return text.Length <= 120 ? text : string.Concat(text.AsSpan(0, 117), "…");
    }

    private static string Clean(string value) => Spaces().Replace(System.Net.WebUtility.HtmlDecode(value), " ").Trim();

    [GeneratedRegex("<input[^>]+type\\s*=\\s*[\"']?password", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex PasswordField();

    [GeneratedRegex("<title[^>]*>([^<]{0,300})</title>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex Title();

    [GeneratedRegex("\\s+", RegexOptions.CultureInvariant, 200)]
    private static partial Regex Spaces();
}