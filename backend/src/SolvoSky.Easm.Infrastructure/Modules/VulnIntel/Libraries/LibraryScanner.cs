using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>
/// VulnIntel › Library Scanner: the JavaScript libraries each live web site of a verified domain or subdomain loads,
/// with their exact versions, checked against the known security advisories of OSV.dev. Per site: one read of the home
/// page, and of the first 64 KB of at most <see cref="MaxOwnScripts"/> of the site's OWN script files whose address does
/// not name a version (files on other hosts are never downloaded). Read-only, same safe fetch as the other web checks:
/// pinned public addresses, ports 80/443, no cookies, size-capped, paced. One finding per library version per site; a
/// version no longer seen on an answering site is resolved after two scans.
/// </summary>
internal sealed partial class LibraryScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    OsvClient osv,
    NpmRegistry npm,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<LibraryScanner> logger) : IModuleScanner
{
    private const string FindingType = "js-library";
    private const int FetchParallelism = 4;

    /// <summary>Most of a site's own script files whose first part is read.</summary>
    public const int MaxOwnScripts = 15;

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    /// <summary>Scan step note "libraries_not_checked_{count}": versions OSV.dev did not answer for (earlier results kept).</summary>
    public const string UncheckedCode = "libraries_not_checked_";

    public string ModuleCode => ScanModules.VulnIntel;

    public string SubModuleCode => ScanModules.LibraryScanner;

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

            var sites = new IReadOnlyList<LibrarySighting>?[live.Count];
            using (var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate))
            {
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, live.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = FetchParallelism, CancellationToken = cancellationToken },
                    async (i, ct) => sites[i] = await ReadSiteAsync(probe, live[i], ct).ConfigureAwait(false)).ConfigureAwait(false);
            }

            var now = clock.UtcNow;
            var advisories = await AdvisoriesAsync(sites, now, cancellationToken).ConfigureAwait(false);
            var latest = await LatestAsync(sites, now, cancellationToken).ConfigureAwait(false);
            var earlier = await EarlierKeysAsync(run, live.Select(h => h.Asset.Id).ToList(), cancellationToken).ConfigureAwait(false);
            await findings.PreloadAsync(
                ModuleCode, SubModuleCode, FindingType, live.Select(h => h.Asset), a => KeysToLoad(a, live, sites, earlier), cancellationToken).ConfigureAwait(false);

            var opened = 0;
            var resolved = 0;
            var found = 0;
            var notChecked = 0;
            var noData = 0;
            for (var i = 0; i < live.Count; i++)
            {
                var asset = live[i].Asset;
                if (sites[i] is not { } sightings)
                {
                    notChecked++; // the site did not answer: its earlier results stay
                    continue;
                }

                var seen = new HashSet<string>(StringComparer.Ordinal);
                var kept = new HashSet<string>(StringComparer.Ordinal);
                foreach (var version in GroupByVersion(sightings))
                {
                    if (advisories.GetValueOrDefault((version.Key.Code, version.Key.Version)) is not { } known)
                    {
                        noData++;
                        kept.Add(version.Key.Code); // not proven fixed: earlier findings of this library stay
                        continue;
                    }

                    var library = version.First().Library;
                    var report = new LibraryReport(library, version.Key.Version, version.ToList(), known, latest.GetValueOrDefault(library.Code));
                    if (LibraryRules.Evaluate(asset.Value, report) is not { } outcome)
                    {
                        continue;
                    }

                    opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, outcome.Key, outcome.Title, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                    seen.Add(outcome.Key);
                    found++;
                }

                // A version no longer on the site (updated or removed): resolved after two such scans.
                foreach (var key in earlier[asset.Id].Where(k => !seen.Contains(k) && !kept.Contains(LibraryRules.CodeOf(k))))
                {
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, key, cancellationToken).ConfigureAwait(false);
                }
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, found, watch, Notes(notChecked, noData));
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, live.Count - notChecked, live.Count, found, notChecked);
        }
    }

    /// <summary>
    /// The libraries one site loads: from the home page (script addresses, inline licence comments, Angular's marker) and
    /// from the first part of the site's own script files whose address names no version. Null when the site did not answer.
    /// </summary>
    private static async Task<IReadOnlyList<LibrarySighting>?> ReadSiteAsync(SafeHttpProbe probe, ScopeHost host, CancellationToken cancellationToken)
    {
        var name = host.Asset.Value;
        var page = await probe.FetchPageAsync(name, host.Addresses, cancellationToken).ConfigureAwait(false);
        if (page.Status is not (>= 200 and < 300) || page.Url is null)
        {
            return null;
        }

        var sightings = LibraryDetector.FromPage(page.Html).ToList();
        var toRead = new List<Uri>();
        foreach (var script in LibraryDetector.ScriptAddresses(page.Html, page.Url))
        {
            if (LibraryDetector.FromAddress(script) is { } sighting)
            {
                sightings.Add(sighting);
            }
            else if (toRead.Count < MaxOwnScripts && LibraryDetector.MayRead(script, name))
            {
                toRead.Add(script);
            }
        }

        // One file at a time per site; the probe paces every request.
        foreach (var script in toRead)
        {
            var head = await probe.FetchOnceAsync(name, host.Addresses, script.PathAndQuery, cancellationToken).ConfigureAwait(false);
            if (head.Status is >= 200 and < 300)
            {
                sightings.AddRange(LibraryDetector.FromText(head.Html, SightingSource.FileHeader, script));
            }
        }

        return sightings;
    }

    /// <summary>One group per library version; the clearest sightings (file address, then licence comment) first.</summary>
    private static IEnumerable<IGrouping<(string Code, string Version), LibrarySighting>> GroupByVersion(IEnumerable<LibrarySighting> sightings) =>
        sightings
            .OrderBy(s => s.Source)
            .GroupBy(s => (s.Library.Code, s.Version));

    /// <summary>OSV.dev's advisories for every library version found on any site (null = not readable now).</summary>
    private async Task<Dictionary<(string Code, string Version), IReadOnlyList<LibraryAdvisory>?>> AdvisoriesAsync(
        IEnumerable<IReadOnlyList<LibrarySighting>?> sites, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var result = new Dictionary<(string Code, string Version), IReadOnlyList<LibraryAdvisory>?>();
        foreach (var sighting in sites.OfType<IReadOnlyList<LibrarySighting>>().SelectMany(s => s).DistinctBy(s => (s.Library.Code, s.Version)))
        {
            result[(sighting.Library.Code, sighting.Version)] = await osv.AdvisoriesAsync(sighting.Library, sighting.Version, now, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>The latest release of every library found (absent when the npm registry did not answer).</summary>
    private async Task<Dictionary<string, string>> LatestAsync(IEnumerable<IReadOnlyList<LibrarySighting>?> sites, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var library in sites.OfType<IReadOnlyList<LibrarySighting>>().SelectMany(s => s).Select(s => s.Library).DistinctBy(l => l.Code))
        {
            if (await npm.LatestAsync(library, now, cancellationToken).ConfigureAwait(false) is { } version)
            {
                result[library.Code] = version;
            }
        }

        return result;
    }

    /// <summary>The keys of the open findings of these sites (to resolve versions that are gone).</summary>
    private async Task<ILookup<Guid, string>> EarlierKeysAsync(ScanRunContext run, List<Guid> assetIds, CancellationToken cancellationToken)
    {
        var organizationId = run.Job.OrganizationId;
        var rows = await db.Findings.AsNoTracking()
            .Where(f => f.OrganizationId == organizationId && f.ModuleCode == ModuleCode && f.SubModuleCode == SubModuleCode
                && f.Type == FindingType && f.Status != FindingStatus.Fixed && assetIds.Contains(f.AssetId))
            .Select(f => new { f.AssetId, f.Key })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.Where(r => r.Key.Length > 0).ToLookup(r => r.AssetId, r => r.Key);
    }

    /// <summary>The keys to load for a site: its open findings and every library version seen on it now.</summary>
    private static IEnumerable<string?> KeysToLoad(Asset asset, IReadOnlyList<ScopeHost> live, IReadOnlyList<LibrarySighting>?[] sites, ILookup<Guid, string> earlier)
    {
        var current = Enumerable.Range(0, live.Count)
            .Where(i => live[i].Asset.Id == asset.Id && sites[i] is not null)
            .SelectMany(i => sites[i]!)
            .Select(s => LibraryRules.Key(s.Library, s.Version));
        return earlier[asset.Id].Concat(current).Distinct(StringComparer.Ordinal);
    }

    private static string? Notes(int notChecked, int noData)
    {
        var notes = new List<string>();
        if (notChecked > 0)
        {
            notes.Add($"{NotCheckedCode}{notChecked}");
        }

        if (noData > 0)
        {
            notes.Add($"{UncheckedCode}{noData}");
        }

        return notes.Count > 0 ? string.Join(';', notes) : null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Library Scanner {Domain} – {Sites} of {Hosts} live sites checked, {Libraries} vulnerable or outdated libraries, {NotChecked} not checked")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int sites, int hosts, int libraries, int notChecked);
}