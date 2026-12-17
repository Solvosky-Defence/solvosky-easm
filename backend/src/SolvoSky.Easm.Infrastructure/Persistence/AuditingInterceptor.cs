using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Common;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Infrastructure.Persistence;

/// <summary>
/// On every save (foundation 12, SEC-AZ-04):
/// sets UTC audit columns and user IDs; turns deletes of soft-deletable rows into updates;
/// fills or checks the organisation of tenant-owned rows and blocks cross-tenant writes;
/// forbids moving a row to another organisation; stamps new audit-log rows with the client's IP address.
/// </summary>
internal sealed class AuditingInterceptor(
    ICurrentUser currentUser,
    ICurrentOrganization currentOrganization,
    IClock clock,
    IClientAddress clientAddress)
    : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = clock.UtcNow;
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<Entity>().ToList())
        {
            // Append-only records: the audit log, the subscription history and finding history are never changed or deleted.
            // Asset change history is never edited either (old rows are removed only by the retention job, in bulk).
            if (entry.Entity is AuditEntry or SubscriptionEvent or FindingEvent or AssetObservation && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException($"{entry.Entity.GetType().Name} records are append-only.");
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(e => e.CreatedAt).CurrentValue = now;
                    entry.Property(e => e.CreatedBy).CurrentValue = userId;
                    SetUpdated(entry, now, userId);
                    GuardTenantOnInsert(entry);
                    StampIpAddress(entry);
                    break;

                case EntityState.Modified:
                    entry.Property(e => e.CreatedAt).IsModified = false;
                    entry.Property(e => e.CreatedBy).IsModified = false;
                    if (entry.Entity is ISoftDeletable { IsDeleted: true, DeletedAt: null })
                    {
                        entry.Property(nameof(ISoftDeletable.DeletedAt)).CurrentValue = now; // soft delete via the flag
                    }

                    SetUpdated(entry, now, userId);
                    GuardTenantOnUpdate(entry);
                    break;

                case EntityState.Deleted when entry.Entity is ISoftDeletable:
                    entry.State = EntityState.Modified;
                    entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = true;
                    entry.Property(nameof(ISoftDeletable.DeletedAt)).CurrentValue = now;
                    SetUpdated(entry, now, userId);
                    GuardTenantOnUpdate(entry);
                    break;

                case EntityState.Deleted:
                    GuardTenantOnUpdate(entry);
                    break;
            }
        }
    }

    /// <summary>A new audit row without an address gets the request's (sign-ins already carry their own).</summary>
    private void StampIpAddress(EntityEntry<Entity> entry)
    {
        if (entry.Entity is AuditEntry { IpAddress: null })
        {
            entry.Property(nameof(AuditEntry.IpAddress)).CurrentValue = AuditEntry.NormalizeIp(clientAddress.IpAddress);
        }
    }

    private static void SetUpdated(EntityEntry<Entity> entry, DateTimeOffset now, Guid? userId)
    {
        entry.Property(e => e.UpdatedAt).CurrentValue = now;
        entry.Property(e => e.UpdatedBy).CurrentValue = userId;
    }

    private void GuardTenantOnInsert(EntityEntry<Entity> entry)
    {
        if (entry.Entity is not ITenantOwned)
        {
            return;
        }

        var organization = entry.Property(nameof(ITenantOwned.OrganizationId));
        var value = (Guid)organization.CurrentValue!;
        var current = currentOrganization.OrganizationId;

        if (value == Guid.Empty)
        {
            organization.CurrentValue = current
                ?? throw new InvalidOperationException($"{entry.Entity.GetType().Name} is tenant-owned and needs an organisation.");
            return;
        }

        if (current is { } currentId && currentId != value && !currentUser.IsSuperAdmin)
        {
            throw new InvalidOperationException("Writing data of another organisation is not allowed.");
        }
    }

    private void GuardTenantOnUpdate(EntityEntry<Entity> entry)
    {
        if (entry.Entity is not ITenantOwned)
        {
            return;
        }

        var organization = entry.Property(nameof(ITenantOwned.OrganizationId));
        if (organization.IsModified && !Equals(organization.OriginalValue, organization.CurrentValue))
        {
            throw new InvalidOperationException("The organisation of an existing row cannot be changed.");
        }

        if (currentOrganization.OrganizationId is { } currentId
            && (Guid)organization.CurrentValue! != currentId
            && !currentUser.IsSuperAdmin)
        {
            throw new InvalidOperationException("Writing data of another organisation is not allowed.");
        }
    }
}