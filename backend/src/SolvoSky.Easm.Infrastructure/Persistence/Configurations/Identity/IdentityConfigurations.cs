using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Infrastructure.Persistence.Configurations.Identity;

// Schemas "tenancy" (organisations) and "identity" (accounts). Secrets are stored only as hashes or encrypted values.

internal sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("organizations", Schemas.Tenancy);

        builder.Property(o => o.Name).HasMaxLength(Organization.NameMaxLength).IsRequired();
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.HasIndex(o => o.Name).IsUnique().HasDatabaseName("ux_organizations_name");
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", Schemas.Identity, table =>
        {
            // Super Admins have no organisation; everyone else has exactly one (SRS FR-ROLE-01/02).
            table.HasCheckConstraint("ck_users_role_organization", "(role = 'SuperAdmin') = (organization_id IS NULL)");
            table.HasCheckConstraint("ck_users_email_lower_case", "email = lower(email)");
            table.HasCheckConstraint("ck_users_failed_sign_in_count", "failed_sign_in_count >= 0");
        });

        builder.Property(u => u.Email).HasMaxLength(EmailAddress.MaxLength).IsRequired();
        builder.Property(u => u.DisplayName).HasMaxLength(User.DisplayNameMaxLength).IsRequired();
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(u => u.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(256);
        builder.Property(u => u.SecurityStamp).HasMaxLength(64).IsRequired();
        builder.Property(u => u.InvitationPasswordHash).HasMaxLength(256);
        builder.Property(u => u.MfaSecretProtected).HasMaxLength(1024);

        builder.Ignore(u => u.IsSuperAdmin);

        builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName("ux_users_email");
        builder.HasIndex(u => new { u.OrganizationId, u.Role }).HasDatabaseName("ix_users_organization_role");

        builder.HasOne<Organization>()
            .WithMany()
            .HasForeignKey(u => u.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}