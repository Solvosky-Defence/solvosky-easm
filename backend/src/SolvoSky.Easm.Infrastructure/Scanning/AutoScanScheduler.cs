using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// Queues scans nobody has to ask for. Two kinds:
/// <list type="number">
/// <item><b>First scans</b> (Onboarding): every scannable module in an organisation's plan that has a verified
/// identifier it works on but has never been scanned (skipped attempts do not count). Normally the CPanel queues
/// these the moment identifiers are added; this catches the rest – a subscription that starts later, scanning that
/// was paused, a module added to the plan afterwards, or a Worker that was down.</item>
/// <item><b>Auto scans</b>: modules a Super Admin set to Auto, when no scan of them (any trigger, including a
/// skipped one) was created within <see cref="ScanningOptions.AutoScanIntervalHours"/>.</item>
/// </list>
/// Organisations that cannot scan, modules outside the plan and organisations without a verified identifier are
/// left out here, so the scheduler never fills the scan list with Skipped rows; the queue still runs every
/// pre-check itself. Platform-level code: no organisation is selected.
/// </summary>
public sealed class AutoScanScheduler(EasmDbContext db, IScanQueue queue, IPlatformSettings settings, IClock clock, IOptions<ScanningOptions> options)
{
    /// <summary>Queues every due first scan and Auto scan. Returns how many were queued.</summary>
    public async Task<int> QueueDueAsync(CancellationToken cancellationToken)
    {
        if (!await settings.GetBoolAsync(ScanSettingKeys.Enabled, true, cancellationToken).ConfigureAwait(false))
        {
            return 0;
        }

        var now = clock.UtcNow;
        var since = now - options.Value.SafeAutoInterval;
        var today = IstCalendar.Today(clock);
        var modules = ScanModules.IdentifierTypes.Keys.ToList();

        // Organisations that may scan at all (the date rules are checked in memory with CanScan).
        var organizations = (await db.Organizations.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(o => !o.IsDeleted && o.Status == OrganizationStatus.Active && o.ScanningEnabled)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Where(o => o.CanScan(today) && o.Modules.Any(modules.Contains))
            .ToList();
        if (organizations.Count == 0)
        {
            return 0;
        }

        var organizationIds = organizations.Select(o => o.Id).ToList();

        var verified = await db.Identifiers.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i => organizationIds.Contains(i.OrganizationId) && !i.IsDeleted && i.Status == VerificationStatus.Verified)
            .Select(i => new { i.OrganizationId, i.TypeCode })
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Modules that ever had a real scan (first scan done) and modules with any scan in the Auto interval.
        var everScanned = await db.ScanJobs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(j => organizationIds.Contains(j.OrganizationId) && j.Status != ScanStatus.Skipped)
            .Select(j => new { j.OrganizationId, j.ModuleCode })
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var recent = await db.ScanJobs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(j => organizationIds.Contains(j.OrganizationId) && j.CreatedAt >= since)
            .Select(j => new { j.OrganizationId, j.ModuleCode })
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var autoModules = await db.ModuleScanSettings.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => organizationIds.Contains(s.OrganizationId) && s.Mode == ScanMode.Auto && modules.Contains(s.ModuleCode))
            .Select(s => new { s.OrganizationId, s.ModuleCode })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var queued = 0;
        foreach (var organization in organizations)
        {
            foreach (var module in organization.Modules.Where(modules.Contains))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var types = ScanModules.IdentifierTypes[module];
                if (!verified.Any(v => v.OrganizationId == organization.Id && types.Contains(v.TypeCode)))
                {
                    continue;
                }

                ScanTrigger? trigger =
                    !everScanned.Any(s => s.OrganizationId == organization.Id && s.ModuleCode == module) ? ScanTrigger.Onboarding
                    : autoModules.Any(s => s.OrganizationId == organization.Id && s.ModuleCode == module)
                      && !recent.Any(r => r.OrganizationId == organization.Id && r.ModuleCode == module) ? ScanTrigger.Auto
                    : null;
                if (trigger is null)
                {
                    continue;
                }

                var result = await queue.EnqueueAsync(
                    new ScanRequest(organization.Id, module, null, trigger.Value, null, null),
                    cancellationToken).ConfigureAwait(false);
                if (result.Status == ScanStatus.Queued && !result.AlreadyQueued)
                {
                    queued++;
                }
            }
        }

        return queued;
    }
}
