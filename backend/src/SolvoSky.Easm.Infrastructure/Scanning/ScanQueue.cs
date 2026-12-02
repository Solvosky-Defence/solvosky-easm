using Microsoft.EntityFrameworkCore;

using Npgsql;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// <see cref="IScanQueue"/> on PostgreSQL (same pattern as the e-mail outbox). Platform-level code: reads the
/// organisation explicitly (IgnoreQueryFilters with an organisation condition), because it is called from CPanel
/// requests and from the Worker, where no workspace organisation is selected.
/// </summary>
internal sealed class ScanQueue(EasmDbContext db, IPlatformSettings settings, IClock clock) : IScanQueue
{
    public async Task<ScanQueueResult> EnqueueAsync(ScanRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var module = request.ModuleCode.Trim().ToLowerInvariant();
        var subModule = string.IsNullOrWhiteSpace(request.SubModuleCode) ? null : request.SubModuleCode.Trim().ToLowerInvariant();
        var now = clock.UtcNow;

        var reason = await PreCheckAsync(request.OrganizationId, module, subModule, request.Trigger, cancellationToken).ConfigureAwait(false);
        if (reason is not null)
        {
            var skipped = ScanJob.Skipped(request.OrganizationId, module, subModule, request.Trigger, request.RequestedBy, request.IdentifierId, reason, now);
            db.ScanJobs.Add(skipped);
            Audit(request, "scan.skipped", $"Scan skipped ({reason}): {module}", skipped.Id);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new ScanQueueResult(skipped.Id, ScanStatus.Skipped, reason, false);
        }

        // One waiting scan per organisation and module: a newer request joins it (it reads all verified
        // identifiers when it starts, so nothing is missed). A different sub-module widens it to the whole module.
        var queued = await FindQueuedAsync(request.OrganizationId, module, cancellationToken).ConfigureAwait(false);
        if (queued is not null)
        {
            return new ScanQueueResult(queued.Id, queued.Status, null, true);
        }

        var job = ScanJob.Queue(request.OrganizationId, module, subModule, request.Trigger, request.RequestedBy, request.IdentifierId, now);
        db.ScanJobs.Add(job);
        Audit(request, "scan.queued", $"Scan queued ({request.Trigger}): {module}{(subModule is null ? string.Empty : " / " + subModule)}", job.Id);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another request queued the same module a moment earlier.
            db.ChangeTracker.Clear();
            queued = await FindQueuedAsync(request.OrganizationId, module, cancellationToken).ConfigureAwait(false);
            if (queued is not null)
            {
                return new ScanQueueResult(queued.Id, queued.Status, null, true);
            }

            throw;
        }

        return new ScanQueueResult(job.Id, job.Status, null, false);
    }

    public async Task<bool> CancelAsync(Guid organizationId, Guid scanId, CancellationToken cancellationToken)
    {
        var job = await db.ScanJobs.IgnoreQueryFilters()
            .SingleOrDefaultAsync(j => j.Id == scanId && j.OrganizationId == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (job is null || !job.RequestCancel(clock.UtcNow))
        {
            return false;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Pre-checks shared with the Worker (checked again when the scan starts).</summary>
    private async Task<string?> PreCheckAsync(Guid organizationId, string module, string? subModule, ScanTrigger trigger, CancellationToken cancellationToken)
    {
        if (!await settings.GetBoolAsync(ScanSettingKeys.Enabled, true, cancellationToken).ConfigureAwait(false))
        {
            return ScanSkipReasons.KillSwitch;
        }

        if (!ScanModules.IsScannable(module) || (subModule is not null && !ScanModules.SubModulesOf(module).Contains(subModule)))
        {
            return ScanSkipReasons.ModuleNotScannable;
        }

        var organization = await db.Organizations.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (organization is null || !organization.CanScan(IstCalendar.Today(clock)))
        {
            return ScanSkipReasons.OrganizationCannotScan;
        }

        if (!organization.Modules.Contains(module))
        {
            return ScanSkipReasons.ModuleNotInPlan;
        }

        var types = ScanModules.IdentifierTypes[module].ToList();
        var hasTargets = await db.Identifiers.IgnoreQueryFilters()
            .AnyAsync(i => i.OrganizationId == organizationId && !i.IsDeleted && i.Status == VerificationStatus.Verified && types.Contains(i.TypeCode), cancellationToken)
            .ConfigureAwait(false);
        if (!hasTargets)
        {
            return ScanSkipReasons.NoVerifiedIdentifiers;
        }

        if (trigger == ScanTrigger.Manual)
        {
            var limit = Math.Clamp(await settings.GetIntAsync(ScanSettingKeys.DailyManualLimit, 10, cancellationToken).ConfigureAwait(false), 1, 100);
            // Start of today in India, as UTC: PostgreSQL timestamptz parameters must have offset 0.
            var dayStart = new DateTimeOffset(IstCalendar.Today(clock).ToDateTime(TimeOnly.MinValue), IstCalendar.Offset).ToUniversalTime();
            var today = await db.ScanJobs.IgnoreQueryFilters()
                .CountAsync(j => j.OrganizationId == organizationId && j.ModuleCode == module && j.Trigger == ScanTrigger.Manual
                    && j.Status != ScanStatus.Skipped && j.CreatedAt >= dayStart, cancellationToken)
                .ConfigureAwait(false);
            if (today >= limit)
            {
                return ScanSkipReasons.DailyLimit;
            }
        }

        return null;
    }

    private Task<ScanJob?> FindQueuedAsync(Guid organizationId, string module, CancellationToken cancellationToken) =>
        db.ScanJobs.IgnoreQueryFilters()
            .Where(j => j.OrganizationId == organizationId && j.ModuleCode == module && j.Status == ScanStatus.Queued)
            .SingleOrDefaultAsync(cancellationToken);

    private void Audit(ScanRequest request, string action, string summary, Guid scanId) =>
        db.AuditEntries.Add(AuditEntry.Record(clock.UtcNow, request.RequestedBy, request.OrganizationId, action, summary, "scan", scanId));
}
