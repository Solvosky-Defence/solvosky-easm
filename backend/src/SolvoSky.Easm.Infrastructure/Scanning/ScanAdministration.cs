using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Persistence.Querying;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// CPanel scan list, detail and kill switch. Platform-level code for the Super Admin: reads across organisations
/// (IgnoreQueryFilters on the root query; the Super Admin policy protects the endpoints).
/// </summary>
internal sealed class ScanAdministration(EasmDbContext db) : IScanAdministration
{
    private const int MaxSteps = 500;

    private static readonly Dictionary<string, Expression<Func<ScanJob, object?>>> Sort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["createdAt"] = s => s.CreatedAt,
        ["finishedAt"] = s => s.FinishedAt,
        ["status"] = s => s.Status,
        ["module"] = s => s.ModuleCode,
        ["id"] = s => s.Id,
    };

    public async Task<PagedResult<ScanListItemDto>> ListAsync(ScanListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = Filter(query);
        var sort = SortSpec.Parse(query.Sort, ScanListQuery.SortFields, "-createdAt");
        var page = query.ToPageRequest();
        var total = await source.LongCountAsync(cancellationToken).ConfigureAwait(false);
        List<ScanListItemDto> items = total <= page.Skip
            ? []
            : await Rows(source.ApplySort(sort, Sort).Skip(page.Skip).Take(page.PageSize)).ToListAsync(cancellationToken).ConfigureAwait(false);

        return new PagedResult<ScanListItemDto>(items, page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<ScanListItemDto>> ExportAsync(ScanListQuery query, int max, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var sort = SortSpec.Parse(query.Sort, ScanListQuery.SortFields, "-createdAt");
        return await Rows(Filter(query).ApplySort(sort, Sort).Take(Math.Clamp(max, 1, 50_000)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ScanSummaryRow>> ListForSummaryAsync(Guid organizationId, int max, CancellationToken cancellationToken) =>
        await db.ScanJobs.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrganizationId == organizationId)
            .OrderByDescending(s => s.CreatedAt)
            .Take(Math.Clamp(max, 1, 100_000))
            .Select(s => new ScanSummaryRow(s.ModuleCode, s.Status, s.CreatedAt, s.StartedAt, s.FinishedAt, s.FindingsOpened, s.FindingsResolved))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    private IQueryable<ScanJob> Filter(ScanListQuery query)
    {
        var source = db.ScanJobs.IgnoreQueryFilters().AsNoTracking();

        if (query.OrganizationId is { } organizationId)
        {
            source = source.Where(s => s.OrganizationId == organizationId);
        }

        if (!string.IsNullOrWhiteSpace(query.Module))
        {
            source = source.Where(s => s.ModuleCode == query.Module);
        }

        if (query.Status is { } status)
        {
            source = source.Where(s => s.Status == status);
        }

        if (query.Trigger is { } trigger)
        {
            source = source.Where(s => s.Trigger == trigger);
        }

        // PostgreSQL timestamptz parameters must be UTC (Npgsql refuses other offsets); the CPanel sends India time.
        if (query.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            source = source.Where(s => s.CreatedAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            source = source.Where(s => s.CreatedAt <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            var organizations = db.Organizations.IgnoreQueryFilters().Where(o => EF.Functions.ILike(o.Name, pattern, Like.EscapeCharacter)).Select(o => o.Id);
            source = source.Where(s => organizations.Contains(s.OrganizationId) || EF.Functions.ILike(s.ModuleCode, pattern, Like.EscapeCharacter));
        }

        return source;
    }

    public async Task<ScanDetailDto?> GetAsync(Guid scanId, CancellationToken cancellationToken)
    {
        var scan = await Rows(db.ScanJobs.IgnoreQueryFilters().AsNoTracking().Where(s => s.Id == scanId))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (scan is null)
        {
            return null;
        }

        var steps = await db.ScanSteps.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ScanJobId == scanId)
            .OrderBy(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .Take(MaxSteps)
            .Select(s => new ScanStepDto(s.Step, s.Target, s.Status, s.Items, s.DurationMs, s.ErrorCode, s.CreatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ScanDetailDto(scan, steps);
    }

    public async Task<(int Queued, int Running, DateTimeOffset? OldestWaitingSince)> CountActiveAsync(CancellationToken cancellationToken)
    {
        var counts = await db.ScanJobs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.Status == ScanStatus.Queued || s.Status == ScanStatus.Running)
            .GroupBy(s => s.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Due scans only: a retry waiting for its back-off is not "stuck".
        var now = DateTimeOffset.UtcNow;
        var oldest = await db.ScanJobs.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.Status == ScanStatus.Queued && s.NextAttemptAt <= now)
            .OrderBy(s => s.CreatedAt)
            .Select(s => (DateTimeOffset?)s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return (
            counts.Where(c => c.Status == ScanStatus.Queued).Sum(c => c.Count),
            counts.Where(c => c.Status == ScanStatus.Running).Sum(c => c.Count),
            oldest);
    }

    public async Task SetScanningEnabledAsync(bool enabled, CancellationToken cancellationToken)
    {
        var setting = await db.PlatformSettings
            .SingleOrDefaultAsync(s => s.Key == ScanSettingKeys.Enabled, cancellationToken)
            .ConfigureAwait(false) ?? throw new NotFoundException("setting");
        setting.SetBoolean(enabled);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (!enabled)
        {
            // Running scans see the request on their next heartbeat (≤ 1 minute) and stop; queued scans are skipped
            // when a Worker picks them up (run-time pre-check).
            await db.Database.ExecuteSqlAsync(
                $"UPDATE scanning.scans SET cancel_requested = TRUE WHERE status = 'Running' AND cancel_requested = FALSE",
                cancellationToken).ConfigureAwait(false);
        }
    }

    private IQueryable<ScanListItemDto> Rows(IQueryable<ScanJob> source) =>
        source.Select(s => new ScanListItemDto(
            s.Id,
            s.OrganizationId,
            db.Organizations.Where(o => o.Id == s.OrganizationId).Select(o => o.Name).FirstOrDefault(),
            s.ModuleCode,
            s.SubModuleCode,
            s.Trigger,
            s.Status,
            s.Status == ScanStatus.Succeeded || s.Status == ScanStatus.Partial
                ? 100
                : s.TargetsTotal == 0 ? 0 : s.TargetsDone * 100 / s.TargetsTotal,
            s.TargetsDone,
            s.TargetsTotal,
            s.AssetsFound,
            s.FindingsOpened,
            s.FindingsResolved,
            s.ErrorCode,
            s.CancelRequested,
            s.RequestedBy == null ? null : db.Users.Where(u => u.Id == s.RequestedBy).Select(u => u.DisplayName).FirstOrDefault(),
            s.CreatedAt,
            s.StartedAt,
            s.FinishedAt));
}