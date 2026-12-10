using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Modules.RepuTrac.IpReputation;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.RepuTrac.DomainReputation;

/// <summary>
/// RepuTrac › Domain Reputation: whether each verified domain or subdomain is listed as a spam, phishing, malware or
/// botnet domain, and a trust score. Blocklists: Spamhaus DBL (with a DQS key) and SURBL, each tested once per scan
/// with its test entry; abuse.ch URLhaus (malware URLs on the domain, with the abuse.ch Auth-Key) and the phishunt.io
/// phishing domain list (downloaded once, nothing sent). The score also uses what the other modules already found for the name – CertPulse's
/// certificate state, WHOIS WatchGuard's registration date and Email Spoofing's status – no extra outside calls.
/// Only names are sent. One finding per identifier; when no blocklist could be checked the last result stays.
/// The live subdomains AssetScope found are checked too (URLhaus: only those with a web site): a subdomain that is
/// listed on its own gets its own finding, a clean one is only counted on the domain's row, and a listing the domain has
/// too is not repeated for every subdomain.
/// </summary>
internal sealed partial class DomainReputationScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    UrlhausClient urlhaus,
    PhishingDomainList phishingList,
    FindingWriter findings,
    AssetObservationWriter observations,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<DomainReputationScanner> logger) : IModuleScanner
{
    private const string FindingType = "domain-reputation";

    /// <summary>Subdomains asked side by side; the DNS pacer still limits the rate.</summary>
    private const int SubdomainParallelism = 8;

    /// <summary>URLhaus questions per second for subdomains, and failures after which it is left alone for the domain.</summary>
    private const int UrlhausLookupsPerSecond = 3;
    private const int MaxUrlhausFailures = 3;

    public const string NotCheckedCode = "domain_not_checked";
    public const string ListsDownCode = "blocklists_unavailable_";
    public const string UrlhausOffCode = "urlhaus_off";
    public const string UrlhausDownCode = "urlhaus_unavailable";
    public const string PhishingDownCode = "phishing_list_unavailable";

    private static readonly string[] CertGroups = ["certState"];

    public string ModuleCode => ScanModules.RepuTrac;

    public string SubModuleCode => ScanModules.DomainReputation;

    /// <summary>Domains and subdomains (a blocklist lists names).</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        using var pacer = new Pacer(options.Value.SafeDnsRate);
        using var urlhausPacer = new Pacer(UrlhausLookupsPerSecond);

        // Names with a row of their own: never reported a second time as somebody's subdomain.
        var identifiers = run.Targets.Select(t => t.Domain).ToHashSet(StringComparer.Ordinal);

        // Lists that answer their test entry now; a list that does not is skipped for the whole scan.
        var lists = DomainBlocklists.For(options.Value.SpamhausDqsKey);
        var working = new List<DnsBlocklist>();
        foreach (var list in lists)
        {
            var test = await QueryAsync(DomainBlocklists.TestName(list), pacer, cancellationToken).ConfigureAwait(false);
            if (DomainBlocklists.Interpret(list, test).Answer == ZoneAnswer.Listed)
            {
                working.Add(list);
            }
            else
            {
                LogListDown(logger, run.Job.Id, list.Name);
            }
        }

        // The phishing list is downloaded once (cached for an hour across scans); null = could not be read.
        var phishing = await phishingList.GetAsync(clock.UtcNow, cancellationToken).ConfigureAwait(false);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var domain = target.Domain;

            var checks = new List<ListCheck>(lists.Count);
            foreach (var list in lists)
            {
                checks.Add(await CheckAsync(list, working, domain, pacer, cancellationToken).ConfigureAwait(false));
            }

            var urlhausLookup = await urlhaus.LookupAsync(domain, cancellationToken).ConfigureAwait(false);
            var phishingCheck = phishing is null ? PhishingCheck.NotChecked : new PhishingCheck(true, PhishingDomainList.Match(phishing, domain));

            var certEvidence = await LatestEvidenceAsync(ScanModules.SurfaceWatch, ScanModules.CertPulse, domain, cancellationToken).ConfigureAwait(false);
            var certState = EvidenceColumns.Facets(certEvidence, CertGroups).GetValueOrDefault("certState")?.FirstOrDefault();
            var mailEvidence = await LatestEvidenceAsync(ScanModules.MailShield, ScanModules.EmailSpoofing, domain, cancellationToken).ConfigureAwait(false);
            var mailStatus = mailEvidence is null ? null : EvidenceColumns.Summary(mailEvidence);
            var registered = await db.WhoisRecords.AsNoTracking()
                .Where(w => w.Domain == domain)
                .Select(w => w.RegisteredAt)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            var now = clock.UtcNow;
            var opened = 0;
            var resolved = 0;
            var hosts = (await HostScope.HostsAsync(db, run, target, webOnly: false, options.Value.SafeSurfaceWatchMaxHosts, now, cancellationToken).ConfigureAwait(false))
                .Where(h => h.Value != domain && !identifiers.Contains(h.Value))
                .ToList();
            var results = await CheckSubdomainsAsync(hosts, domain, checks, working, phishing, phishingCheck, pacer, urlhausPacer, now, cancellationToken).ConfigureAwait(false);
            var listed = new List<(Asset Asset, DomainReputationOutcome Outcome)>();
            foreach (var result in results.Where(r => r.Listed))
            {
                // Only now, for the few that are listed: the certificate belongs to the score of their own row.
                var evidence = await LatestEvidenceAsync(ScanModules.SurfaceWatch, ScanModules.CertPulse, result.Asset.Value, cancellationToken).ConfigureAwait(false);
                var state = EvidenceColumns.Facets(evidence, CertGroups).GetValueOrDefault("certState")?.FirstOrDefault();
                if (DomainReputationRules.Evaluate(result.Facts with { CertState = state }) is { } own)
                {
                    listed.Add((result.Asset, own));
                }
            }

            var answeredSubdomains = results.Count(r => r.Answered);
            var subdomains = answeredSubdomains == 0
                ? null
                : new SubdomainCheck(answeredSubdomains, [.. listed
                    .OrderByDescending(l => l.Outcome.Impact)
                    .ThenBy(l => l.Asset.Value, StringComparer.Ordinal)
                    .Select(l => new ListedSubdomain(l.Asset.Value, l.Outcome.Issue ?? DomainReputationRules.Listed, l.Outcome.Impact))]);

            var outcome = DomainReputationRules.Evaluate(new DomainReputationFacts(
                domain, checks, urlhausLookup, phishingCheck, certState, mailStatus, registered, now, Parent: null, subdomains));
            var notes = new List<string>();
            if (outcome is null)
            {
                notes.Add(NotCheckedCode); // no blocklist answered: keep the last result
            }
            else
            {
                var asset = db.Assets.Local.FirstOrDefault(a => a.Kind == AssetKind.Domain && a.Value == domain)
                    ?? await db.Assets.SingleOrDefaultAsync(a => a.Kind == AssetKind.Domain && a.Value == domain, cancellationToken).ConfigureAwait(false);
                if (asset is null)
                {
                    asset = Asset.Discover(run.Job.OrganizationId, AssetKind.Domain, domain, domain, target.IdentifierId, baseline: true, now);
                    db.Assets.Add(asset);
                }

                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, domain, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { outcome.Score, outcome.Reputation }, cancellationToken).ConfigureAwait(false);
            }

            foreach (var (asset, own) in listed)
            {
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, asset.Value, own.Rule, own.Evidence, cancellationToken).ConfigureAwait(false);
                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { own.Score, own.Reputation }, cancellationToken).ConfigureAwait(false);
            }

            resolved += await ResolveSubdomainsAsync(domain, identifiers, results, listed, cancellationToken).ConfigureAwait(false);

            if (lists.Count - working.Count is > 0 and var down)
            {
                notes.Add($"{ListsDownCode}{down}");
            }

            if (urlhausLookup.Status == UrlhausStatus.NotConfigured)
            {
                notes.Add(UrlhausOffCode);
            }
            else if (urlhausLookup.Status == UrlhausStatus.Unavailable)
            {
                notes.Add(UrlhausDownCode);
            }

            if (phishing is null)
            {
                notes.Add(PhishingDownCode);
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, domain, ScanStepStatus.Succeeded, (outcome is null ? 0 : 1) + listed.Count, watch, notes.Count > 0 ? string.Join(';', notes) : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, domain, outcome?.Reputation ?? "not checked", outcome?.Score ?? -1, answeredSubdomains, listed.Count);
        }
    }

    /// <param name="Answered">At least one source answered for the subdomain.</param>
    /// <param name="Complete">Every source in use answered, so "not listed" is certain enough to close an old finding.</param>
    private sealed record SubdomainResult(Asset Asset, DomainReputationFacts Facts, bool Listed, bool Answered, bool Complete);

    /// <summary>Asks every source about the subdomains and keeps only what it says about them and not about the domain.</summary>
    private async Task<IReadOnlyList<SubdomainResult>> CheckSubdomainsAsync(
        List<Asset> hosts,
        string domain,
        List<ListCheck> parentChecks,
        List<DnsBlocklist> working,
        IReadOnlySet<string>? phishing,
        PhishingCheck parentPhishing,
        Pacer pacer,
        Pacer urlhausPacer,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var results = new SubdomainResult[hosts.Count];
        var urlhausFailures = 0;
        await Parallel.ForEachAsync(
            Enumerable.Range(0, hosts.Count),
            new ParallelOptions { MaxDegreeOfParallelism = SubdomainParallelism, CancellationToken = cancellationToken },
            async (i, ct) =>
            {
                var host = hosts[i];
                var checks = new List<ListCheck>(parentChecks.Count);
                foreach (var parent in parentChecks)
                {
                    var answer = await CheckAsync(parent.List, working, host.Value, pacer, ct).ConfigureAwait(false);
                    checks.Add(answer with { Result = DomainReputationRules.OwnListing(answer.Result, parent.Result) });
                }

                var match = phishing is null ? null : PhishingDomainList.Match(phishing, host.Value);
                var phishingCheck = phishing is null ? PhishingCheck.NotChecked : new PhishingCheck(true, match == parentPhishing.Match ? null : match);

                var asksUrlhaus = urlhaus.Configured && (host.HttpStatus is not null || host.HttpsStatus is not null);
                var lookup = UrlhausLookup.NotConfigured;
                if (asksUrlhaus)
                {
                    lookup = UrlhausLookup.Unavailable;
                    if (Volatile.Read(ref urlhausFailures) < MaxUrlhausFailures)
                    {
                        await urlhausPacer.WaitAsync(ct).ConfigureAwait(false);
                        lookup = await urlhaus.LookupAsync(host.Value, ct).ConfigureAwait(false);
                        if (lookup.Status == UrlhausStatus.Unavailable)
                        {
                            Interlocked.Increment(ref urlhausFailures);
                        }
                    }
                }

                var facts = new DomainReputationFacts(host.Value, checks, lookup, phishingCheck, CertState: null, MailStatus: null, RegisteredAt: null, now, Parent: domain);
                var outcome = DomainReputationRules.Evaluate(facts);
                results[i] = new SubdomainResult(
                    host,
                    facts,
                    Listed: outcome?.Reputation == DomainReputationRules.Listed,
                    Answered: outcome is not null,
                    Complete: checks.All(c => c.Result.Answer != ZoneAnswer.Unavailable) && phishing is not null && (!asksUrlhaus || lookup.Status == UrlhausStatus.Found));
            }).ConfigureAwait(false);
        return results;
    }

    /// <summary>
    /// Findings of subdomains that are no longer listed (or no longer live) count as missing in this scan; like every
    /// finding they resolve after being missing twice. Not when a source did not answer for the subdomain, and not when
    /// it was left out of this scan (more live hosts than the limit).
    /// </summary>
    private async Task<int> ResolveSubdomainsAsync(
        string domain,
        HashSet<string> identifiers,
        IReadOnlyList<SubdomainResult> results,
        List<(Asset Asset, DomainReputationOutcome Outcome)> listed,
        CancellationToken cancellationToken)
    {
        var known = await db.Assets
            .Where(a => a.RootDomain == domain && a.Value != domain
                && db.Findings.Any(f => f.AssetId == a.Id && f.ModuleCode == ModuleCode && f.SubModuleCode == SubModuleCode))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var checkedNow = results.Where(r => r.Complete).Select(r => r.Asset.Id).ToHashSet();
        var stillListed = listed.Select(l => l.Asset.Id).ToHashSet();
        var resolved = 0;
        foreach (var asset in known.Where(a => !identifiers.Contains(a.Value) && !stillListed.Contains(a.Id) && (a.State == AssetState.Inactive || checkedNow.Contains(a.Id))))
        {
            resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, cancellationToken).ConfigureAwait(false);
        }

        return resolved;
    }

    private async Task<ListCheck> CheckAsync(DnsBlocklist list, List<DnsBlocklist> working, string name, Pacer pacer, CancellationToken cancellationToken) =>
        new(list, working.Contains(list)
            ? DomainBlocklists.Interpret(list, await QueryAsync(DomainBlocklists.QueryName(name, list.Zone), pacer, cancellationToken).ConfigureAwait(false))
            : BlocklistResult.Unavailable);

    /// <summary>Evidence of the newest finding another sub-module stored for this name (any asset kind).</summary>
    private Task<string?> LatestEvidenceAsync(string module, string subModule, string domain, CancellationToken cancellationToken) =>
        db.Findings.AsNoTracking()
            .Where(f => f.ModuleCode == module && f.SubModuleCode == subModule && db.Assets.Any(a => a.Id == f.AssetId && a.Value == domain))
            .OrderByDescending(f => f.LastSeenAt)
            .Select(f => f.Evidence)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>One blocklist question: Google's resolver, Cloudflare's when Google gives no usable answer.</summary>
    private async Task<DnsResponse> QueryAsync(string name, Pacer pacer, CancellationToken cancellationToken)
    {
        await pacer.WaitAsync(cancellationToken).ConfigureAwait(false);
        var first = await doh.QueryAsync(DohProvider.Google, name, DnsRecordType.A, cancellationToken).ConfigureAwait(false);
        return first.Outcome != DnsOutcome.Error
            ? first
            : await doh.QueryAsync(DohProvider.Cloudflare, name, DnsRecordType.A, cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Domain Reputation {Domain} – {Reputation}, trust score {Score}; {Subdomains} subdomains checked, {ListedSubdomains} listed")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, string reputation, int score, int subdomains, int listedSubdomains);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan {ScanId}: domain blocklist {List} did not answer its test query; skipped this scan")]
    private static partial void LogListDown(ILogger logger, Guid scanId, string list);
}