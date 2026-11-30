using System.Linq.Expressions;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Domain.Common;
using SolvoSky.Easm.Domain.Identity;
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

    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<User> Users => Set<User>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();

    /// <summary>ASP.NET Core Data Protection key ring (encrypts MFA secrets and step tokens).</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EasmDbContext).Assembly);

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