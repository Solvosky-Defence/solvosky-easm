using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Admin.History;
using SolvoSky.Easm.Application.Common.Paging;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Persistence.Querying;

namespace SolvoSky.Easm.Infrastructure.Admin;

/// <summary>
/// CPanel lists and details (docs/foundation/14): filter → allow-listed sort → page, projected to DTOs in SQL.
/// Tenant-owned tables are read across organisations with IgnoreQueryFilters (Super Admin only); rows of deleted
/// organisations and removed identifiers are excluded explicitly.
/// </summary>
internal sealed class AdminQueries(EasmDbContext db, AdminReferenceData referenceData) : IAdminQueries
{
    private const string DomainType = ScanModules.DomainType;
    private const string SubdomainType = ScanModules.SubdomainType;
    private const string IpAddressType = ScanModules.IpAddressType;

    public async Task<AdminOverviewDto> GetOverviewAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var in30Days = today.AddDays(30);
        var organizations = Organizations();
        var live = organizations.Where(o => o.Status == OrganizationStatus.Active && o.EndsOn >= today);
        var identifiers = LiveIdentifiers();

        // Order and limit the audit rows first, then project: EF cannot sort on a member of the projected DTO.
        var recent = await ActivityRows(db.AuditEntries.IgnoreQueryFilters().AsNoTracking()
                .OrderByDescending(a => a.OccurredAt)
                .Take(8))
            .ToListAsync(cancellationToken);

        return new AdminOverviewDto(
            await organizations.CountAsync(cancellationToken),
            await live.CountAsync(o => o.SubscriptionStatus == SubscriptionStatus.Active, cancellationToken),
            await live.CountAsync(o => o.SubscriptionStatus == SubscriptionStatus.Trial, cancellationToken),
            await live.CountAsync(o => (o.SubscriptionStatus == SubscriptionStatus.Active || o.SubscriptionStatus == SubscriptionStatus.Trial) && o.EndsOn <= in30Days, cancellationToken),
            await OrganizationUsers().CountAsync(cancellationToken),
            await identifiers.CountAsync(cancellationToken),
            await identifiers.CountAsync(i => i.Status == VerificationStatus.Pending, cancellationToken),
            await LiveTakedowns().CountAsync(t => t.Status == TakedownStatus.SubmittedToHost || t.Status == TakedownStatus.InReview, cancellationToken),
            recent);
    }

    // ── Organisations ──────────────────────────────────────────────────────────────────────────────────

    public async Task<PagedResult<OrganizationListItemDto>> ListOrganizationsAsync(OrganizationListQuery query, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = Organizations();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(o =>
                EF.Functions.ILike(o.Name, pattern, Like.EscapeCharacter)
                || (o.Reference != null && EF.Functions.ILike(o.Reference, pattern, Like.EscapeCharacter))
                || db.Identifiers.Any(i => i.OrganizationId == o.Id && !i.IsDeleted && (i.TypeCode == DomainType || i.TypeCode == SubdomainType || i.TypeCode == IpAddressType) && EF.Functions.ILike(i.Value, pattern, Like.EscapeCharacter)));
        }

        if (query.Plan is { } plan)
        {
            source = source.Where(o => o.Plan == plan);
        }

        source = query.Status switch
        {
            null => source,
            "Suspended" => source.Where(o => o.Status == OrganizationStatus.Suspended),
            "Expired" => source.Where(o => o.Status == OrganizationStatus.Active
                && (o.SubscriptionStatus == SubscriptionStatus.Expired
                    || ((o.SubscriptionStatus == SubscriptionStatus.Trial || o.SubscriptionStatus == SubscriptionStatus.Active) && o.EndsOn < today))),
            "Trial" => source.Where(o => o.Status == OrganizationStatus.Active && o.SubscriptionStatus == SubscriptionStatus.Trial && o.EndsOn >= today),
            "Active" => source.Where(o => o.Status == OrganizationStatus.Active && o.SubscriptionStatus == SubscriptionStatus.Active && o.EndsOn >= today),
            "Paused" => source.Where(o => o.Status == OrganizationStatus.Active && o.SubscriptionStatus == SubscriptionStatus.Paused),
            _ => source.Where(o => o.Status == OrganizationStatus.Active && o.SubscriptionStatus == SubscriptionStatus.Cancelled),
        };

        if (query.ExpiresWithinDays is { } days)
        {
            var limit = today.AddDays(days);
            source = source.Where(o => o.EndsOn <= limit
                && (o.SubscriptionStatus == SubscriptionStatus.Trial || o.SubscriptionStatus == SubscriptionStatus.Active));
        }

        var sort = SortSpec.Parse(query.Sort, OrganizationListQuery.SortFields, "name");
        var page = await PageAsync(source, sort, OrganizationSort, OrganizationRow(), query.ToPageRequest(), cancellationToken);

        return Map(page, r => new OrganizationListItemDto(
            r.Id,
            r.Reference,
            r.Name,
            r.RootDomain,
            r.Plan,
            r.ModuleCount,
            r.Amount,
            r.OnboardedOn,
            r.StartsOn,
            r.EndsOn,
            r.EndsOn.DayNumber - today.DayNumber,
            new UsageDto(r.OrgAdmins, r.Analysts, r.Identifiers),
            new AllowancesDto(r.OrgAdminAllowance, r.AnalystAllowance, r.IdentifierAllowance),
            r.Status,
            r.SubscriptionStatus,
            DisplayStatus(r.Status, r.SubscriptionStatus, r.EndsOn, today)));
    }

    public async Task<OrganizationDetailDto?> GetOrganizationAsync(Guid id, DateOnly today, CancellationToken cancellationToken)
    {
        var organization = await Organizations().SingleOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (organization is null)
        {
            return null;
        }

        var row = await Organizations().Where(o => o.Id == id).Select(OrganizationRow()).SingleAsync(cancellationToken);

        return new OrganizationDetailDto(
            organization.Id,
            organization.Reference,
            organization.Name,
            row.RootDomain,
            organization.OnboardedOn,
            organization.Plan,
            organization.Modules,
            organization.Term,
            organization.StartsOn,
            organization.EndsOn,
            organization.Amount,
            organization.EndsOn.DayNumber - today.DayNumber,
            organization.Status,
            organization.SubscriptionStatus,
            organization.DisplayStatus(today),
            organization.ScanningEnabled,
            organization.CanScan(today),
            new AllowancesDto(organization.OrgAdminAllowance, organization.AnalystAllowance, organization.IdentifierAllowance),
            new UsageDto(row.OrgAdmins, row.Analysts, row.Identifiers),
            organization.CreatedAt);
    }

    /// <summary>Subscription history entries read per organisation (years of changes fit easily).</summary>
    private const int MaxSubscriptionEvents = 5_000;

    public async Task<IReadOnlyList<SubscriptionEventDto>> GetSubscriptionHistoryAsync(
        Guid organizationId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        // Oldest first, so each entry is compared with the one before it ("what changed"), then filtered and reversed.
        var events = await db.SubscriptionEvents
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.OrganizationId == organizationId)
            .OrderByDescending(e => e.OccurredAt)
            .ThenByDescending(e => e.Id)
            .Take(MaxSubscriptionEvents)
            .ToListAsync(cancellationToken);
        events.Reverse();

        var actorIds = events.Where(e => e.CreatedBy is not null).Select(e => e.CreatedBy!.Value).Distinct().ToList();
        var actors = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => actorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);
        var moduleNames = await db.ModuleDefinitions.AsNoTracking().ToDictionaryAsync(m => m.Code, m => m.Name, cancellationToken);
        string ModuleName(string code) => moduleNames.TryGetValue(code, out var name) ? name : code;

        var result = new List<SubscriptionEventDto>(events.Count);
        SubscriptionEventDto? previous = null;
        foreach (var e in events)
        {
            var entry = new SubscriptionEventDto(
                e.Id,
                e.OccurredAt,
                e.Action,
                e.Plan,
                e.Modules,
                e.Term,
                e.StartsOn,
                e.EndsOn,
                e.Amount,
                e.Status,
                new AllowancesDto(e.OrgAdminAllowance, e.AnalystAllowance, e.IdentifierAllowance),
                e.CreatedBy is { } actor && actors.TryGetValue(actor, out var actorName) ? actorName : null,
                []);
            entry = entry with { Changes = SubscriptionChanges.Describe(previous, entry, ModuleName) };
            result.Add(entry);
            previous = entry;
        }

        return result
            .Where(e => (from is null || e.OccurredAt >= from) && (to is null || e.OccurredAt <= to))
            .Reverse()
            .ToList();
    }

    public async Task<IReadOnlyList<ModuleSettingDto>> GetModuleSettingsAsync(Guid organizationId, CancellationToken cancellationToken) =>
        await db.ModuleScanSettings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.OrganizationId == organizationId)
            .OrderBy(s => s.ModuleCode)
            .Select(s => new ModuleSettingDto(s.ModuleCode, s.Mode, s.LastRequestedAt))
            .ToListAsync(cancellationToken);

    // ── Users ──────────────────────────────────────────────────────────────────────────────────────────

    public async Task<PagedResult<AdminUserDto>> ListUsersAsync(UserListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = OrganizationUsers();

        if (query.OrganizationId is { } organizationId)
        {
            source = source.Where(u => u.OrganizationId == organizationId);
        }

        if (query.Role is { } role)
        {
            source = source.Where(u => u.Role == role);
        }

        if (query.Status is { } status)
        {
            source = source.Where(u => u.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(u =>
                EF.Functions.ILike(u.DisplayName, pattern, Like.EscapeCharacter)
                || EF.Functions.ILike(u.Email, pattern, Like.EscapeCharacter)
                || (u.Reference != null && EF.Functions.ILike(u.Reference, pattern, Like.EscapeCharacter)));
        }

        var sort = SortSpec.Parse(query.Sort, UserListQuery.SortFields, "name");
        return await PageAsync(source, sort, UserSort, UserRow(), query.ToPageRequest(), cancellationToken);
    }

    // ── Identifiers ────────────────────────────────────────────────────────────────────────────────────

    public async Task<PagedResult<IdentifierDto>> ListIdentifiersAsync(IdentifierListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = LiveIdentifiers();

        if (query.OrganizationId is { } organizationId)
        {
            source = source.Where(i => i.OrganizationId == organizationId);
        }

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var type = query.Type.Trim();
            source = source.Where(i => i.TypeCode == type);
        }

        if (query.Status is { } status)
        {
            source = source.Where(i => i.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(i => EF.Functions.ILike(i.Value, pattern, Like.EscapeCharacter));
        }

        // Default: verification queue first (Pending sorts before Rejected and Verified), newest first.
        var sort = SortSpec.Parse(query.Sort, IdentifierListQuery.SortFields, "status,-submittedAt");
        return await PageAsync(source, sort, IdentifierSort, IdentifierRow(), query.ToPageRequest(), cancellationToken);
    }

    public Task<IReadOnlyList<IdentifierTypeRule>> GetIdentifierTypesAsync(CancellationToken cancellationToken) =>
        referenceData.GetIdentifierTypesAsync(cancellationToken);

    // ── Takedowns ──────────────────────────────────────────────────────────────────────────────────────

    public async Task<PagedResult<TakedownDto>> ListTakedownsAsync(TakedownListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = LiveTakedowns();

        if (query.OrganizationId is { } organizationId)
        {
            source = source.Where(t => t.OrganizationId == organizationId);
        }

        if (query.Priority is { } priority)
        {
            source = source.Where(t => t.Priority == priority);
        }

        if (query.Status is { } status)
        {
            source = source.Where(t => t.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(t =>
                EF.Functions.ILike(t.Reference, pattern, Like.EscapeCharacter)
                || EF.Functions.ILike(t.Title, pattern, Like.EscapeCharacter)
                || EF.Functions.ILike(t.TargetUrl, pattern, Like.EscapeCharacter));
        }

        var sort = SortSpec.Parse(query.Sort, TakedownListQuery.SortFields, "-filedOn");
        return await PageAsync(source, sort, TakedownSort, TakedownRow(), query.ToPageRequest(), cancellationToken);
    }

    // ── Activity ───────────────────────────────────────────────────────────────────────────────────────

    public async Task<PagedResult<ActivityDto>> ListActivityAsync(ActivityListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = FilterActivity(query);

        var sort = SortSpec.Parse(query.Sort, ActivityListQuery.SortFields, "-occurredAt");
        var request = query.ToPageRequest();
        var total = await source.LongCountAsync(cancellationToken);
        List<ActivityDto> items = total <= request.Skip
            ? []
            : await ActivityRows(source.ApplySort(sort, ActivitySort).Skip(request.Skip).Take(request.PageSize)).ToListAsync(cancellationToken);

        return new PagedResult<ActivityDto>(items, request.Page, request.PageSize, total);
    }

    private IQueryable<AuditEntry> FilterActivity(ActivityListQuery query)
    {
        var source = db.AuditEntries.IgnoreQueryFilters().AsNoTracking();

        if (query.OrganizationId is { } organizationId)
        {
            source = source.Where(a => a.OrganizationId == organizationId);
        }
        else if (query.PlatformOnly == true)
        {
            source = source.Where(a => a.OrganizationId == null);
        }

        // PostgreSQL timestamptz parameters must be UTC (Npgsql refuses other offsets); the CPanel sends India time.
        if (query.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            source = source.Where(a => a.OccurredAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            source = source.Where(a => a.OccurredAt <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Like.Contains(query.Search);
            source = source.Where(a => EF.Functions.ILike(a.Summary, pattern, Like.EscapeCharacter));
        }

        return source;
    }

    public async Task<IReadOnlyList<ActivityDto>> ExportActivityAsync(ActivityListQuery query, int max, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var sort = SortSpec.Parse(query.Sort, ActivityListQuery.SortFields, "-occurredAt");
        return await ActivityRows(FilterActivity(query).ApplySort(sort, ActivitySort).Take(Math.Clamp(max, 1, 50_000)))
            .ToListAsync(cancellationToken);
    }

    // ── Shared pieces ──────────────────────────────────────────────────────────────────────────────────

    // IgnoreQueryFilters must be called on the root of a query and then applies to every sub-query in it, so each
    // admin query starts from one of these roots and repeats the soft-delete rule explicitly.

    private IQueryable<Organization> Organizations() =>
        db.Organizations.IgnoreQueryFilters().AsNoTracking().Where(o => !o.IsDeleted);

    /// <summary>Org Admins and Analysts of organisations that are not deleted (Super Admins are managed internally).</summary>
    private IQueryable<User> OrganizationUsers() =>
        db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.OrganizationId != null && db.Organizations.Any(o => o.Id == u.OrganizationId && !o.IsDeleted));

    private IQueryable<Identifier> LiveIdentifiers() =>
        db.Identifiers.IgnoreQueryFilters().AsNoTracking()
            .Where(i => !i.IsDeleted && db.Organizations.Any(o => o.Id == i.OrganizationId && !o.IsDeleted));

    private IQueryable<Takedown> LiveTakedowns() =>
        db.Takedowns.IgnoreQueryFilters().AsNoTracking()
            .Where(t => db.Organizations.Any(o => o.Id == t.OrganizationId && !o.IsDeleted));

    private IQueryable<ActivityDto> ActivityRows(IQueryable<AuditEntry> source) =>
        source.Select(a => new ActivityDto(
            a.Id,
            a.OccurredAt,
            a.OrganizationId,
            db.Organizations.Where(o => o.Id == a.OrganizationId).Select(o => o.Name).FirstOrDefault(),
            a.Action,
            a.Summary,
            a.ActorUserId,
            db.Users.Where(u => u.Id == a.ActorUserId).Select(u => u.DisplayName).FirstOrDefault()));

    private static string DisplayStatus(OrganizationStatus status, SubscriptionStatus subscription, DateOnly endsOn, DateOnly today) =>
        status == OrganizationStatus.Suspended
            ? "Suspended"
            : subscription is SubscriptionStatus.Trial or SubscriptionStatus.Active && today > endsOn
                ? nameof(SubscriptionStatus.Expired)
                : subscription.ToString();

    private static async Task<PagedResult<TRow>> PageAsync<TEntity, TRow>(
        IQueryable<TEntity> source,
        SortSpec sort,
        IReadOnlyDictionary<string, Expression<Func<TEntity, object?>>> sortMap,
        Expression<Func<TEntity, TRow>> projection,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var total = await source.LongCountAsync(cancellationToken);
        List<TRow> items = total <= page.Skip
            ? []
            : await source.ApplySort(sort, sortMap).Skip(page.Skip).Take(page.PageSize).Select(projection).ToListAsync(cancellationToken);
        return new PagedResult<TRow>(items, page.Page, page.PageSize, total);
    }

    private static PagedResult<TOut> Map<TIn, TOut>(PagedResult<TIn> page, Func<TIn, TOut> map) =>
        new(page.Items.Select(map).ToList(), page.Page, page.PageSize, page.TotalCount);

    // Rows projected in SQL; usage counts are correlated sub-queries per row of the current page only.
    // These projections are only used under a root that called IgnoreQueryFilters (see the roots above).

    private sealed record OrganizationRowData(
        Guid Id,
        string? Reference,
        string Name,
        string? RootDomain,
        PlanTier Plan,
        int ModuleCount,
        decimal Amount,
        DateOnly OnboardedOn,
        DateOnly StartsOn,
        DateOnly EndsOn,
        int OrgAdmins,
        int Analysts,
        int Identifiers,
        int OrgAdminAllowance,
        int AnalystAllowance,
        int IdentifierAllowance,
        OrganizationStatus Status,
        SubscriptionStatus SubscriptionStatus);

    private Expression<Func<Organization, OrganizationRowData>> OrganizationRow() =>
        o => new OrganizationRowData(
            o.Id,
            o.Reference,
            o.Name,
            db.Identifiers
                .Where(i => i.OrganizationId == o.Id && !i.IsDeleted && (i.TypeCode == DomainType || i.TypeCode == SubdomainType || i.TypeCode == IpAddressType))
                .OrderBy(i => i.Status == VerificationStatus.Verified ? 0 : 1)
                .ThenBy(i => i.TypeCode == DomainType ? 0 : i.TypeCode == SubdomainType ? 1 : 2)
                .ThenBy(i => i.CreatedAt)
                .Select(i => i.Value)
                .FirstOrDefault(),
            o.Plan,
            o.Modules.Count,
            o.Amount,
            o.OnboardedOn,
            o.StartsOn,
            o.EndsOn,
            db.Users.Count(u => u.OrganizationId == o.Id && u.Role == UserRole.OrgAdmin && u.Status != UserStatus.Disabled),
            db.Users.Count(u => u.OrganizationId == o.Id && u.Role == UserRole.Analyst && u.Status != UserStatus.Disabled),
            db.Identifiers.Count(i => i.OrganizationId == o.Id && !i.IsDeleted && i.Status != VerificationStatus.Rejected),
            o.OrgAdminAllowance,
            o.AnalystAllowance,
            o.IdentifierAllowance,
            o.Status,
            o.SubscriptionStatus);

    private Expression<Func<User, AdminUserDto>> UserRow() =>
        u => new AdminUserDto(
            u.Id,
            u.Reference,
            u.DisplayName,
            u.Email,
            u.Role,
            u.Status,
            u.OrganizationId,
            db.Organizations.Where(o => o.Id == u.OrganizationId).Select(o => o.Name).FirstOrDefault(),
            u.InvitationSentAt,
            u.InvitationExpiresAt,
            u.InvitationCount,
            u.LastSignInAt,
            u.MfaEnabledAt != null,
            u.CreatedAt,
            db.EmailMessages.Where(m => m.UserId == u.Id).OrderByDescending(m => m.CreatedAt).Select(m => (EmailStatus?)m.Status).FirstOrDefault(),
            db.EmailMessages.Where(m => m.UserId == u.Id).OrderByDescending(m => m.CreatedAt).Select(m => m.LastError).FirstOrDefault());

    private Expression<Func<Identifier, IdentifierDto>> IdentifierRow() =>
        i => new IdentifierDto(
            i.Id,
            i.OrganizationId,
            db.Organizations.Where(o => o.Id == i.OrganizationId).Select(o => o.Name).FirstOrDefault() ?? string.Empty,
            i.TypeCode,
            db.IdentifierTypes.Where(t => t.Code == i.TypeCode).Select(t => t.Name).FirstOrDefault() ?? i.TypeCode,
            i.Value,
            i.Status,
            i.CreatedAt,
            i.ReviewedAt,
            i.ReviewNote,
            i.LastScannedAt);

    private Expression<Func<Takedown, TakedownDto>> TakedownRow() =>
        t => new TakedownDto(
            t.Id,
            t.Reference,
            t.OrganizationId,
            db.Organizations.Where(o => o.Id == t.OrganizationId).Select(o => o.Name).FirstOrDefault() ?? string.Empty,
            db.Identifiers
                .Where(i => i.OrganizationId == t.OrganizationId && !i.IsDeleted && (i.TypeCode == DomainType || i.TypeCode == SubdomainType || i.TypeCode == IpAddressType))
                .OrderBy(i => i.TypeCode == DomainType ? 0 : i.TypeCode == SubdomainType ? 1 : 2)
                .ThenBy(i => i.CreatedAt)
                .Select(i => i.Value)
                .FirstOrDefault(),
            t.Title,
            t.Vector,
            t.TargetUrl,
            t.Priority,
            t.Status,
            t.FiledOn,
            t.DueOn,
            t.LatestNote,
            t.ResolvedAt);

    private static readonly Dictionary<string, Expression<Func<Organization, object?>>> OrganizationSort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = o => o.Name,
        ["reference"] = o => o.Reference,
        ["plan"] = o => o.Plan,
        ["amount"] = o => o.Amount,
        ["endsOn"] = o => o.EndsOn,
        ["onboardedOn"] = o => o.OnboardedOn,
        ["createdAt"] = o => o.CreatedAt,
        ["id"] = o => o.Id,
    };

    private static readonly Dictionary<string, Expression<Func<User, object?>>> UserSort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = u => u.DisplayName,
        ["email"] = u => u.Email,
        ["reference"] = u => u.Reference,
        ["role"] = u => u.Role,
        ["status"] = u => u.Status,
        ["createdAt"] = u => u.CreatedAt,
        ["lastSignInAt"] = u => u.LastSignInAt,
        ["id"] = u => u.Id,
    };

    private static readonly Dictionary<string, Expression<Func<Identifier, object?>>> IdentifierSort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["value"] = i => i.Value,
        ["type"] = i => i.TypeCode,
        ["status"] = i => i.Status,
        ["submittedAt"] = i => i.CreatedAt,
        ["lastScannedAt"] = i => i.LastScannedAt,
        ["id"] = i => i.Id,
    };

    private static readonly Dictionary<string, Expression<Func<Takedown, object?>>> TakedownSort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["reference"] = t => t.Reference,
        ["priority"] = t => t.Priority == TakedownPriority.Critical ? 0 : t.Priority == TakedownPriority.High ? 1 : t.Priority == TakedownPriority.Medium ? 2 : 3,
        ["status"] = t => t.Status,
        ["filedOn"] = t => t.FiledOn,
        ["dueOn"] = t => t.DueOn,
        ["id"] = t => t.Id,
    };

    private static readonly Dictionary<string, Expression<Func<AuditEntry, object?>>> ActivitySort = new(StringComparer.OrdinalIgnoreCase)
    {
        ["occurredAt"] = a => a.OccurredAt,
        ["id"] = a => a.Id,
    };
}