using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard.Lookup;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.AssetScope.WhoisWatchGuard;

/// <summary>
/// WHOIS WatchGuard (AssetScope). One lookup per verified domain from the authoritative registry (RDAP, port-43
/// fallback), plus the domain's public DNS records for its asset page. A lookup newer than 12 hours is reused for Auto/Onboarding scans; the rules are always re-applied
/// because remaining days change daily. "Not registered" is only concluded when the registry says so AND both
/// resolvers confirm the domain has no delegation.
/// </summary>
internal sealed partial class WhoisWatchGuardScanner(
    EasmDbContext db,
    IWhoisLookup whois,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IClock clock,
    ILogger<WhoisWatchGuardScanner> logger) : IModuleScanner
{
    private const string FindingType = "domain-registration";
    private const string ObservationKind = "whois";
    private static readonly TimeSpan ReuseFor = TimeSpan.FromHours(12);

    public string ModuleCode => ScanModules.AssetScope;

    public string SubModuleCode => ScanModules.WhoisWatchGuard;

    /// <summary>Registration data exists for names only (a subdomain is looked up at its registered parent).</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.Names;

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

        // Where the domain's website is hosted (for the Location column): proven by both resolvers, public only.
        if (await HostingAddressesAsync(verifier, domain, cancellationToken).ConfigureAwait(false) is { } hosting)
        {
            asset.ObserveAddresses(hosting, now);
        }

        // The domain's DNS records for its asset page, at most every 12 hours unless the scan was started by hand.
        if (asset.DnsCheckedAt is not { } checkedAt || run.Job.Trigger == ScanTrigger.Manual || now - checkedAt >= ReuseFor)
        {
            if (await DnsRecordCollector.CollectAsync(doh, domain, cancellationToken).ConfigureAwait(false) is { } dns)
            {
                asset.ObserveDnsRecords(dns, now);
            }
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
                    var previous = record is null ? null : Snapshot(record);
                    if (record is null)
                    {
                        record = WhoisRecord.Create(run.Job.OrganizationId, asset.Id, domain);
                        db.WhoisRecords.Add(record);
                    }

                    record.Apply(result.Snapshot, now);
                    observations.Record(asset, ObservationKind, previous, Snapshot(record)); // registration change history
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

    /// <summary>
    /// Public addresses of the domain itself, else of www.domain. Empty when neither exists; null when the resolvers
    /// could not agree (the previous addresses are then kept).
    /// </summary>
    private static async Task<IReadOnlyList<string>?> HostingAddressesAsync(DnsVerifier verifier, string domain, CancellationToken cancellationToken)
    {
        var unconfirmed = false;
        foreach (var host in new[] { domain, "www." + domain })
        {
            var resolution = await verifier.ResolveAsync(host, cancellationToken).ConfigureAwait(false);
            if (resolution.Kind == ResolutionKind.Unconfirmed)
            {
                unconfirmed = true;
                continue;
            }

            var addresses = resolution.Addresses.Where(IpRanges.IsPublic).Select(a => a.ToString()).ToList();
            if (resolution.Kind == ResolutionKind.Resolved && addresses.Count > 0)
            {
                return addresses;
            }
        }

        return unconfirmed ? null : [];
    }

    /// <summary>Registration values for the change history (no fetch time, no server/source names).</summary>
    internal static string Snapshot(WhoisRecord record) => AssetObservationWriter.Snapshot(new
    {
        registrar = record.Registrar,
        registrarIanaId = record.RegistrarIanaId,
        registeredAt = record.RegisteredAt,
        updatedAt = record.RegistryUpdatedAt,
        expiresAt = record.ExpiresAt,
        status = record.StatusCodes.Order(StringComparer.Ordinal).ToList(),
        nameServers = record.NameServers.Order(StringComparer.Ordinal).ToList(),
        privacy = record.PrivacyEnabled,
        dnssec = record.DnssecSigned,
    });

    private void Step(ScanRunContext run, string target, ScanStepStatus status, int items, TimeSpan duration, string? error) =>
        db.ScanSteps.Add(ScanStep.Record(run.Job, "whois", target, status, items, duration, error));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scan {ScanId}: no authoritative registration data for {Domain} ({Code}); previous data kept")]
    private static partial void LogUnavailable(ILogger logger, Guid scanId, string domain, string code);
}