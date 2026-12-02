using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning.Discovery;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Http;
using SolvoSky.Easm.Infrastructure.Scanning.Rules;
using SolvoSky.Easm.Infrastructure.Scanning.Whois;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>A verified domain identifier to scan.</summary>
internal sealed record ScanTarget(Guid IdentifierId, string Domain);

/// <summary>State of one scan run shared by its sub-module scanners.</summary>
internal sealed class ScanRunContext(ScanJob job, IReadOnlyList<ScanTarget> targets)
{
    public ScanJob Job { get; } = job;

    public IReadOnlyList<ScanTarget> Targets { get; } = targets;

    public bool Partial { get; private set; }

    public string? PartialReason { get; private set; }

    public void MarkPartial(string reason)
    {
        Partial = true;
        PartialReason ??= reason;
    }
}

internal interface IModuleScanner
{
    string ModuleCode { get; }

    string SubModuleCode { get; }

    Task RunAsync(ScanRunContext run, CancellationToken cancellationToken);
}

/// <summary>
/// Subdomain Mapper (AssetScope). Per verified domain:
/// 1 discover candidate names passively (CT logs via crt.sh and Cert Spotter, the domain's own MX/NS records, the
///   identifier itself and www) – nothing touches the customer in this step. Identifiers may be registered domains
///   (hdfc.bank.in) or hosts below one (onlinesbi.sbi.bank.in); overlapping identifiers share one asset per host;
/// 2 detect wildcard DNS with two random labels;
/// 3 PROVE every candidate with both resolvers (<see cref="DnsVerifier"/>) – only proven names become assets;
/// 4 probe proven public hosts lightly over HTTP/HTTPS (pinned to the proven addresses);
/// 5 apply the rules and upsert one finding per subdomain; subdomains that stopped resolving become Inactive and
///   their findings are auto-resolved after two scans.
/// A name with an error or disagreement between resolvers is left exactly as it was (never added, never removed).
/// </summary>
internal sealed partial class SubdomainMapperScanner(
    EasmDbContext db,
    IEnumerable<ISubdomainSource> sources,
    IDnsOverHttps doh,
    FindingWriter findings,
    IClock clock,
    IOptions<ScanningOptions> options,
    ILogger<SubdomainMapperScanner> logger) : IModuleScanner
{
    private const string FindingType = "subdomain";
    private const int ResolveParallelism = 16;
    // Probes are still paced by HttpProbesPerSecond; the higher parallelism only stops slow or firewalled hosts
    // (8 s timeout each) from holding up the others.
    private const int ProbeParallelism = 32;

    public string ModuleCode => ScanModules.AssetScope;

    public string SubModuleCode => ScanModules.SubdomainMapper;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var dnsPacer = new Pacer(settings.SafeDnsRate);
        var verifier = new DnsVerifier(doh, dnsPacer);
        using var probe = settings.ProbeHttp ? new SafeHttpProbe(settings.SafeUserAgent, settings.SafeHttpRate) : null;

        // Several identifiers: the passive sources (crt.sh, Cert Spotter – the slowest part, often 1–2 minutes) of
        // the NEXT identifier already run while the current one is resolved, probed and saved. Only one identifier
        // ahead, so Cert Spotter is never asked for two domains at once (its rate limit).
        using var discoveryScope = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var targets = run.Targets.ToList();
        var discoveries = new Task<SourceResult[]>?[targets.Count];
        Task<SourceResult[]> Discovery(int index) =>
            discoveries[index] ??= DiscoverAfterAsync(index == 0 ? null : discoveries[index - 1], targets[index].Domain, settings.SafeMaxSubdomains, discoveryScope.Token);

        try
        {
            for (var i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                cancellationToken.ThrowIfCancellationRequested();
                var discovery = Discovery(i);
                if (i + 1 < targets.Count)
                {
                    _ = Discovery(i + 1);
                }

                await ScanTargetAsync(run, target, discovery, verifier, probe, settings.SafeDomainTimeout, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            await discoveryScope.CancelAsync().ConfigureAwait(false);
            foreach (var pending in discoveries.Where(d => d is { IsCompleted: false }))
            {
                try
                {
                    await pending!.ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is OperationCanceledException or HttpRequestException)
                {
                    // stopped on purpose (scan ended early); the result is no longer needed
                }
            }
        }
    }

    /// <summary>Asks every passive source for the domain once the previous identifier's sources are done.</summary>
    private async Task<SourceResult[]> DiscoverAfterAsync(Task<SourceResult[]>? previous, string root, int max, CancellationToken cancellationToken)
    {
        if (previous is not null)
        {
            try
            {
                await previous.ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is OperationCanceledException or HttpRequestException)
            {
                // the previous domain's result is handled by its own scan step
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return await Task.WhenAll(sources.Select(s => s.FindAsync(root, max, cancellationToken))).ConfigureAwait(false);
    }

    private async Task ScanTargetAsync(ScanRunContext run, ScanTarget target, Task<SourceResult[]> discovery, DnsVerifier verifier, SafeHttpProbe? probe, TimeSpan limit, CancellationToken cancellationToken)
    {
        using var domainTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        domainTimeout.CancelAfter(limit);
        try
        {
            await ScanDomainAsync(run, target, discovery, verifier, probe, domainTimeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            run.MarkPartial("domain_timeout");
            Step(run, "resolve", target.Domain, ScanStepStatus.Failed, 0, TimeSpan.Zero, "domain_timeout");
            LogDomainTimeout(logger, run.Job.Id, target.Domain);
        }

        run.Job.TargetDone();
        await db.SaveWithScanJobAsync(run.Job, cancellationToken).ConfigureAwait(false);
        db.ChangeTracker.Clear();
        db.Attach(run.Job);
    }

    private async Task ScanDomainAsync(ScanRunContext run, ScanTarget target, Task<SourceResult[]> discovery, DnsVerifier verifier, SafeHttpProbe? probe, CancellationToken cancellationToken)
    {
        var root = target.Domain;
        var max = options.Value.SafeMaxSubdomains;
        var now = clock.UtcNow;

        // Known names of this domain are always re-checked, so a host that disappeared becomes Inactive.
        var known = await db.Assets
            .Where(a => a.RootDomain == root && a.Kind == AssetKind.Subdomain)
            .ToDictionaryAsync(a => a.Value, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);
        var baseline = known.Count == 0;

        // 1 Discover.
        var watch = Stopwatch.StartNew();
        var candidates = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        void Add(string name, string source)
        {
            if (!candidates.TryGetValue(name, out var set))
            {
                if (candidates.Count >= max)
                {
                    return;
                }

                candidates[name] = set = new HashSet<string>(StringComparer.Ordinal);
            }

            set.Add(source);
        }

        // The identifier itself is a host too (a subdomain identifier such as onlinesbi.sbi.bank.in is often the
        // only interesting name): always checked first, so the cap can never drop it.
        Add(root, "identifier");
        foreach (var name in known.Keys)
        {
            Add(name, "known");
        }

        var dnsNames = await DnsCandidatesAsync(verifier, root, cancellationToken).ConfigureAwait(false);
        foreach (var name in dnsNames)
        {
            Add(name, "dns");
        }

        foreach (var result in await discovery.WaitAsync(cancellationToken).ConfigureAwait(false))
        {
            Step(run, "discover:" + result.Source, root, result.Failed ? ScanStepStatus.Failed : ScanStepStatus.Succeeded, result.Names.Count, watch.Elapsed, result.ErrorCode);
            if (result.Failed && !result.Optional)
            {
                run.MarkPartial("source_" + result.ErrorCode);
            }

            foreach (var name in result.Names)
            {
                Add(name, result.Source);
            }
        }

        // Common host names last, so real source hints always fit under the cap first.
        if (options.Value.CommonNames)
        {
            foreach (var label in CommonHostNames.Labels)
            {
                Add(label + "." + root, CommonHostNames.Source);
            }
        }

        if (candidates.Count >= max)
        {
            run.MarkPartial("subdomain_limit_reached");
        }

        // 2 Wildcard DNS.
        var wildcard = await DetectWildcardAsync(verifier, root, cancellationToken).ConfigureAwait(false);

        // 3 Prove.
        watch.Restart();
        var resolutions = new System.Collections.Concurrent.ConcurrentDictionary<string, Resolution>(StringComparer.Ordinal);
        await Parallel.ForEachAsync(
            candidates.Keys,
            new ParallelOptions { MaxDegreeOfParallelism = ResolveParallelism, CancellationToken = cancellationToken },
            async (name, token) => resolutions[name] = await verifier.ResolveAsync(name, token).ConfigureAwait(false)).ConfigureAwait(false);

        var proven = resolutions.Count(r => r.Value.Kind is ResolutionKind.Resolved or ResolutionKind.Dangling);
        var unconfirmed = resolutions.Count(r => r.Value.Kind == ResolutionKind.Unconfirmed);
        Step(run, "resolve", root, ScanStepStatus.Succeeded, proven, watch.Elapsed, unconfirmed > 0 ? $"unconfirmed_{unconfirmed}" : null);
        if (unconfirmed > 0 && unconfirmed * 10 > Math.Max(1, resolutions.Count))
        {
            run.MarkPartial("dns_unconfirmed"); // more than 10 % could not be proven either way
        }

        // 4 Update assets.
        // Overlapping identifiers (hdfc.bank.in and netbanking.hdfc.bank.in) find the same hosts: a host stored
        // under another identifier is the same asset (one row per organisation and name), never a second one.
        var newlyProven = resolutions
            .Where(r => r.Value.Kind is ResolutionKind.Resolved or ResolutionKind.Dangling && !known.ContainsKey(r.Key))
            .Select(r => r.Key)
            .ToList();
        var elsewhere = newlyProven.Count == 0
            ? new Dictionary<string, Asset>(StringComparer.Ordinal)
            : await db.Assets
                .Where(a => a.Kind == AssetKind.Subdomain && newlyProven.Contains(a.Value))
                .ToDictionaryAsync(a => a.Value, StringComparer.Ordinal, cancellationToken)
                .ConfigureAwait(false);

        var seen = new List<Asset>();
        var gone = new List<Asset>();
        var newAssets = 0;
        foreach (var (name, resolution) in resolutions)
        {
            known.TryGetValue(name, out var asset);
            switch (resolution.Kind)
            {
                case ResolutionKind.Resolved when asset is null
                    && candidates[name].All(s => s == CommonHostNames.Source)
                    && IsWildcardMatch(resolution, wildcard):
                    break; // a guessed name answered by wildcard DNS is not a real host

                case ResolutionKind.Resolved or ResolutionKind.Dangling:
                    if (asset is null && elsewhere.TryGetValue(name, out var shared))
                    {
                        asset = shared;
                    }

                    if (asset is null)
                    {
                        asset = Asset.Discover(run.Job.OrganizationId, AssetKind.Subdomain, name, root, target.IdentifierId, baseline, now);
                        db.Assets.Add(asset);
                        newAssets++;
                    }

                    var addresses = resolution.Addresses.Select(a => a.ToString()).ToList();
                    asset.ObserveResolved(
                        candidates[name].Where(s => s != "known"),
                        addresses,
                        resolution.CnameChain,
                        name != root && IsWildcardMatch(resolution, wildcard),
                        resolution.Kind == ResolutionKind.Dangling,
                        resolution.Addresses.Any(a => !IpRanges.IsPublic(a)),
                        now);
                    seen.Add(asset);
                    break;

                case ResolutionKind.NotFound when asset is not null:
                    asset.ObserveMissing(now);
                    gone.Add(asset);
                    break;
            }
        }

        // 5 Probe (public, non-wildcard, non-dangling hosts only).
        if (probe is not null)
        {
            watch.Restart();
            var probed = 0;
            await Parallel.ForEachAsync(
                seen,
                new ParallelOptions { MaxDegreeOfParallelism = ProbeParallelism, CancellationToken = cancellationToken },
                async (asset, token) =>
                {
                    var addresses = resolutions[asset.Value].Addresses;
                    if (asset.IsWildcard || asset.DanglingCname || !addresses.Any(IpRanges.IsPublic))
                    {
                        lock (asset)
                        {
                            asset.ClearProbe(asset.IsWildcard ? "wildcard" : asset.DanglingCname ? "dangling_cname" : "no_public_address", now);
                        }

                        return;
                    }

                    var result = await probe.ProbeAsync(asset.Value, addresses, token).ConfigureAwait(false);
                    lock (asset)
                    {
                        asset.RecordProbe(result.HttpStatus, result.HttpsStatus, result.HttpsRedirect, result.Title, result.Server, result.Error, clock.UtcNow);
                    }

                    Interlocked.Increment(ref probed);
                }).ConfigureAwait(false);
            Step(run, "probe", root, ScanStepStatus.Succeeded, probed, watch.Elapsed, null);
        }

        // 6 Findings: one per subdomain, the worst rule decides (existing findings loaded in one query).
        await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, seen.Concat(gone), cancellationToken).ConfigureAwait(false);
        var opened = 0;
        var resolved = 0;
        foreach (var asset in seen)
        {
            opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, asset.Value, SubdomainRules.Evaluate(asset), cancellationToken).ConfigureAwait(false);
        }

        foreach (var asset in gone)
        {
            resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, cancellationToken).ConfigureAwait(false);
        }

        run.Job.Count(newAssets, opened, resolved);
        LogDomainDone(logger, run.Job.Id, root, candidates.Count, seen.Count, unconfirmed);
    }

    /// <summary>Apex, www and the domain's own MX / NS hosts that lie inside it (both resolvers must return them).</summary>
    private static async Task<IReadOnlyList<string>> DnsCandidatesAsync(DnsVerifier verifier, string root, CancellationToken cancellationToken)
    {
        var names = new List<string> { "www." + root };
        foreach (var type in new[] { DnsRecordType.MX, DnsRecordType.NS })
        {
            foreach (var host in await verifier.LookupNamesAsync(root, type, cancellationToken).ConfigureAwait(false))
            {
                if (CandidateNames.TryNormalize(host, root, out var name))
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    private sealed record Wildcard(HashSet<string> Addresses, IReadOnlyList<string> CnameChain);

    /// <summary>Two random labels that both resolve (on both resolvers) prove wildcard DNS for the domain.</summary>
    private static async Task<Wildcard?> DetectWildcardAsync(DnsVerifier verifier, string root, CancellationToken cancellationToken)
    {
        var first = await verifier.ResolveAsync(RandomLabel() + "." + root, cancellationToken).ConfigureAwait(false);
        if (first.Kind != ResolutionKind.Resolved)
        {
            return null;
        }

        var second = await verifier.ResolveAsync(RandomLabel() + "." + root, cancellationToken).ConfigureAwait(false);
        if (second.Kind != ResolutionKind.Resolved)
        {
            return null;
        }

        var addresses = first.Addresses.Concat(second.Addresses).Select(a => a.ToString()).ToHashSet(StringComparer.Ordinal);
        return new Wildcard(addresses, first.CnameChain);
    }

    private static bool IsWildcardMatch(Resolution resolution, Wildcard? wildcard)
    {
        if (wildcard is null || resolution.Kind != ResolutionKind.Resolved)
        {
            return false;
        }

        if (resolution.CnameChain.Count > 0 && wildcard.CnameChain.Count > 0)
        {
            return string.Equals(resolution.CnameChain[^1], wildcard.CnameChain[^1], StringComparison.Ordinal);
        }

        return resolution.Addresses.Count > 0 && resolution.Addresses.All(a => wildcard.Addresses.Contains(a.ToString()));
    }

    private static string RandomLabel() => "ssd-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));

    private void Step(ScanRunContext run, string step, string target, ScanStepStatus status, int items, TimeSpan duration, string? error) =>
        db.ScanSteps.Add(ScanStep.Record(run.Job, step, target, status, items, duration, error));

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: {Domain} – {Candidates} candidates, {Proven} proven, {Unconfirmed} unconfirmed")]
    private static partial void LogDomainDone(ILogger logger, Guid scanId, string domain, int candidates, int proven, int unconfirmed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan {ScanId}: {Domain} hit the per-domain time limit; saved what was proven")]
    private static partial void LogDomainTimeout(ILogger logger, Guid scanId, string domain);
}

/// <summary>
/// WHOIS WatchGuard (AssetScope). One lookup per verified domain from the authoritative registry (RDAP, port-43
/// fallback). A lookup newer than 12 hours is reused for Auto/Onboarding scans; the rules are always re-applied
/// because remaining days change daily. "Not registered" is only concluded when the registry says so AND both
/// resolvers confirm the domain has no delegation.
/// </summary>
internal sealed partial class WhoisWatchGuardScanner(
    EasmDbContext db,
    IWhoisLookup whois,
    IDnsOverHttps doh,
    FindingWriter findings,
    IClock clock,
    ILogger<WhoisWatchGuardScanner> logger) : IModuleScanner
{
    private const string FindingType = "domain-registration";
    private static readonly TimeSpan ReuseFor = TimeSpan.FromHours(12);

    public string ModuleCode => ScanModules.AssetScope;

    public string SubModuleCode => ScanModules.WhoisWatchGuard;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        using var pacer = new Pacer(5);
        var verifier = new DnsVerifier(doh, pacer);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ScanDomainAsync(run, target, verifier, cancellationToken).ConfigureAwait(false);
            run.Job.TargetDone();
            await db.SaveWithScanJobAsync(run.Job, cancellationToken).ConfigureAwait(false);
            db.ChangeTracker.Clear();
            db.Attach(run.Job);
        }
    }

    private async Task ScanDomainAsync(ScanRunContext run, ScanTarget target, DnsVerifier verifier, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var domain = target.Domain;
        var watch = Stopwatch.StartNew();

        var asset = await db.Assets.SingleOrDefaultAsync(a => a.Kind == AssetKind.Domain && a.Value == domain, cancellationToken).ConfigureAwait(false);
        var newAsset = asset is null;
        if (asset is null)
        {
            asset = Asset.Discover(run.Job.OrganizationId, AssetKind.Domain, domain, domain, target.IdentifierId, baseline: true, now);
            db.Assets.Add(asset);
        }

        var record = await db.WhoisRecords.SingleOrDefaultAsync(w => w.AssetId == asset.Id, cancellationToken).ConfigureAwait(false);
        var reuse = record is not null && run.Job.Trigger != ScanTrigger.Manual && now - record.FetchedAt < ReuseFor;

        RuleResult rule;
        if (reuse)
        {
            rule = WhoisRules.Evaluate(record!, record!.RemainingDays(IstCalendar.Today(clock), IstCalendar.Offset), now);
            Step(run, domain, ScanStepStatus.Skipped, 0, watch.Elapsed, "reused_recent_lookup");
        }
        else
        {
            var result = await whois.LookupAsync(domain, cancellationToken).ConfigureAwait(false);
            switch (result.Outcome)
            {
                case WhoisOutcome.Found when result.Snapshot is not null:
                    if (record is null)
                    {
                        record = WhoisRecord.Create(run.Job.OrganizationId, asset.Id, domain);
                        db.WhoisRecords.Add(record);
                    }

                    record.Apply(result.Snapshot, now);
                    rule = WhoisRules.Evaluate(record, record.RemainingDays(IstCalendar.Today(clock), IstCalendar.Offset), now);
                    Step(run, domain, ScanStepStatus.Succeeded, 1, watch.Elapsed, null);
                    break;

                case WhoisOutcome.NotFound:
                    // Proof needs a second, independent signal: no delegation in DNS on both resolvers.
                    var nameServers = await verifier.LookupNamesAsync(domain, DnsRecordType.NS, cancellationToken).ConfigureAwait(false);
                    var apex = await verifier.ResolveAsync(domain, cancellationToken).ConfigureAwait(false);
                    if (nameServers.Count == 0 && apex.Kind == ResolutionKind.NotFound)
                    {
                        rule = WhoisRules.NotRegistered();
                        Step(run, domain, ScanStepStatus.Succeeded, 1, watch.Elapsed, "not_registered");
                    }
                    else
                    {
                        run.MarkPartial("registry_dns_disagree");
                        Step(run, domain, ScanStepStatus.Failed, 0, watch.Elapsed, "registry_dns_disagree");
                        return;
                    }

                    break;

                default:
                    // No authoritative answer: keep the previous data and finding exactly as they are.
                    run.MarkPartial(result.ErrorCode ?? "whois_unavailable");
                    Step(run, domain, ScanStepStatus.Failed, 0, watch.Elapsed, result.ErrorCode);
                    LogUnavailable(logger, run.Job.Id, domain, result.ErrorCode ?? "unknown");
                    return;
            }
        }

        var opened = await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, domain, rule, cancellationToken).ConfigureAwait(false);
        run.Job.Count(newAsset ? 1 : 0, opened, 0);
    }

    private void Step(ScanRunContext run, string target, ScanStepStatus status, int items, TimeSpan duration, string? error) =>
        db.ScanSteps.Add(ScanStep.Record(run.Job, "whois", target, status, items, duration, error));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan {ScanId}: no authoritative registration data for {Domain} ({Code}); previous data kept")]
    private static partial void LogUnavailable(ILogger logger, Guid scanId, string domain, string code);
}
