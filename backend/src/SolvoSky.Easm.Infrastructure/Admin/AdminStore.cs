using System.Globalization;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Common;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Admin;

/// <summary>
/// Write-side data access for the CPanel. Platform administration works across organisations, so tenant-owned
/// tables are read with <c>IgnoreQueryFilters()</c>; the soft-delete rule is then applied explicitly.
/// Only reachable from handlers behind the Super Admin policy.
/// </summary>
internal sealed class AdminStore(EasmDbContext db, AdminReferenceData referenceData) : IAdminStore
{
    public Task<Organization?> FindOrganizationAsync(Guid id, CancellationToken cancellationToken) =>
        db.Organizations.SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    /// <summary>Case-insensitive match (ILIKE with the input escaped, so % and _ are literal).</summary>
    public Task<bool> OrganizationNameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Organizations.AnyAsync(o => EF.Functions.ILike(o.Name, Like.Escape(name), Like.EscapeCharacter) && o.Id != exceptId, cancellationToken);

    public async Task<string> NextReferenceAsync(ReferenceKind kind, int year, CancellationToken cancellationToken)
    {
        // Constant SQL per kind – no user input is ever part of the statement.
        var (sql, prefix, digits) = kind switch
        {
            ReferenceKind.Organization => ("SELECT nextval('tenancy.organization_reference_seq') AS \"Value\"", "ORG", 2),
            ReferenceKind.User => ("SELECT nextval('identity.user_reference_seq') AS \"Value\"", "UR", 2),
            ReferenceKind.Takedown => ("SELECT nextval('operations.takedown_reference_seq') AS \"Value\"", "TKD", 3),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        var next = await db.Database.SqlQueryRaw<long>(sql).SingleAsync(cancellationToken);
        return string.Create(CultureInfo.InvariantCulture, $"{prefix}-{year}-{next.ToString(new string('0', digits), CultureInfo.InvariantCulture)}");
    }

    public async Task<OrganizationUsage> GetUsageAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var seats = await db.Users
            .Where(u => u.OrganizationId == organizationId && u.Status != UserStatus.Disabled)
            .GroupBy(u => u.Role)
            .Select(g => new { Role = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var identifiers = await db.Identifiers
            .IgnoreQueryFilters()
            .CountAsync(i => i.OrganizationId == organizationId && !i.IsDeleted && i.Status != VerificationStatus.Rejected, cancellationToken);

        return new OrganizationUsage(
            seats.Where(s => s.Role == UserRole.OrgAdmin).Sum(s => s.Count),
            seats.Where(s => s.Role == UserRole.Analyst).Sum(s => s.Count),
            identifiers);
    }

    public async Task<ISeatChangeScope> BeginSeatChangeAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Row lock held until commit/rollback: a second seat change of the same organisation waits here, then reads
            // the usage that includes the first one. Parameterised; nothing else is locked.
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM tenancy.organizations WHERE id = {organizationId} FOR UPDATE", cancellationToken);
            return new SeatChangeScope(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<int> CountUsersCreatedSinceAsync(Guid organizationId, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.Users.CountAsync(u => u.OrganizationId == organizationId && u.CreatedAt >= since, cancellationToken);

    public Task<User?> FindUserAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<bool> EmailExistsAsync(string normalisedEmail, Guid? exceptUserId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Email == normalisedEmail && u.Id != exceptUserId, cancellationToken);

    public async Task<IReadOnlyList<User>> GetOrganizationUsersAsync(Guid organizationId, CancellationToken cancellationToken) =>
        await db.Users.Where(u => u.OrganizationId == organizationId).ToListAsync(cancellationToken);

    public Task<Identifier?> FindIdentifierAsync(Guid id, CancellationToken cancellationToken) =>
        db.Identifiers.IgnoreQueryFilters().SingleOrDefaultAsync(i => i.Id == id && !i.IsDeleted, cancellationToken);

    public async Task<IReadOnlySet<string>> GetIdentifierKeysAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var keys = await db.Identifiers
            .IgnoreQueryFilters()
            .Where(i => i.OrganizationId == organizationId && !i.IsDeleted)
            .Select(i => i.TypeCode + "|" + i.Value)
            .ToListAsync(cancellationToken);
        return keys.ToHashSet(StringComparer.Ordinal);
    }

    public async Task<IReadOnlySet<string>> GetIdentifierKeysOfOtherOrganizationsAsync(Guid organizationId, IReadOnlyCollection<string> values, CancellationToken cancellationToken)
    {
        if (values.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var list = values.Distinct(StringComparer.Ordinal).ToList();
        var keys = await db.Identifiers
            .IgnoreQueryFilters()
            .Where(i => i.OrganizationId != organizationId && !i.IsDeleted && i.Status != VerificationStatus.Rejected && list.Contains(i.Value)
                // Identifiers of deleted organisations are kept for history but no longer belong to anyone.
                // (IgnoreQueryFilters on the root applies to this sub-query too; the deleted flag is checked explicitly.)
                && db.Organizations.Any(o => o.Id == i.OrganizationId && !o.IsDeleted))
            .Select(i => i.TypeCode + "|" + i.Value)
            .ToListAsync(cancellationToken);
        return keys.ToHashSet(StringComparer.Ordinal);
    }

    public Task<IReadOnlyList<IdentifierTypeRule>> GetIdentifierTypesAsync(CancellationToken cancellationToken) =>
        referenceData.GetIdentifierTypesAsync(cancellationToken);

    public Task<IReadOnlySet<string>> GetModuleCodesAsync(CancellationToken cancellationToken) =>
        referenceData.GetModuleCodesAsync(cancellationToken);

    public Task<ModuleScanSetting?> FindScanSettingAsync(Guid organizationId, string moduleCode, CancellationToken cancellationToken) =>
        db.ModuleScanSettings.IgnoreQueryFilters().SingleOrDefaultAsync(s => s.OrganizationId == organizationId && s.ModuleCode == moduleCode, cancellationToken);

    public Task<Takedown?> FindTakedownAsync(Guid id, CancellationToken cancellationToken) =>
        db.Takedowns.IgnoreQueryFilters().SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public void Add(Organization organization) => db.Organizations.Add(organization);

    public void Add(SubscriptionEvent subscriptionEvent) => db.SubscriptionEvents.Add(subscriptionEvent);

    public void Add(User user) => db.Users.Add(user);

    public void Add(Identifier identifier) => db.Identifiers.Add(identifier);

    public void Add(ModuleScanSetting setting) => db.ModuleScanSettings.Add(setting);

    public void Add(Takedown takedown) => db.Takedowns.Add(takedown);

    public void Add(AuditEntry entry) => db.AuditEntries.Add(entry);

    public void Remove(Organization organization) => MarkDeleted(organization);

    public void Remove(Identifier identifier) => MarkDeleted(identifier);

    public async Task<int> RemoveWithResultsAsync(Identifier identifier, Action<int> beforeSave, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        ArgumentNullException.ThrowIfNull(beforeSave);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // results.purge_identifier_results (migration 000012): deletes only this organisation's results of this
        // identifier, inside the database, including the append-only finding history of those results.
        var findings = await db.Database
            .SqlQuery<int>($"SELECT results.purge_identifier_results({identifier.OrganizationId}, {identifier.Id}) AS \"Value\"")
            .SingleAsync(cancellationToken);

        MarkDeleted(identifier);
        beforeSave(findings);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return findings;
    }

    public async Task<int> RemoveWithResultsAsync(Organization organization, Action<int> beforeSave, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(beforeSave);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // results.purge_organization_results (migration 000013): deletes only this organisation's scan results.
        var findings = await db.Database
            .SqlQuery<int>($"SELECT results.purge_organization_results({organization.Id}) AS \"Value\"")
            .SingleAsync(cancellationToken);

        // Screen activity (who opened or clicked what, from which address) goes with the organisation's data.
        await db.UiEvents.IgnoreQueryFilters()
            .Where(e => e.OrganizationId == organization.Id)
            .ExecuteDeleteAsync(cancellationToken);

        MarkDeleted(organization);
        beforeSave(findings);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return findings;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    /// <summary>
    /// Soft delete without <c>DbSet.Remove</c>: marking a principal Deleted makes EF null the foreign keys of its tracked
    /// dependents (e.g. an organisation's users) before the interceptor can turn the delete into an update. The
    /// interceptor stamps <c>DeletedAt</c> when it sees the flag change.
    /// </summary>
    private void MarkDeleted<T>(T entity)
        where T : class, ISoftDeletable
    {
        db.Entry(entity).Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = true;
    }
}

/// <summary>Builds safe LIKE/ILIKE patterns from user input (wildcards in the input are matched literally).</summary>
internal static class Like
{
    public const string EscapeCharacter = "\\";

    public static string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    public static string Contains(string value) => "%" + Escape(value.Trim()) + "%";
}