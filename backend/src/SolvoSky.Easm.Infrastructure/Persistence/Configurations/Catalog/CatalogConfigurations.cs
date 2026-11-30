using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Infrastructure.Persistence.Seed;

namespace SolvoSky.Easm.Infrastructure.Persistence.Configurations.Catalog;

// Schema "catalog": platform-wide catalogues (ADR 0002). Codes are unique and lower-case.

internal sealed class ModuleDefinitionConfiguration : IEntityTypeConfiguration<ModuleDefinition>
{
    public void Configure(EntityTypeBuilder<ModuleDefinition> builder)
    {
        builder.ToTable("module_definitions", Schemas.Catalog);

        builder.Property(m => m.Code).HasMaxLength(64).IsRequired();
        builder.Property(m => m.Name).HasMaxLength(100).IsRequired();
        builder.Property(m => m.Description).HasMaxLength(500);
        builder.Property(m => m.IconKey).HasMaxLength(64).IsRequired();
        builder.Property(m => m.RouteKey).HasMaxLength(64).IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.HasIndex(m => m.Code).IsUnique().HasDatabaseName("ux_module_definitions_code");

        builder.HasMany(m => m.SubModules)
            .WithOne()
            .HasForeignKey(s => s.ModuleDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(m => m.SubModules).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasData(CatalogSeed.Modules());
    }
}

internal sealed class SubModuleDefinitionConfiguration : IEntityTypeConfiguration<SubModuleDefinition>
{
    public void Configure(EntityTypeBuilder<SubModuleDefinition> builder)
    {
        builder.ToTable("sub_module_definitions", Schemas.Catalog);

        builder.Property(s => s.Code).HasMaxLength(64).IsRequired();
        builder.Property(s => s.Name).HasMaxLength(100).IsRequired();
        builder.Property(s => s.RouteKey).HasMaxLength(64).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.HasIndex(s => new { s.ModuleDefinitionId, s.Code }).IsUnique().HasDatabaseName("ux_sub_module_definitions_module_code");

        builder.HasMany(s => s.Columns)
            .WithOne()
            .HasForeignKey(c => c.SubModuleDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(s => s.Columns).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasData(CatalogSeed.SubModules());
    }
}

internal sealed class ColumnDefinitionConfiguration : IEntityTypeConfiguration<ColumnDefinition>
{
    public void Configure(EntityTypeBuilder<ColumnDefinition> builder)
    {
        builder.ToTable("column_definitions", Schemas.Catalog);

        builder.Property(c => c.Key).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Header).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();

        builder.HasIndex(c => new { c.SubModuleDefinitionId, c.Key }).IsUnique().HasDatabaseName("ux_column_definitions_sub_module_key");

        builder.HasData(CatalogSeed.Columns());
    }
}

internal sealed class IdentifierTypeDefinitionConfiguration : IEntityTypeConfiguration<IdentifierTypeDefinition>
{
    public void Configure(EntityTypeBuilder<IdentifierTypeDefinition> builder)
    {
        builder.ToTable("identifier_types", Schemas.Catalog);

        builder.Property(t => t.Code).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(100).IsRequired();
        builder.Property(t => t.ValidationRule).HasMaxLength(64).IsRequired();

        builder.HasIndex(t => t.Code).IsUnique().HasDatabaseName("ux_identifier_types_code");

        builder.HasData(CatalogSeed.IdentifierTypes());
    }
}

internal sealed class PermissionDefinitionConfiguration : IEntityTypeConfiguration<PermissionDefinition>
{
    public void Configure(EntityTypeBuilder<PermissionDefinition> builder)
    {
        builder.ToTable("permissions", Schemas.Catalog);

        builder.Property(p => p.Code).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(150).IsRequired();
        builder.Property(p => p.Category).HasMaxLength(64).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(500);

        builder.HasIndex(p => p.Code).IsUnique().HasDatabaseName("ux_permissions_code");

        builder.HasData(CatalogSeed.Permissions());
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions", Schemas.Catalog);

        builder.Property(r => r.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.PermissionCode).HasMaxLength(100).IsRequired();

        builder.HasIndex(r => new { r.Role, r.PermissionCode }).IsUnique().HasDatabaseName("ux_role_permissions_role_permission");

        // Only codes from the permission catalogue can be granted.
        builder.HasOne<PermissionDefinition>()
            .WithMany()
            .HasForeignKey(r => r.PermissionCode)
            .HasPrincipalKey(p => p.Code)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(CatalogSeed.RolePermissions());
    }
}

internal sealed class PlatformSettingConfiguration : IEntityTypeConfiguration<PlatformSetting>
{
    public void Configure(EntityTypeBuilder<PlatformSetting> builder)
    {
        builder.ToTable("platform_settings", Schemas.Catalog);

        builder.Property(s => s.Key).HasMaxLength(100).IsRequired();
        builder.Property(s => s.Value).HasMaxLength(1000).IsRequired();
        builder.Property(s => s.ValueType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(500);

        builder.HasIndex(s => s.Key).IsUnique().HasDatabaseName("ux_platform_settings_key");

        builder.HasData(CatalogSeed.PlatformSettings());
    }
}

internal sealed class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlag>
{
    public void Configure(EntityTypeBuilder<FeatureFlag> builder)
    {
        builder.ToTable("feature_flags", Schemas.Catalog);

        builder.Property(f => f.Key).HasMaxLength(100).IsRequired();
        builder.Property(f => f.Description).HasMaxLength(500);

        builder.HasIndex(f => f.Key).IsUnique().HasDatabaseName("ux_feature_flags_key");

        builder.HasData(CatalogSeed.FeatureFlags());
    }
}