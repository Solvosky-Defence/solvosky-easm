using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Operations;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Infrastructure.Persistence.Configurations.Admin;

// Tables behind the Super Admin Panel. Every list the CPanel shows has an index starting with organization_id
// or with its main sort column (docs/foundation/14).

internal sealed class SubscriptionEventConfiguration : IEntityTypeConfiguration<SubscriptionEvent>
{
    public void Configure(EntityTypeBuilder<SubscriptionEvent> builder)
    {
        builder.ToTable("subscription_events", Schemas.Tenancy);

        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(e => e.Plan).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.Term).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.Amount).HasPrecision(14, 2);
        builder.PrimitiveCollection(e => e.Modules).IsRequired();

        builder.HasIndex(e => new { e.OrganizationId, e.OccurredAt }).HasDatabaseName("ix_subscription_events_organization_occurred");
        builder.HasOne<Organization>().WithMany().HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class IdentifierConfiguration : IEntityTypeConfiguration<Identifier>
{
    public void Configure(EntityTypeBuilder<Identifier> builder)
    {
        builder.ToTable("identifiers", Schemas.Scope);

        builder.Property(i => i.TypeCode).HasMaxLength(Identifier.TypeCodeMaxLength).IsRequired();
        builder.Property(i => i.Value).HasMaxLength(Identifier.ValueMaxLength).IsRequired();
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(i => i.ReviewNote).HasMaxLength(Identifier.NoteMaxLength);

        // One live entry per value and type within an organisation; removed (soft-deleted) rows do not block re-adding.
        builder.HasIndex(i => new { i.OrganizationId, i.TypeCode, i.Value })
            .IsUnique()
            .HasFilter("is_deleted = false")
            .HasDatabaseName("ux_identifiers_organization_type_value");
        builder.HasIndex(i => new { i.OrganizationId, i.Status }).HasDatabaseName("ix_identifiers_organization_status");
        builder.HasIndex(i => new { i.Status, i.CreatedAt }).HasDatabaseName("ix_identifiers_status_created");

        builder.HasOne<Organization>().WithMany().HasForeignKey(i => i.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ModuleScanSettingConfiguration : IEntityTypeConfiguration<ModuleScanSetting>
{
    public void Configure(EntityTypeBuilder<ModuleScanSetting> builder)
    {
        builder.ToTable("module_scan_settings", Schemas.Scanning);

        builder.Property(s => s.ModuleCode).HasMaxLength(ModuleScanSetting.ModuleCodeMaxLength).IsRequired();
        builder.Property(s => s.Mode).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.HasIndex(s => new { s.OrganizationId, s.ModuleCode }).IsUnique().HasDatabaseName("ux_module_scan_settings_organization_module");
        builder.HasOne<Organization>().WithMany().HasForeignKey(s => s.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TakedownConfiguration : IEntityTypeConfiguration<Takedown>
{
    public void Configure(EntityTypeBuilder<Takedown> builder)
    {
        builder.ToTable("takedowns", Schemas.Operations, table =>
            table.HasCheckConstraint("ck_takedowns_dates", "due_on >= filed_on"));

        builder.Property(t => t.Reference).HasMaxLength(Takedown.ReferenceMaxLength).IsRequired();
        builder.Property(t => t.Title).HasMaxLength(Takedown.TitleMaxLength).IsRequired();
        builder.Property(t => t.Vector).HasMaxLength(Takedown.VectorMaxLength).IsRequired();
        builder.Property(t => t.TargetUrl).HasMaxLength(Takedown.TargetMaxLength).IsRequired();
        builder.Property(t => t.Priority).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(t => t.LatestNote).HasMaxLength(Takedown.NoteMaxLength);

        builder.HasIndex(t => t.Reference).IsUnique().HasDatabaseName("ux_takedowns_reference");
        builder.HasIndex(t => new { t.OrganizationId, t.Status }).HasDatabaseName("ix_takedowns_organization_status");
        builder.HasIndex(t => t.FiledOn).HasDatabaseName("ix_takedowns_filed_on");
        builder.HasOne<Organization>().WithMany().HasForeignKey(t => t.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("entries", Schemas.Audit);

        builder.Property(e => e.Action).HasMaxLength(AuditEntry.ActionMaxLength).IsRequired();
        builder.Property(e => e.Summary).HasMaxLength(AuditEntry.SummaryMaxLength).IsRequired();
        builder.Property(e => e.TargetType).HasMaxLength(AuditEntry.TargetTypeMaxLength);
        builder.Property(e => e.IpAddress).HasMaxLength(AuditEntry.IpAddressMaxLength);

        // No foreign keys: audit rows outlive the things they describe.
        builder.HasIndex(e => e.OccurredAt).HasDatabaseName("ix_audit_entries_occurred");
        builder.HasIndex(e => new { e.OrganizationId, e.OccurredAt }).HasDatabaseName("ix_audit_entries_organization_occurred");
    }
}

internal sealed class UiEventConfiguration : IEntityTypeConfiguration<UiEvent>
{
    public void Configure(EntityTypeBuilder<UiEvent> builder)
    {
        builder.ToTable("ui_events", Schemas.Audit);

        builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.Path).HasMaxLength(UiEvent.PathMaxLength).IsRequired();
        builder.Property(e => e.Title).HasMaxLength(UiEvent.TitleMaxLength).IsRequired();
        builder.Property(e => e.Label).HasMaxLength(UiEvent.LabelMaxLength);
        builder.Property(e => e.IpAddress).HasMaxLength(AuditEntry.IpAddressMaxLength);

        // No foreign keys, like the audit log; rows go with the retention job and the organisation's data purge.
        builder.HasIndex(e => new { e.OrganizationId, e.OccurredAt }).HasDatabaseName("ix_ui_events_organization_occurred");
        builder.HasIndex(e => e.OccurredAt).HasDatabaseName("ix_ui_events_occurred");
    }
}