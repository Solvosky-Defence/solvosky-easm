using System.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.Waflyzer;

/// <summary>
/// SurfaceWatch › WAFlyzer: whether a web application firewall protects each live web site of a verified domain or
/// subdomain. Per site: one normal GET of the home page and – unless <c>Scanning:WafProbe</c> is off – one GET of the
/// home page with harmless attack-like text in an unused query parameter (<see cref="WafRules.ProbePath"/>). Same safe
/// fetch as the other SurfaceWatch checks: pinned public addresses, ports 80/443, no redirects followed, no cookies
/// sent, 64 KB. Vendors are read from headers, cookie names, the CNAME chain and the address (Cloudflare). It runs
/// last in SurfaceWatch, so a firewall that starts blocking the scanner after the test cannot hide other results.
/// One finding per site; a site that cannot be judged now keeps its last result.
/// </summary>
internal sealed partial class WaflyzerScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<WaflyzerScanner> logger) : IModuleScanner
{
    private const string FindingType = "waf";
    private const int FetchParallelism = 8;

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    public string ModuleCode => ScanModules.SurfaceWatch;

    public string SubModuleCode => ScanModules.Waflyzer;

    /// <summary>Web sites by name (domains and subdomains).</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

    private sealed record Seen(PageResult Baseline, PageResult? Probe);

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

            var seen = new Seen[live.Count];
            using (var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate))
            {
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, live.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = FetchParallelism, CancellationToken = cancellationToken },
                    async (i, ct) =>
                    {
                        // One host at a time per task: the normal request first, then the test request.
                        var baseline = await probe.FetchOnceAsync(live[i].Asset.Value, live[i].Addresses, "/", ct).ConfigureAwait(false);
                        var test = settings.WafProbe && WafRules.IsComparable(baseline)
                            ? await probe.FetchOnceAsync(live[i].Asset.Value, live[i].Addresses, WafRules.ProbePath, ct).ConfigureAwait(false)
                            : null;
                        seen[i] = new Seen(baseline, test);
                    }).ConfigureAwait(false);
            }

            await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, live.Select(h => h.Asset), cancellationToken).ConfigureAwait(false);
            var opened = 0;
            var checkedSites = 0;
            var notChecked = 0;
            var withoutWaf = 0;
            for (var i = 0; i < live.Count; i++)
            {
                var host = live[i];
                var passive = new List<EdgeSighting>(WafSignatures.FromResponse(seen[i].Baseline));
                passive.AddRange(WafSignatures.FromCnames(host.CnameChain));
                if (host.Addresses.Any(EdgeNetworks.IsEdgeAddress))
                {
                    passive.Add(new EdgeSighting("Cloudflare", EdgeKind.Waf, "address in Cloudflare's network"));
                }

                var outcome = WafRules.Evaluate(host.Asset.Value, passive, seen[i].Baseline, seen[i].Probe);
                if (outcome is null)
                {
                    // No answer, or a server error without any firewall marker: keep the last result.
                    notChecked++;
                    continue;
                }

                checkedSites++;
                if (outcome.Waf == WafRules.NotDetected)
                {
                    withoutWaf++;
                }

                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, host.Asset, key: null, host.Asset.Value, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                await HostScope.RecordAsync(db, observations, host.Asset, SubModuleCode, new { outcome.Waf, outcome.Blocking }, cancellationToken).ConfigureAwait(false);
            }

            // A site is never "resolved" here: every checked site keeps exactly one row that is updated in place.
            run.Job.Count(0, opened, 0);
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, checkedSites, watch, notChecked > 0 ? $"{NotCheckedCode}{notChecked}" : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, checkedSites, live.Count, withoutWaf, notChecked);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: WAFlyzer {Domain} – {Sites} of {Hosts} live sites checked, {WithoutWaf} without a firewall, {NotChecked} not checked")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int sites, int hosts, int withoutWaf, int notChecked);
}