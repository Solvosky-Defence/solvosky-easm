using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Infrastructure.Persistence.Configurations.Results;

/// <summary>
/// Scan runs. The Worker claims due rows with FOR UPDATE SKIP LOCKED; the partial unique index allows only one
/// queued scan per organisation and module, so repeated triggers (several identifiers verified at once, double
/// clicks on Scan now) collapse into one run that reads all verified identifiers when it starts.
/// </summary>
internal sealed class ScanJobConfiguration : IEntityTypeConfiguration<ScanJob>
{
    public void Configure(EntityTypeBuilder<ScanJob> builder)
    {
        builder.ToTable("scans", Schemas.Scanning, table =>
        {
            table.HasCheckConstraint("ck_scans_counts", "targets_done >= 0 AND targets_total >= 0 AND assets_found >= 0 AND findings_opened >= 0 AND findings_resolved >= 0");
            table.HasCheckConstraint("ck_scans_attempts", "attempts >= 0 AND attempts <= 10");
        });

        builder.Property(s => s.ModuleCode).HasMaxLength(ScanJob.CodeMaxLength).IsRequired();
        builder.Property(s => s.SubModuleCode).HasMaxLength(ScanJob.CodeMaxLength);
        builder.Property(s => s.Trigger).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.ErrorCode).HasMaxLength(ScanJob.ErrorMaxLength);

        builder.HasIndex(s => new { s.Status, s.NextAttemptAt }).HasDatabaseName("ix_scans_status_next_attempt_at");
        builder.HasIndex(s => new { s.OrganizationId, s.ModuleCode, s.CreatedAt }).HasDatabaseName("ix_scans_organization_module_created_at");
        builder.HasIndex(s => new { s.OrganizationId, s.ModuleCode })
            .IsUnique()
            .HasFilter("status = 'Queued'")
            .HasDatabaseName("ux_scans_one_queued_per_module");

        builder.HasOne<Organization>().WithMany().HasForeignKey(s => s.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ScanStepConfiguration : IEntityTypeConfiguration<ScanStep>
{
    public void Configure(EntityTypeBuilder<ScanStep> builder)
    {
        builder.ToTable("scan_steps", Schemas.Scanning);

        builder.Property(s => s.Step).HasMaxLength(ScanStep.StepMaxLength).IsRequired();
        builder.Property(s => s.Target).HasMaxLength(ScanStep.TargetMaxLength).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.ErrorCode).HasMaxLength(ScanJob.ErrorMaxLength);

        builder.HasIndex(s => new { s.ScanJobId, s.CreatedAt }).HasDatabaseName("ix_scan_steps_scan_created_at");
        builder.HasOne<ScanJob>().WithMany().HasForeignKey(s => s.ScanJobId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ToTable("assets", Schemas.Results, table =>
            table.HasCheckConstraint("ck_assets_value_lower", "value = lower(value) AND root_domain = lower(root_domain)"));

        builder.Property(a => a.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.State).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Value).HasMaxLength(Asset.ValueMaxLength).IsRequired();
        builder.Property(a => a.RootDomain).HasMaxLength(Asset.ValueMaxLength).IsRequired();
        builder.Property(a => a.Sources).HasColumnType("text[]").IsRequired();
        builder.Property(a => a.Addresses).HasColumnType("text[]").IsRequired();
        builder.Property(a => a.CnameChain).HasColumnType("text[]").IsRequired();
        builder.Property(a => a.HttpTitle).HasMaxLength(Asset.TitleMaxLength);
        builder.Property(a => a.HttpServer).HasMaxLength(Asset.ServerMaxLength);
        builder.Property(a => a.ProbeError).HasMaxLength(Asset.ErrorMaxLength);
        builder.Property(a => a.TlsIssuer).HasMaxLength(Asset.ServerMaxLength);
        builder.Property(a => a.DnsRecords).HasColumnType("jsonb");

        builder.HasIndex(a => new { a.OrganizationId, a.Kind, a.Value }).IsUnique().HasDatabaseName("ux_assets_organization_kind_value");
        builder.HasIndex(a => new { a.OrganizationId, a.RootDomain }).HasDatabaseName("ix_assets_organization_root_domain");
        builder.HasIndex(a => new { a.OrganizationId, a.State }).HasDatabaseName("ix_assets_organization_state");

        builder.HasOne<Organization>().WithMany().HasForeignKey(a => a.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class WhoisRecordConfiguration : IEntityTypeConfiguration<WhoisRecord>
{
    public void Configure(EntityTypeBuilder<WhoisRecord> builder)
    {
        builder.ToTable("whois_records", Schemas.Results);

        builder.Property(w => w.Domain).HasMaxLength(WhoisRecord.DomainMaxLength).IsRequired();
        builder.Property(w => w.Source).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(w => w.Server).HasMaxLength(WhoisRecord.ServerMaxLength).IsRequired();
        builder.Property(w => w.Registrar).HasMaxLength(WhoisRecord.RegistrarMaxLength);
        builder.Property(w => w.PreviousRegistrar).HasMaxLength(WhoisRecord.RegistrarMaxLength);
        builder.Property(w => w.RegistrarIanaId).HasMaxLength(WhoisRecord.IanaIdMaxLength);
        builder.Property(w => w.StatusCodes).HasColumnType("text[]").IsRequired();
        builder.Property(w => w.NameServers).HasColumnType("text[]").IsRequired();
        builder.Property(w => w.PreviousNameServers).HasColumnType("text[]").IsRequired();
        builder.Ignore(w => w.HasTransferLock);

        builder.HasIndex(w => w.AssetId).IsUnique().HasDatabaseName("ux_whois_records_asset");
        builder.HasIndex(w => new { w.OrganizationId, w.ExpiresAt }).HasDatabaseName("ix_whois_records_organization_expires_at");

        builder.HasOne<Asset>().WithMany().HasForeignKey(w => w.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Organization>().WithMany().HasForeignKey(w => w.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>
/// Findings. Severity is stored as a number (Low 1 … Critical 4) so it sorts correctly; the fingerprint is unique
/// per organisation, which makes the scanner's upsert idempotent even if two runs overlap.
/// </summary>
internal sealed class FindingConfiguration : IEntityTypeConfiguration<Finding>
{
    public void Configure(EntityTypeBuilder<Finding> builder)
    {
        builder.ToTable("findings", Schemas.Results, table =>
            table.HasCheckConstraint("ck_findings_severity", "severity BETWEEN 1 AND 4"));

        builder.Property(f => f.Reference).HasMaxLength(Finding.ReferenceMaxLength).IsRequired();
        builder.Property(f => f.ModuleCode).HasMaxLength(Finding.CodeMaxLength).IsRequired();
        builder.Property(f => f.SubModuleCode).HasMaxLength(Finding.CodeMaxLength).IsRequired();
        builder.Property(f => f.Type).HasMaxLength(Finding.CodeMaxLength).IsRequired();
        builder.Property(f => f.Fingerprint).HasMaxLength(Finding.FingerprintLength).IsFixedLength().IsRequired();
        builder.Property(f => f.Title).HasMaxLength(Finding.TitleMaxLength).IsRequired();
        builder.Property(f => f.Note).HasMaxLength(Finding.NoteMaxLength);
        builder.Property(f => f.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(f => f.Key).HasMaxLength(Finding.KeyMaxLength).IsRequired(); // existing rows: ''
        builder.Property(f => f.Evidence).HasColumnType("jsonb");

        // Alert IDs are numbered per organisation (FindingCounter), so they are unique within one organisation.
        builder.HasIndex(f => new { f.OrganizationId, f.Reference }).IsUnique().HasDatabaseName("ux_findings_organization_reference");
        builder.HasIndex(f => new { f.OrganizationId, f.Fingerprint }).IsUnique().HasDatabaseName("ux_findings_organization_fingerprint");
        builder.HasIndex(f => new { f.OrganizationId, f.ModuleCode, f.SubModuleCode, f.Status }).HasDatabaseName("ix_findings_module_status");
        builder.HasIndex(f => new { f.OrganizationId, f.ModuleCode, f.SubModuleCode, f.Severity }).HasDatabaseName("ix_findings_module_severity");
        builder.HasIndex(f => new { f.OrganizationId, f.ModuleCode, f.SubModuleCode, f.FirstSeenAt }).HasDatabaseName("ix_findings_module_first_seen");
        builder.HasIndex(f => f.AssetId).HasDatabaseName("ix_findings_asset");
        builder.HasIndex(f => f.AssigneeId).HasDatabaseName("ix_findings_assignee"); // also serves the user foreign key

        builder.HasOne<Asset>().WithMany().HasForeignKey(f => f.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Organization>().WithMany().HasForeignKey(f => f.OrganizationId).OnDelete(DeleteBehavior.Restrict);

        // A removed user leaves the finding unassigned instead of blocking the removal.
        builder.HasOne<Domain.Identity.User>().WithMany().HasForeignKey(f => f.AssigneeId).OnDelete(DeleteBehavior.SetNull);
    }
}

/// <summary>Alert ID counters, one row per organisation and sub-module (see <see cref="FindingCounter"/>).</summary>
internal sealed class FindingCounterConfiguration : IEntityTypeConfiguration<FindingCounter>
{
    public void Configure(EntityTypeBuilder<FindingCounter> builder)
    {
        builder.ToTable("finding_counters", Schemas.Results, table =>
            table.HasCheckConstraint("ck_finding_counters_last_value", "last_value >= 0"));
        builder.HasKey(c => new { c.OrganizationId, c.SubModuleCode });
        builder.Property(c => c.SubModuleCode).HasMaxLength(FindingCounter.SubModuleCodeMaxLength).IsRequired();
        builder.Property(c => c.LastValue).IsRequired();
        builder.HasOne<Organization>().WithMany().HasForeignKey(c => c.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FindingEventConfiguration : IEntityTypeConfiguration<FindingEvent>
{
    public void Configure(EntityTypeBuilder<FindingEvent> builder)
    {
        builder.ToTable("finding_events", Schemas.Results);

        builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(e => e.FromValue).HasMaxLength(FindingEvent.ValueMaxLength);
        builder.Property(e => e.ToValue).HasMaxLength(FindingEvent.ValueMaxLength);
        builder.Property(e => e.Text).HasMaxLength(FindingEvent.TextMaxLength);

        builder.HasIndex(e => new { e.FindingId, e.CreatedAt }).HasDatabaseName("ix_finding_events_finding_created_at");
        builder.HasOne<Finding>().WithMany().HasForeignKey(e => e.FindingId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Change history of assets (append-only except retention; see <see cref="AssetObservation"/>).</summary>
internal sealed class AssetObservationConfiguration : IEntityTypeConfiguration<AssetObservation>
{
    public void Configure(EntityTypeBuilder<AssetObservation> builder)
    {
        builder.ToTable("asset_observations", Schemas.Results);

        builder.Property(o => o.Kind).HasMaxLength(AssetObservation.KindMaxLength).IsRequired();
        builder.Property(o => o.Data).HasColumnType("jsonb").IsRequired();
        builder.Property(o => o.Hash).HasMaxLength(AssetObservation.HashLength).IsFixedLength().IsRequired();

        builder.HasIndex(o => new { o.AssetId, o.Kind, o.ObservedAt }).HasDatabaseName("ix_asset_observations_asset_kind_observed_at");
        builder.HasIndex(o => new { o.OrganizationId, o.ObservedAt }).HasDatabaseName("ix_asset_observations_organization_observed_at");
        builder.HasIndex(o => o.ObservedAt).HasDatabaseName("ix_asset_observations_observed_at"); // retention

        builder.HasOne<Asset>().WithMany().HasForeignKey(o => o.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ScanJob>().WithMany().HasForeignKey(o => o.ScanJobId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Organization>().WithMany().HasForeignKey(o => o.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Which scans saw each finding (one row per finding and scan).</summary>
internal sealed class FindingScanConfiguration : IEntityTypeConfiguration<FindingScan>
{
    public void Configure(EntityTypeBuilder<FindingScan> builder)
    {
        builder.ToTable("finding_scans", Schemas.Results);
        builder.HasIndex(l => new { l.FindingId, l.ScanJobId }).IsUnique().HasDatabaseName("ux_finding_scans_finding_scan");

        builder.HasIndex(l => l.ScanJobId).HasDatabaseName("ix_finding_scans_scan");
        builder.HasIndex(l => l.SeenAt).HasDatabaseName("ix_finding_scans_seen_at"); // retention

        builder.HasOne<Finding>().WithMany().HasForeignKey(l => l.FindingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ScanJob>().WithMany().HasForeignKey(l => l.ScanJobId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Organization>().WithMany().HasForeignKey(l => l.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>IP geolocation cache (reference data shared by all organisations; no customer data).</summary>
internal sealed class IpLocationConfiguration : IEntityTypeConfiguration<IpLocation>
{
    public void Configure(EntityTypeBuilder<IpLocation> builder)
    {
        builder.ToTable("ip_locations", Schemas.Results, table =>
            table.HasCheckConstraint("ck_ip_locations_point", "(latitude IS NULL OR latitude BETWEEN -90 AND 90) AND (longitude IS NULL OR longitude BETWEEN -180 AND 180)"));

        builder.Property(l => l.Ip).HasMaxLength(IpLocation.IpMaxLength).IsRequired();
        builder.Property(l => l.CountryCode).HasMaxLength(2);
        builder.Property(l => l.Country).HasMaxLength(IpLocation.TextMaxLength);
        builder.Property(l => l.Region).HasMaxLength(IpLocation.TextMaxLength);
        builder.Property(l => l.City).HasMaxLength(IpLocation.TextMaxLength);
        builder.Property(l => l.Asn).HasMaxLength(20);
        builder.Property(l => l.Network).HasMaxLength(IpLocation.NetworkMaxLength);
        builder.Property(l => l.Source).HasMaxLength(IpLocation.SourceMaxLength).IsRequired();

        builder.HasIndex(l => l.Ip).IsUnique().HasDatabaseName("ux_ip_locations_ip");
        builder.HasIndex(l => l.LookedUpAt).HasDatabaseName("ix_ip_locations_looked_up_at");
    }
}