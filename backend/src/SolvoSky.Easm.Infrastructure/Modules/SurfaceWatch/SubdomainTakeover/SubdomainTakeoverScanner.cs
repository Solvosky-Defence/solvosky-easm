using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.SubdomainTakeover;

/// <summary>
/// SurfaceWatch › Subdomain Takeover: hosts of a verified domain whose CNAME points outside the organisation's domain
/// to a resource that no longer exists or is unclaimed. Each host AssetScope found is resolved again on both resolvers.
/// A CNAME target that does not exist (both agree) is dangling; for a provider where anyone can create that name again
/// (Azure, Elastic Beanstalk), or when the target's own domain does not exist, it is a takeover. A target that still
/// resolves at a known provider gets one read-only GET of the home page (pinned public addresses, no redirects, 64 KB):
/// the provider's "no such resource" page means it can be claimed. One finding per host with an external CNAME.
/// A host whose CNAME is gone resolves on its own; an unconfirmed DNS answer or a page that could not be read keeps
/// the last result.
/// </summary>
internal sealed partial class SubdomainTakeoverScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<SubdomainTakeoverScanner> logger) : IModuleScanner
{
    private const string FindingType = "takeover";
    private const int FetchParallelism = 8;

    /// <summary>Scan step note "sites_not_checked_{count}" (the CPanel shows it in plain words).</summary>
    public const string NotCheckedCode = "sites_not_checked_";

    public string ModuleCode => ScanModules.SurfaceWatch;

    public string SubModuleCode => ScanModules.SubdomainTakeover;

    /// <summary>Host names (domains and subdomains): a CNAME belongs to a name.</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

    private sealed record Checked(Asset Asset, Resolution Resolution, IReadOnlyList<string> External);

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
            var root = target.Domain;

            // Every host AssetScope knows (not only web sites): a dangling CNAME serves nothing.
            var hosts = await HostScope.HostsAsync(db, run, target, webOnly: false, settings.SafeSurfaceWatchMaxHosts, clock.UtcNow, cancellationToken).ConfigureAwait(false);
            var resolutions = new Resolution[hosts.Count];
            await Parallel.ForEachAsync(
                Enumerable.Range(0, hosts.Count),
                new ParallelOptions { MaxDegreeOfParallelism = HostScope.ResolveParallelism, CancellationToken = cancellationToken },
                async (i, ct) =>
                {
                    resolutions[i] = await dns.ResolveAsync(hosts[i].Value, ct).ConfigureAwait(false);
                }).ConfigureAwait(false);
            var seen = hosts.Select((host, i) => new Checked(host, resolutions[i], TakeoverRules.ExternalTargets(resolutions[i].CnameChain, root))).ToList();
            var notChecked = 0;

            // Pages of resolving hosts at a provider with a "no such resource" page.
            var candidates = seen
                .Where(s => s.Resolution.Kind == ResolutionKind.Resolved && s.External.Count > 0
                    && TakeoverProviders.Find(s.External) is { Provider.Fingerprints.Count: > 0 }
                    && s.Resolution.Addresses.Any(IpRanges.IsPublic))
                .ToList();
            var pages = new Dictionary<Guid, PageResult>();
            if (candidates.Count > 0)
            {
                var fetched = new PageResult[candidates.Count];
                using (var probe = new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate))
                {
                    await Parallel.ForEachAsync(
                        Enumerable.Range(0, candidates.Count),
                        new ParallelOptions { MaxDegreeOfParallelism = FetchParallelism, CancellationToken = cancellationToken },
                        async (i, ct) =>
                        {
                            fetched[i] = await probe.FetchOnceAsync(candidates[i].Asset.Value, candidates[i].Resolution.Addresses, "/", ct).ConfigureAwait(false);
                        }).ConfigureAwait(false);
                }

                for (var i = 0; i < candidates.Count; i++)
                {
                    pages[candidates[i].Asset.Id] = fetched[i];
                }
            }

            await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, seen.Select(s => s.Asset), cancellationToken).ConfigureAwait(false);
            var opened = 0;
            var resolved = 0;
            var monitored = 0;
            var vulnerable = 0;
            foreach (var (asset, resolution, external) in seen)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (resolution.Kind == ResolutionKind.Unconfirmed)
                {
                    // Errors or disagreement between the resolvers: nothing may be concluded – keep the last result.
                    notChecked++;
                    continue;
                }

                var dangling = resolution.Kind == ResolutionKind.Dangling;
                if (resolution.Kind == ResolutionKind.NotFound || external.Count == 0)
                {
                    // The name is gone, or its CNAME no longer leaves the organisation's domain: an earlier finding
                    // resolves after two such scans.
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                var unclaimed = false;
                if (pages.TryGetValue(asset.Id, out var page))
                {
                    if (page.Status is null)
                    {
                        // The provider did not answer: whether the resource is claimed is unknown – keep the last result.
                        notChecked++;
                        continue;
                    }

                    unclaimed = TakeoverProviders.Find(external)!.Value.Provider.IsUnclaimedPage(page.Html);
                }

                string? unregistered = null;
                if (dangling && TakeoverProviders.Find(external) is not { Provider.NxDomain: true })
                {
                    unregistered = await MissingParentAsync(dns, external[^1], cancellationToken).ConfigureAwait(false);
                }

                monitored++;
                var outcome = TakeoverRules.Evaluate(new TakeoverObservation(asset.Value, resolution.CnameChain, dangling, unregistered, unclaimed), root);
                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { cname = external[^1], outcome.State }, cancellationToken).ConfigureAwait(false);
                if (outcome.State == TakeoverRules.Safe)
                {
                    // Safe: checked, but only unsafe hosts are listed – an earlier finding for it resolves.
                    resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                vulnerable++;
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, asset.Value, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, monitored, watch, notChecked > 0 ? $"{NotCheckedCode}{notChecked}" : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, hosts.Count, monitored, vulnerable, notChecked);
        }
    }

    /// <summary>
    /// The first parent domain of a dangling target that does not exist on both resolvers (its registrable domain is
    /// free or expired), or null when every parent exists or an answer is not proven.
    /// </summary>
    private static async Task<string?> MissingParentAsync(DnsVerifier dns, string target, CancellationToken cancellationToken)
    {
        foreach (var parent in TakeoverRules.ParentDomains(target))
        {
            var answer = await dns.ResolveAsync(parent, cancellationToken).ConfigureAwait(false);
            switch (answer.Kind)
            {
                case ResolutionKind.NotFound:
                    return parent;
                case ResolutionKind.Unconfirmed:
                    return null;
            }
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Subdomain Takeover {Domain} – {Hosts} hosts checked, {Monitored} external CNAMEs, {Vulnerable} dangling or vulnerable, {NotChecked} not checked")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int hosts, int monitored, int vulnerable, int notChecked);
}