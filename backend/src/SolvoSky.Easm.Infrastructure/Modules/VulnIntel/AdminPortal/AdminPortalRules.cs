using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AdminPortal;

internal sealed record AdminPortalOutcome(string Key, string Title, RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// Admin Portal rules for one portal found on one web site.
/// <list type="bullet">
/// <item>Critical: a database tool, server panel or build / monitoring tool that answers WITHOUT a login.</item>
/// <item>High: the login page of a database tool, server panel or build / monitoring tool open to the internet; a
/// management endpoint that answers without a login (Spring Boot Actuator); any admin login over plain HTTP.</item>
/// <item>Medium: a website admin login (WordPress, Joomla, Drupal, /admin) or a password prompt open to everyone;
/// Apache server-status open.</item>
/// <item>Low: a remote-access or mail sign-in page that is meant to be reachable (VPN gateway, Outlook on the web).</item>
/// </list>
/// A 403 answer (blocked) is not a finding: the portal is not reachable. A redirect to a panel port of the same host
/// (/cpanel → :2083) is followed once: when that login page answers, the portal is confirmed; when the port does not
/// answer (firewall), only the redirect is reachable and the finding is Low.
/// </summary>
internal static class AdminPortalRules
{
    public const string OpenAccess = "Open without login";
    public const string LoginAccess = "Login page exposed";
    public const string PromptAccess = "Password prompt";
    public const string RedirectOnly = "Redirect only (login port closed)";

    public static AdminPortalOutcome Evaluate(string host, PortalHit hit)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentNullException.ThrowIfNull(hit);
        var check = hit.Check;
        var unconfirmed = hit.Panel is PanelState.NoAnswer or PanelState.NotTheTool;

        // The page the user would type a password into: the panel's own page when it was opened.
        var loginPage = hit.Panel == PanelState.Confirmed && hit.PanelPage is { } panelPage ? panelPage : hit.Page;
        var plainHttp = !unconfirmed && loginPage.Url?.Scheme == Uri.UriSchemeHttp;
        var access = unconfirmed ? RedirectOnly : hit.Access switch
        {
            PortalAccess.Open => OpenAccess,
            PortalAccess.PasswordPrompt => PromptAccess,
            _ => LoginAccess,
        };

        var severity = unconfirmed ? FindingSeverity.Low : (check.Category, hit.Access) switch
        {
            (PortalCategory.Database or PortalCategory.ServerPanel or PortalCategory.DevOps, PortalAccess.Open) => FindingSeverity.Critical,
            (PortalCategory.Database or PortalCategory.ServerPanel or PortalCategory.DevOps, _) => FindingSeverity.High,
            (PortalCategory.ManagementEndpoint, _) when check.Code == "spring-actuator" => FindingSeverity.High,
            (PortalCategory.ManagementEndpoint, _) => FindingSeverity.Medium,
            (PortalCategory.WebsiteAdmin, _) => FindingSeverity.Medium,
            _ => FindingSeverity.Low,
        };

        // A password typed into a page served over plain HTTP can be read on the way.
        if (plainHttp && hit.Access != PortalAccess.Open && severity < FindingSeverity.High)
        {
            severity = FindingSeverity.High;
        }

        var url = hit.Page.Url?.ToString() ?? $"https://{host}{check.Where}";
        var loginUrl = hit.LoginUrl?.ToString();
        var issue = unconfirmed
            ? $"{check.Path} sends visitors to the {check.Product} login, but that login did not answer from the internet"
            : hit.Access switch
            {
                PortalAccess.Open => $"{check.Product} answers without a login",
                PortalAccess.PasswordPrompt => $"{check.Product} asks for a password from anyone on the internet",
                _ => $"{check.Product} login page is reachable from the internet",
            };
        if (plainHttp && hit.Access != PortalAccess.Open)
        {
            issue += " over plain HTTP (the password is sent unencrypted)";
        }

        var tone = severity >= FindingSeverity.High ? Tone.Bad : severity == FindingSeverity.Medium ? Tone.Warn : Tone.Neutral;
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["path"] = new(PathText(check, hit), tone),
            ["portal"] = new(check.Product, Tone.Neutral),
            ["access"] = new(access, hit.Access == PortalAccess.Open ? Tone.Bad : Tone.Warn),

            // The address the Path cell opens: the real login page (a redirect's target or the panel port).
            ["login"] = new(loginUrl ?? url, Tone.Neutral),
        };
        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["portal"] = [check.Product],
            ["access"] = [access],
            ["category"] = [CategoryName(check.Category)],
            ["domain"] = [host],
        };

        var lines = new List<string>
        {
            $"Portal: {check.Product} ({CategoryName(check.Category)})",
            $"Access: {access}",
        };
        if (loginUrl is not null && loginUrl != url)
        {
            lines.Add($"Checked address: {url}");
        }

        lines.Add($"Login address: {loginUrl ?? url}");
        lines.Add(hit.Panel switch
        {
            PanelState.Confirmed when check.Port is null => $"Login page: opened – it is the {check.Product} login",
            PanelState.NoAnswer => "Login page: the port did not answer the scanner (closed or firewalled)",
            PanelState.NotTheTool => $"Login page: the port answered, but not with the {check.Product} login",
            _ => $"Answer: HTTP {loginPage.Status?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "—"}",
        });
        if (!unconfirmed)
        {
            lines.Add($"Connection: {(plainHttp ? "plain HTTP – not encrypted" : "HTTPS")}");
        }

        var certificate = hit.PanelPage?.CertificateProblem ?? hit.Page.CertificateProblem;
        if (certificate is not null)
        {
            lines.Add($"Certificate: {certificate}");
        }

        if (!unconfirmed && AdminPortals.TitleOf(loginPage.Html) is { } title)
        {
            lines.Add($"Page title: {title}");
        }

        if (loginPage.Headers.TryGetValue("server", out var server) || hit.Page.Headers.TryGetValue("server", out server))
        {
            lines.Add($"Server: {server}");
        }

        lines.Add("Checked read-only: the page was only opened; no login was tried.");
        var records = new List<string> { hit.Proof };
        if (hit.Panel == PanelState.Confirmed && check.Port is null && hit.PanelPage is { } opened && AdminPortals.TitleOf(opened.Html) is { } panelTitle)
        {
            records.Add($"{loginUrl} · title \"{panelTitle}\"");
        }

        var card = new EvidenceCard($"{check.Product} at {check.Where}", access, tone, lines, records, Recommendation(check, hit.Access, plainHttp, unconfirmed, certificate is not null));
        return new AdminPortalOutcome(
            check.Key,
            $"{check.Product} on {host}{check.Where}",
            new RuleResult(severity, issue),
            new FindingEvidence(issue, null, columns, [card], facets));
    }

    public static string CategoryName(PortalCategory category) => category switch
    {
        PortalCategory.Database => "Database tool",
        PortalCategory.ServerPanel => "Server panel",
        PortalCategory.DevOps => "Build and monitoring tool",
        PortalCategory.ManagementEndpoint => "Management endpoint",
        PortalCategory.WebsiteAdmin => "Website admin",
        _ => "Remote access",
    };

    /// <summary>The Path cell: the address, and where a redirect sends to ("/cpanel → :2083").</summary>
    public static string PathText(PortalCheck check, PortalHit hit)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(hit);
        return check.Port is null && hit.LoginUrl is { IsDefaultPort: false } login
            ? $"{check.Path} → :{login.Port.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            : check.Where;
    }

    private static string Recommendation(PortalCheck check, PortalAccess access, bool plainHttp, bool unconfirmed, bool badCertificate)
    {
        if (unconfirmed)
        {
            return $"The {check.Product} login port is not reachable from the internet now – keep it that way. Remove the {check.Path} redirect if it is not needed, so the panel is not advertised.";
        }

        var steps = new List<string>();
        if (access == PortalAccess.Open)
        {
            steps.Add(check.Category == PortalCategory.ManagementEndpoint
                ? $"Switch off {check.Product} on the public site or protect it with a login."
                : $"Turn on authentication for {check.Product} now – anyone can use it.");
        }

        steps.Add(check.Category switch
        {
            PortalCategory.RemoteAccess => $"Keep {check.Product} fully patched (these gateways are frequent attack targets) and require multi-factor sign-in.",
            PortalCategory.WebsiteAdmin => "Allow the admin login only from office or VPN addresses, require multi-factor sign-in and limit login attempts.",
            _ => $"Take {check.Product} off the internet: allow it only from office or VPN addresses (firewall or web server rule), and require multi-factor sign-in.",
        });
        if (plainHttp)
        {
            steps.Add("Serve the page only over HTTPS.");
        }

        if (badCertificate)
        {
            steps.Add("Install a valid certificate for this host name (for example a free Let's Encrypt certificate), so browsers stop warning and users stop learning to click through warnings.");
        }

        steps.Add("If it is not used, remove it.");
        return string.Join(' ', steps);
    }
}