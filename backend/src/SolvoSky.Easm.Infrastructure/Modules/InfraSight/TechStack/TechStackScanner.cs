using System.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Evidence;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;

/// <summary>
/// InfraSight › Tech Stack: which software runs on each live host. One read-only page request per host (pinned to
/// proven public addresses, size-capped); a redirect to another host inside the scanned domain (example.com →
/// www.example.com) is followed once that host is proven by both resolvers. The page's headers, cookies, HTML, links
/// (own page types, public CDN libraries, third-party services) and generator tag are matched against our own signature
/// set, and the domain's DNS records (MX, SPF, TXT, NS) are added to the domain's own row. Versions are checked against
/// public end-of-life data. One finding per host. Redirects that cannot be followed, block pages, rate limits and
/// error pages are not fingerprinted: the host keeps its last real result and the scan step counts it as not checked.
/// </summary>
internal sealed partial class TechStackScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    EndOfLifeCatalog endOfLife,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<TechStackScanner> logger) : IModuleScanner
{
    private const string FindingType = "tech-stack";
    private const int FetchParallelism = 8;

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    public string ModuleCode => ScanModules.AssetScope; // shown as Asset Radar › Tech Fingerprint (formerly InfraSight)

    public string SubModuleCode => ScanModules.TechStack;

    /// <summary>Hosts of domains and subdomains, and the web server on an IP address identifier.</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.NamesAndAddresses;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var pacer = new Pacer(settings.SafeDnsRate);
        var dns = new DnsVerifier(doh, pacer);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var hosts = await InfraSightScope.HostsAsync(db, run, target, webOnly: true, settings.SafeInfraSightMaxHosts, clock.UtcNow, cancellationToken).ConfigureAwait(false);
            var live = await InfraSightScope.ResolveAsync(hosts, dns, cancellationToken).ConfigureAwait(false);

            // Redirects are followed only inside the scanned domain, to a host both resolvers confirm.
            var domain = target.Kind == ScanTargetKind.IpAddress ? null : target.Value.ToLowerInvariant();
            RedirectHostProof? followRedirect = null;
            if (domain is not null)
            {
                string root = domain;
                followRedirect = async (host, ct) =>
                {
                    if (!InDomain(host, root))
                    {
                        return null;
                    }

                    var resolution = await dns.ResolveAsync(host, ct).ConfigureAwait(false);
                    return resolution.Kind == ResolutionKind.Resolved ? resolution.Addresses : null;
                };
            }

            IReadOnlyList<DetectedTech> dnsTechs = target.Kind == ScanTargetKind.Domain
                ? await DnsTechnologiesAsync(dns, target.Value, cancellationToken).ConfigureAwait(false)
                : [];

            // Fetch pages in parallel (paced by the probe); evaluate and write one by one.
            var pages = new PageResult[live.Count];
            using (var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate))
            {
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, live.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = FetchParallelism, CancellationToken = cancellationToken },
                    async (i, ct) => pages[i] = await probe.FetchPageAsync(live[i].Asset.Value, live[i].Addresses, followRedirect, ct).ConfigureAwait(false)).ConfigureAwait(false);
            }

            var today = IstCalendar.Today(clock);
            var opened = 0;
            var fingerprinted = 0;
            var notChecked = new SortedDictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < live.Count; i++)
            {
                var page = pages[i];
                if (page.NotOwnPageReason is { } reason)
                {
                    // Unreachable, redirect not followed, block page, rate limit or error page: not the site's own page,
                    // so it is not fingerprinted and the host keeps its last real result.
                    notChecked[reason] = notChecked.GetValueOrDefault(reason) + 1;
                    continue;
                }

                var technologies = TechDetector.Detect(page, live[i].CnameChain, domain);
                if (dnsTechs.Count > 0 && string.Equals(live[i].Asset.Value, target.Value, StringComparison.OrdinalIgnoreCase))
                {
                    var names = technologies.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
                    technologies = [.. technologies, .. dnsTechs.Where(t => !names.Contains(t.Name))];
                }

                if (technologies.Count == 0)
                {
                    continue;
                }

                var verdicts = new List<(DetectedTech Tech, VersionVerdict Verdict)>(technologies.Count);
                foreach (var tech in technologies)
                {
                    var cycles = tech.EolProduct is null || tech.Version is null
                        ? null
                        : await endOfLife.CyclesAsync(tech.EolProduct, clock.UtcNow, cancellationToken).ConfigureAwait(false);
                    verdicts.Add((tech, EndOfLifeCatalog.Evaluate(tech.Version, cycles, today)));
                }

                var outcome = TechStackRules.Evaluate(page, verdicts, live[i].Asset.Value);
                var asset = live[i].Asset;
                await InfraSightScope.RecordAsync(db, observations, asset, SubModuleCode, outcome.Evidence.Columns, cancellationToken).ConfigureAwait(false);
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, asset.Value, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                fingerprinted++;
            }

            run.Job.Count(0, opened, 0);
            var skipped = notChecked.Values.Sum();
            InfraSightScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, fingerprinted, watch, skipped > 0 ? $"{NotCheckedCode}{skipped}" : null);
            await InfraSightScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, fingerprinted, live.Count);
            if (skipped > 0)
            {
                LogNotChecked(logger, run.Job.Id, target.Value, skipped, string.Join(", ", notChecked.Select(r => $"{r.Key}={r.Value}")));
            }
        }
    }

    /// <summary>The host is the scanned domain or a name below it.</summary>
    internal static bool InDomain(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);

    /// <summary>Email provider, sending services, DNS host and verified services from the domain's MX, TXT and NS records.</summary>
    private static async Task<IReadOnlyList<DetectedTech>> DnsTechnologiesAsync(DnsVerifier dns, string domain, CancellationToken cancellationToken)
    {
        var mx = await dns.LookupMxAsync(domain, cancellationToken).ConfigureAwait(false);
        var txt = await dns.LookupTextAsync(domain, cancellationToken).ConfigureAwait(false);
        var ns = await dns.LookupNamesAsync(domain, DnsRecordType.NS, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> mxHosts = mx.Kind == RecordLookupKind.Found
            ? mx.Hosts.Select(h => h.Host).Where(h => h != DohParser.NullMx).ToList()
            : [];
        return TechDns.Detect(mxHosts, txt.Kind == RecordLookupKind.Found ? txt.Records : [], ns);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Tech Stack {Domain} – {Fingerprinted} of {Hosts} live hosts fingerprinted")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int fingerprinted, int hosts);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Tech Stack {Domain} – {Skipped} sites not checked, earlier results kept ({Reasons})")]
    private static partial void LogNotChecked(ILogger logger, Guid scanId, string domain, int skipped, string reasons);
}

/// <summary>Result of one host: severity and note, and the evidence for the table and the detail cards.</summary>
/// <summary>One technology of a host for the row's Technology Breakdown table.</summary>
/// <param name="Version">Version seen, or null when the site does not disclose it.</param>
/// <param name="Lifecycle">End-of-life, Outdated, Up to date, Supported, Version hidden, Detected or Unknown release.</param>
/// <param name="Evidence">Where it was seen ("X-Powered-By header", "page HTML", "implied by WordPress").</param>
/// <param name="SupportEnds">Last day of support of its release line, when known (for "EOL approaching").</param>
internal sealed record TechRow(string Name, string Category, string? Version, string Lifecycle, string Tone, string Evidence, DateOnly? SupportEnds = null);

/// <summary>Evidence of a Tech Fingerprint row: the shared columns / checks / facets plus every technology found.</summary>
internal sealed record TechStackEvidence(
    string Summary,
    string? Grade,
    IReadOnlyDictionary<string, CellValue> Columns,
    IReadOnlyList<EvidenceCard> Checks,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Facets,
    IReadOnlyList<TechRow> Technologies);

internal sealed record TechOutcome(RuleResult Rule, TechStackEvidence Evidence);

/// <summary>
/// Severity of a host: two or more end-of-life components Critical, one High, an outdated version Medium, else
/// Low (technologies and disclosed versions are still listed).
/// </summary>
internal static class TechStackRules
{
    private const int MaxCards = 20;

    /// <param name="site">The host scanned; when the page came from a followed redirect, the evidence says so.</param>
    public static TechOutcome Evaluate(PageResult page, IReadOnlyList<(DetectedTech Tech, VersionVerdict Verdict)> techs, string? site = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(techs);
        var endOfLife = techs.Where(t => t.Verdict.IsEndOfLife).Select(t => Label(t.Tech)).ToList();
        var outdated = techs.Where(t => t.Verdict.IsOutdated).ToList();

        var (severity, versionState, tone) = endOfLife.Count switch
        {
            >= 2 => (FindingSeverity.Critical, VersionVerdict.EndOfLifeStatus, Tone.Bad),
            1 => (FindingSeverity.High, VersionVerdict.EndOfLifeStatus, Tone.Bad),
            _ when outdated.Count > 0 => (FindingSeverity.Medium, VersionVerdict.OutdatedStatus, Tone.Warn),
            _ when techs.Any(t => t.Tech.Version is not null) => (FindingSeverity.Low, VersionVerdict.UpToDateStatus, Tone.Good),
            _ => (FindingSeverity.Low, VersionVerdict.HiddenStatus, Tone.Neutral),
        };

        string summary;
        if (endOfLife.Count > 0)
        {
            summary = $"{Join(endOfLife)} {(endOfLife.Count == 1 ? "is" : "are")} end-of-life";
        }
        else if (outdated.Count > 0)
        {
            var first = outdated[0];
            summary = $"{Label(first.Tech)} is behind the latest release ({first.Verdict.Latest})" + (outdated.Count > 1 ? $" +{outdated.Count - 1} more" : string.Empty);
        }
        else
        {
            summary = $"{techs.Count} technolog{(techs.Count == 1 ? "y" : "ies")} identified · no end-of-life version";
        }

        if (page.RedirectsTo is { } redirect)
        {
            summary += $" · redirects to {redirect}";
        }

        var category = techs.Select(t => t.Tech.Category).FirstOrDefault() ?? "Other";
        var labels = techs.Select(t => Label(t.Tech)).ToList();
        var columns = new Dictionary<string, CellValue>(StringComparer.Ordinal)
        {
            ["technology"] = new(string.Join(", ", labels), tone, labels),
            ["category"] = new(category, Tone.Neutral),
            ["versionState"] = new(versionState, tone),
        };

        var facets = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["category"] = [category],
            ["versionState"] = [versionState],
            ["technology"] = techs.Select(t => t.Tech.Name).ToList(),
        };

        var cards = new List<EvidenceCard> { ResponseCard(page, site) };
        cards.AddRange(techs.Take(MaxCards).Select(t => TechCard(t.Tech, t.Verdict)));

        var note = endOfLife.Count > 0 ? summary : outdated.Count > 0 ? summary : null;
        var rows = techs
            .Select(t => new TechRow(t.Tech.Name, t.Tech.Category, t.Tech.Version, t.Verdict.Status, t.Verdict.Tone, t.Tech.FoundIn, t.Verdict.EndOfLife))
            .ToList();
        return new TechOutcome(new RuleResult(severity, note), new TechStackEvidence(summary, null, columns, cards, facets, rows));
    }

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    internal static string Label(DetectedTech tech) => tech.Version is null ? tech.Name : $"{tech.Name} {tech.Version}";

    private static string Join(IReadOnlyList<string> items) => items.Count switch
    {
        1 => items[0],
        2 => $"{items[0]} and {items[1]}",
        _ => $"{string.Join(", ", items.Take(items.Count - 1))} and {items[^1]}",
    };

    private static EvidenceCard ResponseCard(PageResult page, string? site)
    {
        var lines = new List<string> { $"Checked {page.Url} · HTTP {page.Status}" };
        if (site is not null && page.Url is { } url && !url.Host.Equals(site, StringComparison.OrdinalIgnoreCase))
        {
            lines.Add($"{site} redirects to {url.Host}; the technologies are those of that page.");
        }

        var kilobytes = (System.Text.Encoding.UTF8.GetByteCount(page.Html) + 1023) / 1024;
        lines.Add(page.Html.Length == 0
            ? "The response had no HTML (only headers were checked)."
            : page.HtmlTruncated
                ? $"Read the first {kilobytes} KB of the page; the rest was not read."
                : $"Read the whole page ({kilobytes} KB of HTML).");

        if (page.Headers.TryGetValue("server", out var server))
        {
            lines.Add($"Server: {server}");
        }

        if (page.CertificateIssuer is { } issuer)
        {
            lines.Add($"TLS certificate issued by {issuer}");
        }

        if (page.RedirectsTo is { } redirect)
        {
            lines.Add($"Redirects to {redirect}; that host is checked on its own.");
        }

        var disclosing = new[] { "server", "x-powered-by", "x-aspnet-version", "x-aspnetmvc-version", "x-generator" }
            .Where(h => page.Headers.TryGetValue(h, out var v) && v.Any(char.IsAsciiDigit))
            .ToList();
        return new EvidenceCard(
            "Web response",
            $"HTTP {page.Status}",
            Tone.Neutral,
            lines,
            [],
            disclosing.Count > 0
                ? $"Hide version numbers in the {string.Join(", ", disclosing)} header(s); they help attackers pick exploits."
                : "No version-revealing response headers found.");
    }

    private static EvidenceCard TechCard(DetectedTech tech, VersionVerdict verdict)
    {
        var lines = new List<string> { $"Category: {tech.Category}", $"Found in: {tech.FoundIn}" };
        if (verdict.IsEndOfLife)
        {
            lines.Add(verdict.EndOfLife is { } end
                ? $"Support for {tech.Name} {verdict.Cycle} ended on {Date(end)}: no more security fixes."
                : $"{tech.Name} {verdict.Cycle} is no longer supported: no more security fixes.");
        }
        else if (verdict.EndOfLife is { } supportedUntil)
        {
            lines.Add($"{tech.Name} {verdict.Cycle} is supported until {Date(supportedUntil)}.");
        }

        if (verdict.Latest is { } latest)
        {
            lines.Add($"Latest release of this line: {latest}.");
        }

        var recommendation = verdict.Status switch
        {
            VersionVerdict.EndOfLifeStatus => $"Upgrade {tech.Name} to a supported release line as soon as possible.",
            VersionVerdict.OutdatedStatus => $"Update {tech.Name} to {verdict.Latest} to get the latest security fixes.",
            VersionVerdict.HiddenStatus => "Version not disclosed – good practice. Keep it patched through your normal update process.",
            _ when tech.Version is not null => $"Keep {tech.Name} patched, and consider hiding the version number from public responses.",
            _ => "No change indicated by this check.",
        };
        return new EvidenceCard(Label(tech), verdict.Status, verdict.Tone, lines, tech.Snippet is null ? [] : [tech.Snippet], recommendation);
    }
}