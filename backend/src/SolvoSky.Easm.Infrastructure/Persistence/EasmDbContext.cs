using System.Linq.Expressions;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Domain.Common;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context (docs/foundation/12). Schemas per area, snake_case names, xmin concurrency,
/// and global query filters for tenant isolation and soft delete.
/// Cross-tenant (Super Admin platform) queries must use <c>IgnoreQueryFilters()</c> in dedicated admin handlers.
/// </summary>
public sealed class EasmDbContext(DbContextOptions<EasmDbContext> options, ICurrentOrganization currentOrganization)
    : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>Read by the tenant query filter for every query of this context instance.</summary>
    public Guid? CurrentOrganizationId => currentOrganization.OrganizationId;

    public DbSet<ModuleDefinition> ModuleDefinitions => Set<ModuleDefinition>();

    public DbSet<SubModuleDefinition> SubModuleDefinitions => Set<SubModuleDefinition>();

    public DbSet<ColumnDefinition> ColumnDefinitions => Set<ColumnDefinition>();

    public DbSet<IdentifierTypeDefinition> IdentifierTypes => Set<IdentifierTypeDefinition>();

    public DbSet<PermissionDefinition> Permissions => Set<PermissionDefinition>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<SubscriptionEvent> SubscriptionEvents => Set<SubscriptionEvent>();

    public DbSet<Identifier> Identifiers => Set<Identifier>();

    public DbSet<ModuleScanSetting> ModuleScanSettings => Set<ModuleScanSetting>();

    public DbSet<ScanJob> ScanJobs => Set<ScanJob>();

    public DbSet<ScanStep> ScanSteps => Set<ScanStep>();

    public DbSet<Asset> Assets => Set<Asset>();

    public DbSet<WhoisRecord> WhoisRecords => Set<WhoisRecord>();

    public DbSet<Finding> Findings => Set<Finding>();

    public DbSet<FindingEvent> FindingEvents => Set<FindingEvent>();

    public DbSet<AssetObservation> AssetObservations => Set<AssetObservation>();

    public DbSet<FindingScan> FindingScans => Set<FindingScan>();

    public DbSet<IpLocation> IpLocations => Set<IpLocation>();

    public DbSet<Takedown> Takedowns => Set<Takedown>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<PageView> PageViews => Set<PageView>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();

    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();

    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();

    /// <summary>ASP.NET Core Data Protection key ring (encrypts MFA secrets and step tokens).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EasmDbContext).Assembly);

        // Human-friendly references (ORG-2026-01, UR-2026-01, TKD-2026-001): one gap-tolerant sequence each.
        modelBuilder.HasSequence<long>(ReferenceSequences.Organization, Schemas.Tenancy);
        modelBuilder.HasSequence<long>(ReferenceSequences.User, Schemas.Identity);
        modelBuilder.HasSequence<long>(ReferenceSequences.Takedown, Schemas.Operations);

        ConfigureBaseEntities(modelBuilder);
        ApplyGlobalQueryFilters(modelBuilder);

        // Must run last, after all names are known.
        modelBuilder.ApplySnakeCaseNames();
    }

    private static void ConfigureBaseEntities(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
        {
            var builder = modelBuilder.Entity(entityType.ClrType);

            builder.HasKey(nameof(Entity.Id));
            builder.Property(nameof(Entity.Id)).ValueGeneratedNever();
            builder.Property(nameof(Entity.CreatedAt)).IsRequired();
            builder.Property(nameof(Entity.UpdatedAt)).IsRequired();

            // PostgreSQL system column xmin as optimistic concurrency token (no extra column).
            builder.Property(nameof(Entity.Version))
                .HasColumnName("xmin")
                .HasColumnType("xid")
                .IsRowVersion();
        }
    }

    private void ApplyGlobalQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            var isTenantOwned = typeof(ITenantOwned).IsAssignableFrom(clrType);
            var isSoftDeletable = typeof(ISoftDeletable).IsAssignableFrom(clrType);
            if (!isTenantOwned && !isSoftDeletable)
            {
                continue;
            }

            var entity = Expression.Parameter(clrType, "e");
            Expression? body = null;

            if (isTenantOwned)
            {
                // e => (Guid?)e.OrganizationId == this.CurrentOrganizationId   (null organisation → no rows)
                var organizationId = Expression.Convert(Expression.Property(entity, nameof(ITenantOwned.OrganizationId)), typeof(Guid?));
                var current = Expression.Property(Expression.Constant(this), nameof(CurrentOrganizationId));
                body = Expression.Equal(organizationId, current);
            }

            if (isSoftDeletable)
            {
                var notDeleted = Expression.Not(Expression.Property(entity, nameof(ISoftDeletable.IsDeleted)));
                body = body is null ? notDeleted : Expression.AndAlso(body, notDeleted);
            }

            modelBuilder.Entity(clrType).HasQueryFilter(Expression.Lambda(body!, entity));
        }
    }
}
/// <summary>Names of the reference-number sequences (see <see cref="EasmDbContext"/>).</summary>
internal static class ReferenceSequences
{
    public const string Organization = "organization_reference_seq";
    public const string User = "user_reference_seq";
    public const string Takedown = "takedown_reference_seq";
}