namespace SolvoSky.Easm.Domain.Common;

/// <summary>
/// Base class for all persisted entities (docs/foundation/12-database.md):
/// Guid v7 ID, UTC audit columns (set automatically on save) and an optimistic concurrency token.
/// </summary>
public abstract class Entity
{
    protected Entity()
    {
        Id = Guid.CreateVersion7();
    }

    protected Entity(Guid id)
    {
        Id = id != Guid.Empty ? id : throw new ArgumentException("An entity ID must not be empty.", nameof(id));
    }

    public Guid Id { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>User who created the row; null for system or Worker actions.</summary>
    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    /// <summary>Concurrency token mapped to PostgreSQL's <c>xmin</c> system column (409 on conflicting updates).</summary>
    public uint Version { get; private set; }
}

/// <summary>
/// Data owned by exactly one organisation. A global query filter restricts every query to the current
/// organisation; inserts without (or with another) organisation are rejected (SRS NFR-SEC-01, SEC-AZ-04).
/// </summary>
public interface ITenantOwned
{
    Guid OrganizationId { get; }
}

/// <summary>Rows that are hidden instead of deleted because history matters (foundation 12).</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }

    DateTimeOffset? DeletedAt { get; }
}
