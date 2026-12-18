using System.Globalization;
using System.Net;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard.Lookup;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;

namespace SolvoSky.Easm.Infrastructure.Modules.BrandGuard.DomainImpersonation;

/// <summary>
/// Registration data of a look-alike: null outcome = not looked up. <paramref name="HostedUnder"/>: the look-alike is a host
/// under that domain (someone else's, often free hosting) and has no registration of its own.
/// </summary>
internal sealed record RegistrationCheck(WhoisOutcome? Outcome, WhoisSnapshot? Snapshot, string? HostedUnder = null)
{
    public static readonly RegistrationCheck NotChecked = new(null, null);
}

/// <summary>Everything one scan learnt about one registered look-alike.</summary>
internal sealed record LookalikeFacts(
    LookalikeCandidate Candidate,
    DomainParts Original,
    string CustomerHost,
    int Similarity,
    IReadOnlyList<string> Addresses,
    IReadOnlyList<string> NameServers,
    MxLookup Mx,
    RegistrationCheck Registration,
    SiteCheck Site,
    string? PhishingListed,
    bool PhishingListChecked,
    string? Location,
    DateTimeOffset Now,
    IReadOnlyList<string>? CustomerAddresses = null);

/// <summary>Severity, table values and evidence cards of one look-alike.</summary>
internal sealed record ImpersonationOutcome(RuleResult Rule, FindingEvidence Evidence);

/// <summary>
/// Risk of a registered look-alike domain. Critical: on a phishing list, or a login page about the brand. High: the page
/// shows the brand, it can send mail as a very similar name, or it was registered in the last 30 days and serves a site.
/// Medium: a working site, a mail server, or registered in the last 90 days. Low: parked, no site, or apparently the
/// customer's own (redirects to them, or their own name servers). The MX, Registrar and Site symbols get their colour here.
/// </summary>
internal static class ImpersonationRules
{
    public const int NewDays = 30;
    public const int RecentDays = 90;

    public static ImpersonationOutcome Evaluate(LookalikeFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var site = facts.Site;
        var age = AgeDays(facts);
        var mailCapable = facts.Mx.Kind == RecordLookupKind.Found && facts.Mx.Hosts.Any(h => h.Host != DohParser.NullMx);
        var serves = site.Kind is SiteKind.LoginPage or SiteKind.BrandContent or SiteKind.Live;
        var ownNameServers = facts.NameServers.Count > 0
            && facts.NameServers.All(ns => ns == facts.Original.Name || ns.EndsWith("." + facts.Original.Name, StringComparison.Ordinal));
        var sharedAddress = SharedAddress(facts);
        var owned = site.Kind == SiteKind.RedirectToYou || ownNameServers || sharedAddress is not null;

        var (severity, reason) = (facts, site.Kind) switch
        {
            _ when facts.PhishingListed is not null => (FindingSeverity.Critical, "Listed as a phishing domain"),
            _ when site.Kind == SiteKind.LoginPage => (FindingSeverity.Critical, "Login page using your brand"),
            _ when owned => (FindingSeverity.Low, site.Kind == SiteKind.RedirectToYou ? "Redirects to your domain – probably yours"
                : ownNameServers ? "Uses your name servers – probably yours" : $"Runs on your server {sharedAddress} – probably yours"),
            _ when site.Kind == SiteKind.BrandContent => (FindingSeverity.High, "Website shows your brand"),
            _ when mailCapable && facts.Similarity >= 80 => (FindingSeverity.High, "Very similar name that can send email"),
            _ when age is < NewDays && serves => (FindingSeverity.High, $"Registered {age} days ago with a live website"),
            _ when serves => (FindingSeverity.Medium, "Live website on a look-alike name"),
            _ when mailCapable => (FindingSeverity.Medium, "Look-alike with a mail server"),
            _ when age is < RecentDays => (FindingSeverity.Medium, $"Registered {age} days ago"),
            _ when site.Kind == SiteKind.Parked => (FindingSeverity.Low, "Parked or for sale"),
            _ => (FindingSeverity.Low, "Registered look-alike, no website"),
        };

        var mx = MxDetail(facts.Mx);
        var registrar = RegistrarDetail(facts.Registration, age);
        var siteCell = SiteDetail(site, facts.PhishingListed);
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["lookalike"] = new(facts.Candidate.Display == facts.Candidate.Domain ? facts.Candidate.Domain : $"{facts.Candidate.Display} ({facts.Candidate.Domain})", Tone.Neutral),
            ["similarity"] = new(facts.Similarity.ToString(CultureInfo.InvariantCulture), facts.Similarity >= 85 ? Tone.Bad : facts.Similarity >= 70 ? Tone.Warn : Tone.Neutral),
            ["mx"] = MxFound(facts.Mx),
            ["registrar"] = new(facts.Registration.Snapshot?.Registrar ?? "Unknown", registrar.Tone),
            ["site"] = SiteFound(site.Kind),
            ["technique"] = new(facts.Candidate.Technique, Tone.Neutral),
        };
        if (facts.Addresses.Count > 0)
        {
            columns["ip"] = new(string.Join(", ", facts.Addresses.Take(4)), Tone.Neutral);
        }

        if (facts.Location is { } location)
        {
            columns["location"] = new(location, Tone.Neutral);
        }

        if (facts.Registration.Snapshot?.RegisteredAt is { } registeredAt)
        {
            columns["registered"] = new(registeredAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Tone.Neutral);
        }

        if (facts.NameServers.Count > 0)
        {
            columns["nameservers"] = new(string.Join(", ", facts.NameServers.Take(4)), Tone.Neutral);
        }

        if (site.Title is { } title)
        {
            columns["title"] = new(title, Tone.Neutral);
        }

        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["mx"] = [mailCapable ? "Yes" : "No"],
            ["site"] = [facts.PhishingListed is not null ? "Phishing" : SiteLabel(site.Kind)],
            ["technique"] = [facts.Candidate.Technique],
            ["age"] = [age switch { null => "Unknown", < NewDays => "New (<30 days)", < 365 => "Recent (<1 year)", _ => "Older" }],
        };

        var evidence = new FindingEvidence(
            facts.PhishingListed is not null ? "Phishing" : SiteLabel(site.Kind),
            null,
            columns,
            Cards(facts, mx, registrar, siteCell, severity, mailCapable, owned),
            facets);
        return new ImpersonationOutcome(new RuleResult(severity, reason), evidence);
    }

    public static string SiteLabel(SiteKind kind) => kind switch
    {
        SiteKind.LoginPage => "Login page",
        SiteKind.BrandContent => "Brand content",
        SiteKind.Live => "Live website",
        SiteKind.Redirect => "Redirect",
        SiteKind.Parked => "Parked",
        SiteKind.RedirectToYou => "Redirect to you",
        SiteKind.Unreachable => "Not reachable",
        SiteKind.NoWebsite => "No website",
        _ => "Not checked",
    };

    /// <summary>
    /// An address the look-alike shares with the customer's own site, other than a CDN / WAF edge (thousands of unrelated
    /// sites share those); null when there is none.
    /// </summary>
    private static string? SharedAddress(LookalikeFacts facts)
    {
        if (facts.CustomerAddresses is not { Count: > 0 } own)
        {
            return null;
        }

        return facts.Addresses.FirstOrDefault(a => own.Contains(a, StringComparer.Ordinal)
            && !(IPAddress.TryParse(a, out var ip) && EdgeNetworks.IsEdgeAddress(ip)));
    }

    private static int? AgeDays(LookalikeFacts facts) =>
        facts.Registration.Snapshot?.RegisteredAt is { } registered ? Math.Max(0, (int)(facts.Now - registered).TotalDays) : null;

    /// <summary>MX symbol of the table: Yes (green) when the look-alike has a mail server, No (red) when it has none.</summary>
    private static CellValue MxFound(MxLookup mx) => mx.Kind switch
    {
        RecordLookupKind.Found when mx.Hosts.Any(h => h.Host != DohParser.NullMx) => new("Yes", Tone.Good),
        RecordLookupKind.Found or RecordLookupKind.NoRecord => new("No", Tone.Bad),
        _ => new("Unknown", Tone.Neutral),
    };

    /// <summary>Site symbol of the table: Yes (green) when a web server answered, No (red) when none did.</summary>
    private static CellValue SiteFound(SiteKind kind) => kind switch
    {
        SiteKind.LoginPage or SiteKind.BrandContent or SiteKind.Live or SiteKind.Redirect or SiteKind.Parked or SiteKind.RedirectToYou => new("Yes", Tone.Good),
        SiteKind.Unreachable or SiteKind.NoWebsite => new("No", Tone.Bad),
        _ => new("Unknown", Tone.Neutral),
    };

    /// <summary>Short result of the Mail card (the details are listed beside it).</summary>
    private static string MxLabel(MxLookup mx) => mx.Kind switch
    {
        RecordLookupKind.Found when mx.Hosts.All(h => h.Host == DohParser.NullMx) => "Null MX",
        RecordLookupKind.Found => "MX found",
        RecordLookupKind.NoRecord => "No MX record",
        _ => "Not confirmed",
    };

    /// <summary>Short result of the Registration card.</summary>
    private static string RegistrationLabel(RegistrationCheck registration) => registration.Outcome switch
    {
        _ when registration.HostedUnder is not null => "Subdomain",
        WhoisOutcome.Found when registration.Snapshot is not null => "Registered",
        WhoisOutcome.NotFound => "No record",
        WhoisOutcome.Unavailable => "No answer",
        _ => "Not checked",
    };

    private static CellValue MxDetail(MxLookup mx) => mx.Kind switch
    {
        RecordLookupKind.Found when mx.Hosts.All(h => h.Host == DohParser.NullMx) => new("Null MX – accepts no email", Tone.Good),
        RecordLookupKind.Found => new($"MX configured: {string.Join(", ", mx.Hosts.Take(3).Select(h => h.Host))} – can send and receive email", Tone.Bad),
        RecordLookupKind.NoRecord => new("No MX record", Tone.Good),
        _ => new("MX not confirmed", Tone.Neutral),
    };

    private static CellValue RegistrarDetail(RegistrationCheck registration, int? age)
    {
        if (registration.HostedUnder is { } parent)
        {
            return new($"A host under {parent}, not a registration of its own – the takedown goes to the owner or host of {parent}", Tone.Neutral);
        }

        var snapshot = registration.Snapshot;
        switch (registration.Outcome)
        {
            case WhoisOutcome.Found when snapshot is not null:
                var parts = new List<string> { $"Registered with {snapshot.Registrar ?? "an unknown registrar"}" };
                if (snapshot.RegisteredAt is { } at)
                {
                    parts.Add($"on {at:yyyy-MM-dd} ({age} days ago)");
                }

                if (snapshot.PrivacyEnabled == true)
                {
                    parts.Add("owner hidden");
                }

                return new(string.Join(" ", parts), age switch { < NewDays => Tone.Bad, < RecentDays => Tone.Warn, _ => Tone.Neutral });
            case WhoisOutcome.NotFound:
                return new("No registration record (registry does not know it)", Tone.Neutral);
            case WhoisOutcome.Unavailable:
                return new("Registry did not answer", Tone.Neutral);
            default:
                return new("Registration not checked", Tone.Neutral);
        }
    }

    private static CellValue SiteDetail(SiteCheck site, string? phishing)
    {
        if (phishing is not null)
        {
            return new($"Listed as phishing ({phishing})", Tone.Bad);
        }

        var status = site.Status is { } code ? $" (HTTP {code})" : string.Empty;
        var title = site.Title is { } t ? $": {t}" : string.Empty;
        return site.Kind switch
        {
            SiteKind.LoginPage => new($"Login page with your brand{status}{title}", Tone.Bad),
            SiteKind.BrandContent => new($"Shows your brand{status}{title}", Tone.Bad),
            SiteKind.Live => new($"Live website{status}{title}", Tone.Warn),
            SiteKind.Redirect => new($"Redirects to {site.RedirectsTo}", Tone.Warn),
            SiteKind.Parked => new($"Parked or for sale{status}", Tone.Neutral),
            SiteKind.RedirectToYou => new($"Redirects to your site ({site.RedirectsTo})", Tone.Good),
            SiteKind.Unreachable => new("Has an address, no web server answered", Tone.Neutral),
            SiteKind.NoWebsite => new("No website (no address)", Tone.Good),
            _ => new("Website not checked", Tone.Neutral),
        };
    }

    private static List<EvidenceCard> Cards(LookalikeFacts facts, CellValue mx, CellValue registrar, CellValue site, FindingSeverity severity, bool mailCapable, bool owned)
    {
        var candidate = facts.Candidate;
        var cards = new List<EvidenceCard>
        {
            new(
                "Look-alike",
                $"{facts.Similarity}% similar",
                facts.Similarity >= 85 ? Tone.Bad : facts.Similarity >= 70 ? Tone.Warn : Tone.Neutral,
                [
                    $"Imitates: {facts.CustomerHost}",
                    $"Technique: {candidate.Technique}",
                    .. candidate.FoundIn is { Count: > 0 } sources ? new[] { $"Found in: {string.Join("; ", sources)}" } : [],
                    .. facts.Registration.HostedUnder is { } parent ? new[] { $"Hosted under: {parent} (someone else's domain; the host was named after your brand)" } : [],
                    .. candidate.Display != candidate.Domain ? new[] { $"Shown as: {candidate.Display}", $"Punycode: {candidate.Domain}" } : [],
                ],
                [candidate.Domain],
                owned
                    ? "It looks like your own defensive registration. Mark it as False Positive if it is yours."
                    : severity >= FindingSeverity.High
                        ? "Request a takedown from the registrar and host, and warn customers and staff."
                        : "Keep watching it; it may be activated later."),
            new(
                "DNS",
                facts.Addresses.Count > 0 ? "Resolves" : "Registered, no address",
                facts.Addresses.Count > 0 ? Tone.Warn : Tone.Neutral,
                [
                    $"Addresses: {(facts.Addresses.Count > 0 ? string.Join(", ", facts.Addresses) : "none")}",
                    $"Name servers: {(facts.NameServers.Count > 0 ? string.Join(", ", facts.NameServers) : "none")}",
                    .. facts.Location is { } location ? new[] { $"Hosted in: {location}" } : [],
                ],
                [.. facts.Addresses, .. facts.NameServers.Select(ns => $"NS {ns}")],
                string.Empty),
            new(
                "Mail (MX)",
                MxLabel(facts.Mx),
                mx.Tone,
                facts.Mx.Kind == RecordLookupKind.Found ? [.. facts.Mx.Hosts.Select(h => $"MX {h.Preference} {h.Host}")] : [mx.Text],
                [.. facts.Mx.Hosts.Select(h => $"{h.Preference} {h.Host}")],
                mailCapable ? "Block or quarantine mail from this domain at your mail gateway; it can be used for spoofed mail to customers and staff." : string.Empty),
        };

        var snapshot = facts.Registration.Snapshot;
        cards.Add(new EvidenceCard(
            "Registration",
            RegistrationLabel(facts.Registration),
            registrar.Tone,
            snapshot is null
                ? [registrar.Text]
                :
                [
                    $"Registrar: {snapshot.Registrar ?? "unknown"}{(snapshot.RegistrarIanaId is { } iana ? $" (IANA {iana})" : string.Empty)}",
                    $"Registered: {Date(snapshot.RegisteredAt)}",
                    $"Updated: {Date(snapshot.RegistryUpdatedAt)}",
                    $"Expires: {Date(snapshot.ExpiresAt)}",
                    $"Owner details: {(snapshot.PrivacyEnabled switch { true => "hidden (privacy)", false => "published", _ => "unknown" })}",
                    $"DNSSEC: {(snapshot.DnssecSigned switch { true => "signed", false => "not signed", _ => "unknown" })}",
                    $"Status: {(snapshot.StatusCodes.Count > 0 ? string.Join(", ", snapshot.StatusCodes) : "none")}",
                    $"Source: {snapshot.Source} {snapshot.Server}",
                ],
            snapshot is null ? [] : [.. snapshot.NameServers.Select(ns => $"NS {ns}")],
            string.Empty));

        var page = facts.Site;
        cards.Add(new EvidenceCard(
            "Website",
            facts.PhishingListed is not null ? "Phishing" : SiteLabel(page.Kind),
            site.Tone,
            [
                .. page.Url is { } url ? new[] { $"Checked: {url}" } : [],
                .. page.Status is { } status ? new[] { $"HTTP status: {status}" } : [],
                .. page.Title is { } pageTitle ? new[] { $"Title: {pageTitle}" } : [],
                .. page.RedirectsTo is { } to ? new[] { $"Redirects to: {to}" } : [],
                .. page.Server is { } server ? new[] { $"Server: {server}" } : [],
                .. page.CertificateIssuer is { } issuer ? new[] { $"Certificate issued by: {issuer}" } : [],
                .. page.LoginForm ? new[] { "Has a password field (login form)" } : [],
                .. page.BrandHits.Select(h => $"Page {h}"),
                .. page.ParkingMarker is { } marker ? new[] { $"Parking marker: {marker}" } : [],
                .. page.Error is { } error ? new[] { $"Error: {error}" } : [],
            ],
            [],
            page.Kind is SiteKind.LoginPage or SiteKind.BrandContent ? "Collect a screenshot and request a takedown from the host and registrar." : string.Empty));

        cards.Add(new EvidenceCard(
            "Threat lists",
            facts.PhishingListed is not null ? "Listed as phishing" : facts.PhishingListChecked ? "Not listed" : "List not available",
            facts.PhishingListed is not null ? Tone.Bad : facts.PhishingListChecked ? Tone.Good : Tone.Neutral,
            [facts.PhishingListed is { } listed ? $"phishunt.io lists {listed}" : facts.PhishingListChecked ? "phishunt.io phishing domain list: not listed" : "phishunt.io phishing domain list could not be read"],
            [],
            string.Empty));
        return cards;
    }

    private static string Date(DateTimeOffset? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "unknown";
}
