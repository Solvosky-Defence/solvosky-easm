using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.Infrastructure.Persistence.Configurations.Notifications;

/// <summary>
/// Transactional e-mail outbox. Rows hold the recipient's user ID and the kind of e-mail only – never a body,
/// address list or password – so a database dump does not leak credentials.
/// </summary>
internal sealed class EmailMessageConfiguration : IEntityTypeConfiguration<EmailMessage>
{
    public void Configure(EntityTypeBuilder<EmailMessage> builder)
    {
        builder.ToTable("email_outbox", Schemas.Notifications);

        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(m => m.LastError).HasMaxLength(EmailMessage.ErrorMaxLength);

        // The processor looks for due messages; the CPanel and the resend limit look per user.
        builder.HasIndex(m => new { m.Status, m.NextAttemptAt }).HasDatabaseName("ix_email_outbox_status_next_attempt_at");
        builder.HasIndex(m => new { m.UserId, m.CreatedAt }).HasDatabaseName("ix_email_outbox_user_id_created_at");

        builder.HasOne<User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
