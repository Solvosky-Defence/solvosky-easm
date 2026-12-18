using System.Diagnostics;
using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper.Discovery;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.SubdomainMapper;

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
    AssetObservationWriter observations,
    IClock clock,
    IOptions<ScanningOptions> options,
    ILogger<SubdomainMapperScanner> logger) : IModuleScanner
{
    private const string FindingType = "subdomain";
    private const string ObservationKind = "subdomain";
    private const int ResolveParallelism = 16;
    // Probes are still paced by HttpProbesPerSecond; the higher parallelism only stops slow or firewalled hosts
    // (8 s timeout each) from holding up the others.
    private const int ProbeParallelism = 32;

    public string ModuleCode => ScanModules.AssetScope;

    public string SubModuleCode => ScanModules.SubdomainMapper;

    /// <summary>Domains and subdomains only: the inventory is built from the names below them (IP addresses are InfraSight's).</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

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

        var certificateHints = new Dictionary<string, CertificateHint>(StringComparer.Ordinal);
        foreach (var result in await discovery.WaitAsync(cancellationToken).ConfigureAwait(false))
        {
            CertificateHints.Merge(certificateHints, result.Certificates);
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

        var proven = resolutions.Count(r => IsHost(r.Key, root, r.Value));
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
            .Where(r => IsHost(r.Key, root, r.Value) && !known.ContainsKey(r.Key))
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
        var before = new Dictionary<Guid, string>(); // change history: what each existing asset looked like before
        foreach (var (name, resolution) in resolutions)
        {
            known.TryGetValue(name, out var asset);
            switch (resolution.Kind)
            {
                // Real hosts only: a name that resolves only because the domain answers every name (wildcard DNS)
                // proves nothing about that host, whichever source suggested it. New ones are not added; known ones
                // are treated as gone, so they turn Inactive and their findings resolve automatically.
                // The name "exists" but has no address at all (DNS answers NOERROR with no A/AAAA record – some
                // DNS servers answer that way for every name, and guessed common names then all "exist"). Nothing
                // runs there, so it is not a host: new ones are not added, known ones are treated as gone.
                case ResolutionKind.Resolved when !IsHost(name, root, resolution):
                    if (asset is not null)
                    {
                        before.TryAdd(asset.Id, Snapshot(asset));
                        asset.ObserveMissing(now);
                        gone.Add(asset);
                    }

                    break;

                case ResolutionKind.Resolved when name != root && IsWildcardMatch(resolution, wildcard):
                    if (asset is not null)
                    {
                        before.TryAdd(asset.Id, Snapshot(asset));
                        asset.ObserveMissing(now);
                        gone.Add(asset);
                    }

                    break;

                case ResolutionKind.Resolved or ResolutionKind.Dangling:
                    if (asset is null && elsewhere.TryGetValue(name, out var shared))
                    {
                        asset = shared;
                    }

                    if (asset is not null)
                    {
                        before.TryAdd(asset.Id, Snapshot(asset));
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
                    before.TryAdd(asset.Id, Snapshot(asset));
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
                        asset.RecordCertificate(result.CertificateIssuer, result.CertificateExpiresAt);
                    }

                    Interlocked.Increment(ref probed);
                }).ConfigureAwait(false);
            Step(run, "probe", root, ScanStepStatus.Succeeded, probed, watch.Elapsed, null);
        }

        // "Issued by" for hosts whose own certificate could not be read (no HTTPS answer): the issuer of the newest
        // certificate the CT logs list for the name, or for a wildcard certificate of its parent. A live certificate
        // seen by the probe always takes precedence (it is recorded first and kept).
        foreach (var asset in seen)
        {
            if (asset.TlsIssuer is null && CertificateHints.For(certificateHints, asset.Value) is { } hint)
            {
                asset.RecordCertificate(hint.Issuer, hint.NotAfter);
            }
        }

        // Change history: one row per asset whose DNS or web answer changed (and one for each new asset).
        foreach (var asset in seen.Concat(gone).DistinctBy(a => a.Id))
        {
            observations.Record(asset, ObservationKind, before.GetValueOrDefault(asset.Id), Snapshot(asset));
        }

        // 6 Findings: one per subdomain, the worst rule decides (existing findings loaded in one query).
        await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, seen.Concat(gone), cancellationToken).ConfigureAwait(false);
        var opened = 0;
        var resolved = 0;
        // Only running hosts get a finding (resolving now and answering on HTTP or HTTPS). A host that resolves but
        // does not answer stays an asset (other modules still use it) and its earlier finding resolves like a gone one.
        foreach (var asset in seen)
        {
            if (probe is null || IsRunning(asset))
            {
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, asset.Value, SubdomainRules.Evaluate(asset), cancellationToken).ConfigureAwait(false);
            }
            else
            {
                resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, cancellationToken).ConfigureAwait(false);
            }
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

    /// <summary>
    /// A proven host: both resolvers return at least one address for it, or it is a dangling CNAME (takeover risk).
    /// "Exists without any address" (NOERROR/NODATA) is not a host – except the identifier itself, which is always
    /// shown.
    /// </summary>
    internal static bool IsHost(string name, string root, Resolution resolution) => resolution.Kind switch
    {
        ResolutionKind.Dangling => true,
        ResolutionKind.Resolved => resolution.Addresses.Count > 0 || string.Equals(name, root, StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>A running host: our own probe got an HTTP or HTTPS answer from it (any status code).</summary>
    internal static bool IsRunning(Asset asset) => asset.HttpStatus is not null || asset.HttpsStatus is not null;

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

    /// <summary>Observed values of a subdomain for the change history (no timestamps, no counters).</summary>
    internal static string Snapshot(Asset asset) => AssetObservationWriter.Snapshot(new
    {
        resolving = asset.State != AssetState.Inactive,
        addresses = asset.Addresses,
        cname = asset.CnameChain,
        wildcard = asset.IsWildcard,
        danglingCname = asset.DanglingCname,
        nonPublicAddress = asset.HasNonPublicAddress,
        http = asset.HttpStatus,
        https = asset.HttpsStatus,
        httpsRedirect = asset.HttpsRedirect,
        title = asset.HttpTitle,
        server = asset.HttpServer,
        probeError = asset.ProbeError,
        tlsIssuer = asset.TlsIssuer,
    });

    private static string RandomLabel() => "ssd-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));

    private void Step(ScanRunContext run, string step, string target, ScanStepStatus status, int items, TimeSpan duration, string? error) =>
        db.ScanSteps.Add(ScanStep.Record(run.Job, step, target, status, items, duration, error));

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: {Domain} – {Candidates} candidates, {Proven} proven, {Unconfirmed} unconfirmed")]
    private static partial void LogDomainDone(ILogger logger, Guid scanId, string domain, int candidates, int proven, int unconfirmed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan {ScanId}: {Domain} hit the per-domain time limit; saved what was proven")]
    private static partial void LogDomainTimeout(ILogger logger, Guid scanId, string domain);
}