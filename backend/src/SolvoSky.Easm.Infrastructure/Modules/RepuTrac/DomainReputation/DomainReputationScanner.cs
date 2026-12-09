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
/// Only the domain name is sent. One finding per identifier; when no blocklist could be checked the last result stays.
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
                checks.Add(new ListCheck(
                    list,
                    working.Contains(list)
                        ? DomainBlocklists.Interpret(list, await QueryAsync(DomainBlocklists.QueryName(domain, list.Zone), pacer, cancellationToken).ConfigureAwait(false))
                        : BlocklistResult.Unavailable));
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
            var outcome = DomainReputationRules.Evaluate(new DomainReputationFacts(domain, checks, urlhausLookup, phishingCheck, certState, mailStatus, registered, now));
            var notes = new List<string>();
            var opened = 0;
            if (outcome is null)
            {
                notes.Add(NotCheckedCode); // no blocklist answered: keep the last result
            }
            else
            {
                var asset = await db.Assets.SingleOrDefaultAsync(a => a.Kind == AssetKind.Domain && a.Value == domain, cancellationToken).ConfigureAwait(false);
                if (asset is null)
                {
                    asset = Asset.Discover(run.Job.OrganizationId, AssetKind.Domain, domain, domain, target.IdentifierId, baseline: true, now);
                    db.Assets.Add(asset);
                }

                opened = await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, domain, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { outcome.Score, outcome.Reputation }, cancellationToken).ConfigureAwait(false);
            }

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

            run.Job.Count(0, opened, 0);
            HostScope.Step(db, run, SubModuleCode, domain, ScanStepStatus.Succeeded, outcome is null ? 0 : 1, watch, notes.Count > 0 ? string.Join(';', notes) : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, domain, outcome?.Reputation ?? "not checked", outcome?.Score ?? -1);
        }
    }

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

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Domain Reputation {Domain} – {Reputation}, trust score {Score}")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, string reputation, int score);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan {ScanId}: domain blocklist {List} did not answer its test query; skipped this scan")]
    private static partial void LogListDown(ILogger logger, Guid scanId, string list);
}