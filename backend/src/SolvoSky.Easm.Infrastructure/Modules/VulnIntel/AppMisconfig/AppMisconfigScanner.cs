using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AppMisconfig;

/// <summary>
/// Vulnerability Radar › App Misconfiguration: configuration weaknesses of each live web site of a verified domain or
/// subdomain (phase 1: security headers, cookies, CORS, exposed files, information disclosure, HTTP methods, debug and
/// default pages, HTTPS enforcement). Per site, about 110 read-only requests: the home page (as Header Health reads it),
/// "/" and "/login" over HTTPS and HTTP (and their same-site redirects, at most three), five CORS requests with test
/// origins on "/" and on each API address that exists, one OPTIONS and one TRACE, two error pages (an address that
/// cannot exist and one with an invalid character), up to five of the site's own scripts and each
/// <see cref="ExposurePaths"/> address (with the backups named after the site). Nothing is ever sent but those requests: no
/// body, no login, no cookies, no write method. Same safe fetch as every other module: pinned public addresses, ports
/// 80/443 only, valid certificates only, no redirects followed (except same-site ones for the home page), at most 64 KB
/// read per answer, paced with all other requests. One finding per site and issue (per file for exposed files); an issue
/// not seen again in two scans of an answering site is resolved, and one that could not be checked keeps its result.
/// </summary>
internal sealed partial class AppMisconfigScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<AppMisconfigScanner> logger) : IModuleScanner
{
    private const string FindingType = "app-misconfig";
    private const int FetchParallelism = 6;

    /// <summary>An address no site has: its answer is the site's own error page (stack traces, debug pages).</summary>
    public const string MissingPath = "/solvosky-misconfig-check-not-a-page";

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    /// <summary>An address with an invalid character: many frameworks answer it with their detailed error page.</summary>
    public const string BadInputPath = "/%ff";

    private const string LoginPath = "/login";
    private const int MaxRedirects = 3;

    /// <summary>Every key a site can have a finding under (to load earlier findings in one query).</summary>
    private static readonly IReadOnlyList<string?> AllKeys =
    [
        .. MisconfigChecks.All.Select(c => (string?)c.Key),
        .. ExposurePaths.All.Select(p => (string?)$"{p.Check.Key}:{p.Path}"),
        MisconfigRules.RootListingKey,
    ];

    /// <summary>The keys of one site: <see cref="AllKeys"/> and the backups named after it.</summary>
    private static IReadOnlyList<string?> KeysOf(string site, string rootDomain) =>
        [.. AllKeys, .. ExposurePaths.SiteNamed(site, rootDomain).Select(p => (string?)$"{p.Check.Key}:{p.Path}")];

    public string ModuleCode => ScanModules.VulnIntel;

    public string SubModuleCode => ScanModules.AppMisconfig;

    /// <summary>Web sites by name (domains and subdomains).</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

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
            var hosts = await HostScope.HostsAsync(db, run, target, webOnly: true, settings.SafeSurfaceWatchMaxHosts, clock.UtcNow, cancellationToken).ConfigureAwait(false);
            var live = await HostScope.ResolveAsync(hosts, dns, cancellationToken).ConfigureAwait(false);

            var scans = new SiteScan?[live.Count];
            using (var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate))
            {
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, live.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = FetchParallelism, CancellationToken = cancellationToken },
                    async (i, ct) => scans[i] = await ReadSiteAsync(probe, live[i].Asset.Value, live[i].Addresses, target.Domain, ct).ConfigureAwait(false)).ConfigureAwait(false);
            }

            var assetIds = live.Select(h => h.Asset.Id).ToList();
            var earlier = await db.Findings
                .Where(f => f.ModuleCode == ModuleCode && f.SubModuleCode == SubModuleCode && assetIds.Contains(f.AssetId))
                .Select(f => new { f.AssetId, f.Key })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, live.Select(h => h.Asset), asset => KeysOf(asset.Value, target.Domain), cancellationToken).ConfigureAwait(false);

            var opened = 0;
            var resolved = 0;
            var found = 0;
            var notChecked = 0;
            for (var i = 0; i < live.Count; i++)
            {
                var asset = live[i].Asset;
                if (scans[i] is not { } scan)
                {
                    notChecked++; // the site did not answer: its earlier results stay
                    continue;
                }

                var report = MisconfigRules.Evaluate(scan);
                var current = new HashSet<string>(StringComparer.Ordinal);
                foreach (var outcome in MisconfigRules.Outcomes(asset.Value, report))
                {
                    current.Add(outcome.Key);
                    found++;
                    opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, outcome.Key, outcome.Title, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                }

                // Fixed now (checked and not found): resolved after two such scans. A check that could not run proves nothing.
                foreach (var key in earlier.Where(e => e.AssetId == asset.Id && e.Key is { } k && report.Checked.Contains(k) && !current.Contains(k)).Select(e => e.Key!).Distinct(StringComparer.Ordinal))
                {
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, key, cancellationToken).ConfigureAwait(false);
                }
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, found, watch, notChecked > 0 ? $"{NotCheckedCode}{notChecked}" : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, live.Count - notChecked, live.Count, found);
        }
    }

    /// <summary>All requests for one site, one after another (the probe paces them with every other request).</summary>
    internal static async Task<SiteScan?> ReadSiteAsync(SafeHttpProbe probe, string site, IReadOnlyList<System.Net.IPAddress> addresses, string rootDomain, CancellationToken cancellationToken)
    {
        Task<RawResponse> Get(string scheme, string path, string? origin = null, bool anyContent = false) =>
            probe.SendRawAsync(site, addresses, new RawRequest(scheme, "GET", path, origin, anyContent), cancellationToken);

        var home = await probe.FetchPageAsync(site, addresses, cancellationToken).ConfigureAwait(false);
        var httpsRoot = await Get("https", "/").ConfigureAwait(false);
        var httpRoot = await Get("http", "/").ConfigureAwait(false);
        if (home.Status is null && httpsRoot.Status is null && httpRoot.Status is null)
        {
            return null;
        }

        // Everything else over the scheme the site answers on (HTTPS when it does).
        var scheme = httpsRoot.Status is not null ? "https" : "http";

        // The pages "/" redirects to on the same site, and "/login" (their cookies; a login form over HTTP).
        var httpsPages = new List<RawResponse>();
        if (httpsRoot.Status is not null)
        {
            httpsPages.AddRange(await FollowAsync(Get, site, httpsRoot).ConfigureAwait(false));
            httpsPages.Add(await Get("https", LoginPath).ConfigureAwait(false));
        }

        var httpPages = new List<RawResponse>();
        if (httpRoot.Status is not null)
        {
            httpPages.AddRange(await FollowAsync(Get, site, httpRoot).ConfigureAwait(false));
            var login = await Get("http", LoginPath).ConfigureAwait(false);
            httpPages.Add(login);
            httpPages.AddRange(await FollowAsync(Get, site, login).ConfigureAwait(false));
        }

        // CORS: "/" with every test origin; each API address first with one origin, the rest only when it exists.
        var cors = new List<CorsProbe>();
        var origins = MisconfigRules.CorsOrigins(site, rootDomain);
        foreach (var path in MisconfigRules.ApiPaths.Prepend("/"))
        {
            for (var i = 0; i < origins.Count; i++)
            {
                var (kind, origin) = origins[i];
                var answer = await Get(scheme, path, origin).ConfigureAwait(false);
                cors.Add(new CorsProbe(kind, origin, answer));
                if (i == 0 && path != "/" && (answer.Status is null or 404 or 410 || answer.Status is >= 300 and < 400))
                {
                    break; // no API here
                }
            }
        }

        var methods = await probe.SendRawAsync(site, addresses, new RawRequest(scheme, "OPTIONS", "/"), cancellationToken).ConfigureAwait(false);
        var trace = await probe.SendRawAsync(site, addresses, new RawRequest(scheme, "TRACE", "/"), cancellationToken).ConfigureAwait(false);
        var missing = await Get(scheme, MissingPath).ConfigureAwait(false);
        var badInput = await Get(scheme, BadInputPath).ConfigureAwait(false);

        var scripts = new List<RawResponse>();
        foreach (var script in MisconfigRules.ScriptSources(home, site))
        {
            scripts.Add(await Get(script.Scheme, script.PathAndQuery).ConfigureAwait(false));
        }

        var paths = new Dictionary<string, RawResponse>(StringComparer.Ordinal);
        foreach (var path in ExposurePaths.ForSite(site, rootDomain))
        {
            paths[path.Path] = await Get(scheme, path.Path, anyContent: path.AnyContent).ConfigureAwait(false);
        }

        return new SiteScan(site, rootDomain, home, httpsRoot, httpRoot, cors, methods, trace, missing, paths)
        {
            HttpsPages = httpsPages,
            HttpPages = httpPages,
            Scripts = scripts,
            BadInput = badInput,
        };
    }

    /// <summary>Same-site redirects of <paramref name="first"/> on the same scheme, at most three, never to another host.</summary>
    private static async Task<List<RawResponse>> FollowAsync(Func<string, string, string?, bool, Task<RawResponse>> get, string site, RawResponse first)
    {
        var pages = new List<RawResponse>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { first.Url.PathAndQuery };
        var current = first;
        for (var hop = 0; hop < MaxRedirects; hop++)
        {
            if (current.Status is not (>= 300 and < 400) || current.Header("location") is not { } location
                || !Uri.TryCreate(current.Url, location, out var next)
                || next.Scheme != current.Url.Scheme
                || !string.Equals(next.Host, site, StringComparison.OrdinalIgnoreCase)
                || !next.PathAndQuery.StartsWith('/') || next.PathAndQuery.StartsWith("//", StringComparison.Ordinal)
                || !seen.Add(next.PathAndQuery))
            {
                break;
            }

            current = await get(next.Scheme, next.PathAndQuery, null, false).ConfigureAwait(false);
            pages.Add(current);
        }

        return pages;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: App Misconfiguration {Domain} – {Sites} of {Hosts} live sites checked, {Issues} issues")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int sites, int hosts, int issues);
}