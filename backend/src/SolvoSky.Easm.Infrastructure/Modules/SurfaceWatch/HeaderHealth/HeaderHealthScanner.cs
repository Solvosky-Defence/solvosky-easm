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

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.HeaderHealth;

/// <summary>
/// SurfaceWatch › Header Health: the HTTP security headers of each live web site of a verified domain or subdomain.
/// One read-only GET of the home page per site (HTTPS first, same-host redirects only, pinned to the addresses both
/// resolvers proved, size-capped, no cookies sent) – the same safe fetch as Tech Stack. One finding per site and
/// missing or weak header; a site with nothing to fix gets one "all headers set" row. Headers that are fixed later
/// resolve on their own; a site that is unreachable or answers with an error keeps its last result.
/// </summary>
internal sealed partial class HeaderHealthScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<HeaderHealthScanner> logger) : IModuleScanner
{
    private const string FindingType = "header";
    private const int FetchParallelism = 8;

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    public string ModuleCode => ScanModules.SurfaceWatch;

    public string SubModuleCode => ScanModules.HeaderHealth;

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

            var pages = new PageResult[live.Count];
            using (var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate))
            {
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, live.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = FetchParallelism, CancellationToken = cancellationToken },
                    async (i, ct) => pages[i] = await probe.FetchPageAsync(live[i].Asset.Value, live[i].Addresses, ct).ConfigureAwait(false)).ConfigureAwait(false);
            }

            // Earlier findings of these sites, to resolve headers that are fixed now.
            var assetIds = live.Select(h => h.Asset.Id).ToList();
            var earlier = await db.Findings
                .Where(f => f.ModuleCode == ModuleCode && f.SubModuleCode == SubModuleCode && assetIds.Contains(f.AssetId))
                .Select(f => new { f.AssetId, f.Key })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, live.Select(h => h.Asset), _ => HeaderRules.AllKeys, cancellationToken).ConfigureAwait(false);

            var opened = 0;
            var resolved = 0;
            var analysed = 0;
            var notChecked = new SortedDictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < live.Count; i++)
            {
                var asset = live[i].Asset;
                var report = HeaderRules.Evaluate(asset.Value, pages[i]);
                if (!report.Evaluated)
                {
                    // Unreachable, blocked (bot protection / login), error page or redirect to another host: the headers
                    // seen are not the site's own, so the last real result is kept. Counted so the scan shows it.
                    var reason = report.SkipReason ?? "unreachable";
                    notChecked[reason] = notChecked.GetValueOrDefault(reason) + 1;
                    continue;
                }

                analysed++;
                var current = new HashSet<string>(StringComparer.Ordinal);
                foreach (var outcome in HeaderRules.Outcomes(report))
                {
                    current.Add(outcome.Key);
                    opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, outcome.Key, outcome.Title, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                }

                foreach (var key in earlier.Where(e => e.AssetId == asset.Id && !current.Contains(e.Key)).Select(e => e.Key).Distinct(StringComparer.Ordinal))
                {
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, key, cancellationToken).ConfigureAwait(false);
                }

                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { grade = report.Grade, issues = report.Issues.Select(x => x.Key).ToList() }, cancellationToken).ConfigureAwait(false);
            }

            run.Job.Count(0, opened, resolved);
            var skipped = notChecked.Values.Sum();
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, analysed, watch, skipped > 0 ? $"{NotCheckedCode}{skipped}" : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, analysed, live.Count);
            if (skipped > 0)
            {
                LogNotChecked(logger, run.Job.Id, target.Value, skipped, string.Join(", ", notChecked.Select(r => $"{r.Key}={r.Value}")));
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Header Health {Domain} – {Analysed} of {Hosts} live sites analysed")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int analysed, int hosts);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Header Health {Domain} – {Skipped} sites not checked, earlier results kept ({Reasons})")]
    private static partial void LogNotChecked(ILogger logger, Guid scanId, string domain, int skipped, string reasons);
}