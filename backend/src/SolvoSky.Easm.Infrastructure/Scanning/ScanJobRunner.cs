using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// The organisation a Worker job works on. Set once per job scope before any tenant-owned query, so the normal
/// tenant filter and the tenant write guard protect scanner code exactly like API code.
/// </summary>
public sealed class JobOrganizationContext : ICurrentOrganization
{
    public Guid? OrganizationId { get; private set; }

    public void Use(Guid organizationId)
    {
        if (OrganizationId is not null && OrganizationId != organizationId)
        {
            throw new InvalidOperationException("A job scope works on exactly one organisation.");
        }

        OrganizationId = organizationId != Guid.Empty ? organizationId : throw new ArgumentException("An organisation is required.", nameof(organizationId));
    }
}

/// <summary>Used by the Worker host: claim the next due scan, then run it in its own scope.</summary>
public interface IScanJobProcessor
{
    Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken);

    Task RunAsync(Guid scanId, CancellationToken stoppingToken);
}

/// <summary>
/// Claims and runs one scan. Claiming is one SQL statement with FOR UPDATE SKIP LOCKED and skips organisations
/// that already have a running scan of the same module, so Worker instances never run the same scan twice and a
/// module never runs twice in parallel for one organisation. The claim is a lease, renewed every minute by a
/// heartbeat in its own scope; the heartbeat also notices a cancel request.
/// </summary>
internal sealed partial class ScanJobRunner(
    EasmDbContext db,
    JobOrganizationContext organizationContext,
    IEnumerable<IModuleScanner> scanners,
    FindingWriter findingWriter,
    AssetObservationWriter observationWriter,
    IPlatformSettings settings,
    IAppCache cache,
    IClock clock,
    IServiceScopeFactory scopes,
    ILogger<ScanJobRunner> logger) : IScanJobProcessor
{
    internal static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
    private const int PostScanGeoLookups = 25;
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Claims the next due scan, if any. Returns its ID. The first scan of a module that works on the hosts AssetScope
    /// finds (SurfaceWatch, RepuTrac, VulnIntel) waits for the organisation's AssetScope scan: started together, it
    /// would see only the identifiers themselves and miss every subdomain. VulnIntel works on the software Tech Stack
    /// (AssetScope) and Open Ports (SurfaceWatch) find, so its first scan waits for SurfaceWatch too. A failed scan that waits for its retry holds nobody
    /// up.
    /// </summary>
    public async Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var lockedUntil = now.Add(Lease);
        var claimed = await db.Database.SqlQuery<Guid>($"""
            UPDATE scanning.scans
               SET status = 'Running', attempts = attempts + 1, locked_until = {lockedUntil},
                   started_at = COALESCE(started_at, {now}), updated_at = {now}
             WHERE id = (
                   SELECT q.id FROM scanning.scans q
                    WHERE ((q.status = 'Queued' AND q.next_attempt_at <= {now})
                        OR (q.status = 'Running' AND q.locked_until < {now}))
                      AND NOT EXISTS (
                          SELECT 1 FROM scanning.scans r
                           WHERE r.organization_id = q.organization_id AND r.module_code = q.module_code
                             AND r.id <> q.id AND r.status = 'Running' AND r.locked_until >= {now})
                      AND NOT (
                          q.trigger = 'Onboarding' AND q.module_code IN ('surfacewatch', 'reputrac', 'vulnintel')
                          AND EXISTS (
                              SELECT 1 FROM scanning.scans a
                               WHERE a.organization_id = q.organization_id
                                 AND (a.module_code = 'assetscope'
                                   OR (q.module_code = 'vulnintel' AND a.module_code = 'surfacewatch'))
                                 AND ((a.status = 'Running' AND a.locked_until >= {now})
                                   OR (a.status = 'Queued' AND a.next_attempt_at <= {now}))))
                    ORDER BY q.next_attempt_at
                    LIMIT 1
                      FOR UPDATE SKIP LOCKED)
            RETURNING id AS "Value"
            """).ToListAsync(cancellationToken).ConfigureAwait(false);

        return claimed.Count == 0 ? null : claimed[0];
    }

    /// <summary>Runs a claimed scan to the end and records the outcome. Never throws for scan problems.</summary>
    public async Task RunAsync(Guid scanId, CancellationToken stoppingToken)
    {
        var job = await db.ScanJobs.IgnoreQueryFilters().SingleAsync(j => j.Id == scanId, stoppingToken).ConfigureAwait(false);
        organizationContext.Use(job.OrganizationId);

        if (job.Attempts > ScanJob.MaxAttempts)
        {
            job.Fail("abandoned", clock.UtcNow);
            await FinishAsync(job, stoppingToken).ConfigureAwait(false);
            return;
        }

        var reason = await RunTimeCheckAsync(job, stoppingToken).ConfigureAwait(false);
        if (reason is not null)
        {
            job.SkipAtRun(reason, clock.UtcNow);
            await FinishAsync(job, stoppingToken).ConfigureAwait(false);
            return;
        }

        var targets = await TargetsAsync(job, stoppingToken).ConfigureAwait(false);
        IReadOnlyList<string> subModules = job.SubModuleCode is { } one ? [one] : ScanModules.SubModulesOf(job.ModuleCode);
        var selected = scanners.Where(s => s.ModuleCode == job.ModuleCode && subModules.Contains(s.SubModuleCode)).ToList();
        // Progress: every sub-module counts the identifiers it can scan (WHOIS has no IP addresses …).
        job.SetTargets(selected.Sum(s => ScanRunContext.TargetsOf(s, targets).Count));
        await db.SaveWithScanJobAsync(job, stoppingToken).ConfigureAwait(false);
        LogStarted(logger, job.Id, job.OrganizationId, job.ModuleCode, targets.Count);

        // History of this run: findings seen (finding_scans) and asset changes (asset_observations) link to the scan.
        observationWriter.BeginScan(job.Id);
        await findingWriter.BeginScanAsync(job.Id, stoppingToken).ConfigureAwait(false);

        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var heartbeat = HeartbeatAsync(job.Id, cancel);
        var run = new ScanRunContext(job, targets);
        try
        {
            foreach (var scanner in selected)
            {
                run.UseTargetsOf(scanner);
                if (run.Targets.Count == 0)
                {
                    continue; // no identifier this sub-module can scan (e.g. only IP addresses for Email Security)
                }

                await scanner.RunAsync(run, cancel.Token).ConfigureAwait(false);
            }

            job.Complete(run.Partial, run.PartialReason, clock.UtcNow);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            // Cancelled by a Super Admin (heartbeat saw the request): keep what was saved so far.
            db.ChangeTracker.Clear();
            job = await db.ScanJobs.SingleAsync(j => j.Id == scanId, CancellationToken.None).ConfigureAwait(false);
            job.MarkCancelled(clock.UtcNow);
        }
        catch (OperationCanceledException)
        {
            // Worker shutting down: release the lease so another Worker picks the scan up again.
            await cancel.CancelAsync().ConfigureAwait(false);
            await ReleaseAsync(scanId).ConfigureAwait(false);
            return;
        }
#pragma warning disable CA1031 // A scanner bug must end as a recorded failure, never crash the Worker.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogFailed(logger, exception, scanId);
            db.ChangeTracker.Clear();
            job = await db.ScanJobs.SingleAsync(j => j.Id == scanId, CancellationToken.None).ConfigureAwait(false);
            var anotherQueued = await db.ScanJobs.AnyAsync(
                j => j.Id != job.Id && j.ModuleCode == job.ModuleCode && j.Status == ScanStatus.Queued, CancellationToken.None).ConfigureAwait(false);
            job.Fail(anotherQueued ? "failed_superseded" : "scanner_error", clock.UtcNow);
            if (anotherQueued && job.Status == ScanStatus.Queued)
            {
                job.SkipAtRun("failed_superseded", clock.UtcNow);
            }
        }
        finally
        {
            await cancel.CancelAsync().ConfigureAwait(false);
            await heartbeat.ConfigureAwait(false);
        }

        await FinishAsync(job, CancellationToken.None).ConfigureAwait(false);
        await LocateNewAddressesAsync(stoppingToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Locates a few of the addresses the scan just found (the monitored domains' own first), so the WHOIS Location
    /// column and the threat map fill in right after the scan instead of at the next 15-minute run. Never affects
    /// the scan result.
    /// </summary>
    private async Task LocateNewAddressesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<Geo.IpGeolocationRefresher>().RefreshAsync(PostScanGeoLookups, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Worker shutting down.
        }
#pragma warning disable CA1031 // Location lookups are best effort; the scan has already been recorded.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogGeoFailed(logger, exception);
        }
    }

    private async Task<string?> RunTimeCheckAsync(ScanJob job, CancellationToken cancellationToken)
    {
        if (job.CancelRequested)
        {
            return "cancelled_before_start";
        }

        if (!await settings.GetBoolAsync(ScanSettingKeys.Enabled, true, cancellationToken).ConfigureAwait(false))
        {
            return ScanSkipReasons.KillSwitch;
        }

        var organization = await db.Organizations.AsNoTracking().SingleOrDefaultAsync(o => o.Id == job.OrganizationId, cancellationToken).ConfigureAwait(false);
        if (organization is null || !organization.CanScan(IstCalendar.Today(clock)))
        {
            return ScanSkipReasons.OrganizationCannotScan;
        }

        return organization.Modules.Contains(job.ModuleCode) ? null : ScanSkipReasons.ModuleNotInPlan;
    }

    /// <summary>
    /// Verified, not removed identifiers of the module's types (domains, subdomains, IP addresses) – read now, not
    /// when the scan was queued. Domains first, then subdomains, then addresses.
    /// </summary>
    private async Task<IReadOnlyList<ScanTarget>> TargetsAsync(ScanJob job, CancellationToken cancellationToken)
    {
        List<string> types = ScanModules.IdentifierTypes.TryGetValue(job.ModuleCode, out var set) ? set.ToList() : [];
        var identifiers = await db.Identifiers
            .AsNoTracking()
            .Where(i => i.Status == VerificationStatus.Verified && types.Contains(i.TypeCode))
            .OrderBy(i => i.Value)
            .Select(i => new { i.Id, i.TypeCode, i.Value })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Defence in depth: the value is validated again for its kind; anything else never reaches a scanner.
        return identifiers
            .Select(i => ToTarget(i.Id, i.TypeCode, i.Value))
            .OfType<ScanTarget>()
            .OrderBy(t => t.Kind)
            .ToList();
    }

    /// <summary>A scan target for a verified identifier, or null when its type is not scannable or its value is not valid for the type.</summary>
    internal static ScanTarget? ToTarget(Guid identifierId, string typeCode, string value)
    {
        if (!ScanTarget.KindsByType.TryGetValue(typeCode, out var kind))
        {
            return null;
        }

        if (kind == ScanTargetKind.IpAddress)
        {
            return IpAddressParser.TryParseStrict(value, out var address) && IpRanges.IsPublic(address) && address.ToString() == value
                ? new ScanTarget(identifierId, kind, value)
                : null;
        }

        return DomainName.TryNormalize(value, out var normalized) && normalized == value
            ? new ScanTarget(identifierId, kind, value)
            : null;
    }

    private async Task FinishAsync(ScanJob job, CancellationToken cancellationToken)
    {
        if (job.IsFinished)
        {
            db.AuditEntries.Add(AuditEntry.Record(
                clock.UtcNow,
                null,
                job.OrganizationId,
                "scan." + job.Status.ToString().ToLowerInvariant(),
                $"Scan {job.Status}: {job.ModuleCode}{(job.SubModuleCode is null ? string.Empty : " / " + job.SubModuleCode)} – {job.AssetsFound} new assets, {job.FindingsOpened} new findings, {job.FindingsResolved} resolved{(job.ErrorCode is null ? string.Empty : " (" + job.ErrorCode + ")")}",
                "scan",
                job.Id));
        }

        await db.SaveWithScanJobAsync(job, cancellationToken).ConfigureAwait(false);

        // Module tables and summary cards read cached data: drop it so the new results show at once.
        await cache.RemoveByTagAsync(CacheTags.OrganizationArea(job.OrganizationId, "findings"), cancellationToken).ConfigureAwait(false);
        LogFinished(logger, job.Id, job.Status.ToString(), job.ErrorCode ?? "-");
    }

    /// <summary>Renews the lease every minute and cancels the run when a cancel was requested.</summary>
    private async Task HeartbeatAsync(Guid scanId, CancellationTokenSource cancel)
    {
        using var timer = new PeriodicTimer(HeartbeatInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancel.Token).ConfigureAwait(false))
            {
                await using var scope = scopes.CreateAsyncScope();
                var heartbeatDb = scope.ServiceProvider.GetRequiredService<EasmDbContext>();
                var lockedUntil = clock.UtcNow.Add(Lease);
                var cancelRequested = await heartbeatDb.Database.SqlQuery<bool>($"""
                    UPDATE scanning.scans SET locked_until = {lockedUntil}
                     WHERE id = {scanId} AND status = 'Running'
                    RETURNING cancel_requested AS "Value"
                    """).ToListAsync(cancel.Token).ConfigureAwait(false);
                if (cancelRequested.Count == 0 || cancelRequested[0])
                {
                    await cancel.CancelAsync().ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Run finished or cancelled.
        }
    }

    private async Task ReleaseAsync(Guid scanId)
    {
        await using var scope = scopes.CreateAsyncScope();
        var releaseDb = scope.ServiceProvider.GetRequiredService<EasmDbContext>();
        var now = clock.UtcNow;
        await releaseDb.Database.ExecuteSqlAsync($"""
            UPDATE scanning.scans SET status = 'Queued', locked_until = NULL, next_attempt_at = {now}, attempts = GREATEST(attempts - 1, 0)
             WHERE id = {scanId} AND status = 'Running'
               AND NOT EXISTS (SELECT 1 FROM scanning.scans o WHERE o.id <> {scanId} AND o.status = 'Queued'
                               AND o.organization_id = scans.organization_id AND o.module_code = scans.module_code)
            """).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId} started for organisation {OrganizationId}: {Module}, {Targets} target(s)")]
    private static partial void LogStarted(ILogger logger, Guid scanId, Guid organizationId, string module, int targets);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId} finished: {Status} ({Code})")]
    private static partial void LogFinished(ILogger logger, Guid scanId, string status, string code);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Locating new IP addresses after the scan failed; the 15-minute job will retry")]
    private static partial void LogGeoFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Scan {ScanId} failed with an unexpected error")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid scanId);
}

/// <summary>
/// Saving while a scan runs. The heartbeat renews the lease with raw SQL every minute, which changes the row's
/// <c>xmin</c> – the concurrency token of every entity. The tracked <see cref="ScanJob"/> would then fail its next
/// save with a concurrency conflict (seen on domains that take longer than a minute). Only the running Worker writes
/// the job's progress columns (the lease guarantees one runner; cancel and kill switch set other columns), so its
/// token is refreshed from the database right before saving, with a short retry for a heartbeat in between.
/// </summary>
internal static class ScanJobSaving
{
    private const int MaxAttempts = 3;

    public static async Task SaveWithScanJobAsync(this EasmDbContext db, ScanJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(job);

        for (var attempt = 1; ; attempt++)
        {
            var entry = db.Entry(job);
            if (entry.State is EntityState.Modified or EntityState.Unchanged)
            {
                var current = await db.ScanJobs.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(j => j.Id == job.Id)
                    .Select(j => j.Version)
                    .SingleAsync(cancellationToken)
                    .ConfigureAwait(false);
                entry.Property(j => j.Version).OriginalValue = current;
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (DbUpdateConcurrencyException exception) when (attempt < MaxAttempts && exception.Entries.All(e => e.Entity is ScanJob))
            {
                // The heartbeat renewed the lease between the read and the save: read the token again.
            }
        }
    }
}