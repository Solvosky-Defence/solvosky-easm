using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Notifications;

/// <summary>
/// Delivers due outbox messages (docs/email.md). Safe with several API instances: each message is claimed with
/// <c>FOR UPDATE SKIP LOCKED</c>, and a claim expires after <see cref="ClaimLifetime"/> so a crashed instance's work
/// is picked up again. The temporary password is created here, right before sending: its hash is saved first, the
/// plain value lives only in memory and in the e-mail, and is never logged, audited or stored.
/// </summary>
public sealed partial class EmailOutboxWorker(
    EasmDbContext db,
    IEmailSender sender,
    IPasswordHasher hasher,
    IPlatformSettings settings,
    IClock clock,
    IOptions<EmailOptions> options,
    IConfiguration configuration,
    ILogger<EmailOutboxWorker> logger)
{
    public const int BatchSize = 20;
    public static readonly TimeSpan ClaimLifetime = TimeSpan.FromMinutes(2);

    /// <summary>Sends everything that is due (at most <see cref="BatchSize"/>). Returns how many messages were handled.</summary>
    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return 0;
        }

        var handled = 0;
        while (handled < BatchSize && await ClaimNextAsync(cancellationToken) is { } id)
        {
            handled++;
            try
            {
                await ProcessAsync(id, cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // A Super Admin changed the user or cancelled the message at the same moment (e.g. resend). The newer
                // state wins; an expired claim is picked up again if the message is still open.
                LogConcurrent(logger, id);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        return handled;
    }

    private async Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var lockedUntil = now.Add(ClaimLifetime);

        // One statement: pick the oldest due message no other instance holds, mark it Sending, count the attempt.
        var claimed = await db.Database.SqlQuery<Guid>($"""
            UPDATE notifications.email_outbox
               SET status = 'Sending', attempts = attempts + 1, locked_until = {lockedUntil}, updated_at = {now}
             WHERE id = (
                   SELECT id FROM notifications.email_outbox
                    WHERE (status IN ('Pending', 'Retrying') AND next_attempt_at <= {now})
                       OR (status = 'Sending' AND locked_until < {now})
                    ORDER BY next_attempt_at
                    LIMIT 1
                      FOR UPDATE SKIP LOCKED)
            RETURNING id AS "Value"
            """).ToListAsync(cancellationToken);

        return claimed.Count == 0 ? null : claimed[0];
    }

    private async Task ProcessAsync(Guid id, CancellationToken cancellationToken)
    {
        var message = await db.EmailMessages.SingleAsync(m => m.Id == id, cancellationToken);
        if (message.Attempts > EmailMessage.MaxAttempts)
        {
            await FailAsync(message, "abandoned", null, cancellationToken);
            return;
        }

        var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(u => u.Id == message.UserId, cancellationToken);
        if (user is null || user.Status is not (UserStatus.PendingInvitation or UserStatus.SetupPending))
        {
            // Activated, disabled or removed since the invitation was queued: nothing to send.
            message.Cancel(user is null ? "user_missing" : "user_not_pending");
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var organizationName = "SolvoSky Defender";
        if (message.OrganizationId is { } organizationId)
        {
            var organization = await db.Organizations.IgnoreQueryFilters()
                .SingleOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
            if (organization is null || organization.IsDeleted || !organization.IsActive)
            {
                message.Cancel("organization_inactive");
                await db.SaveChangesAsync(cancellationToken);
                return;
            }

            organizationName = organization.Name;
        }

        // New temporary password: hash saved before sending, so the e-mailed password works the moment it arrives
        // and any earlier one stops working.
        var hours = await settings.GetIntAsync(IdentitySettingKeys.InvitationExpiryHours, 24, cancellationToken);
        var temporaryPassword = TemporaryPassword.Generate();
        user.IssueInvitation(hasher.Hash(temporaryPassword), clock.UtcNow, TimeSpan.FromHours(Math.Clamp(hours, 1, 72)));
        await db.SaveChangesAsync(cancellationToken);

        var email = InvitationEmail.Render(new InvitationEmailModel(
            message.Kind,
            user.DisplayName,
            user.Email,
            organizationName,
            UserInvitations.Role(user.Role),
            LoginUrl(),
            temporaryPassword,
            user.InvitationExpiresAt!.Value,
            options.Value.SubjectTag,
            string.IsNullOrWhiteSpace(options.Value.SupportAddress) ? null : options.Value.SupportAddress));

        try
        {
            await sender.SendAsync(email, cancellationToken);
        }
        catch (EmailDeliveryException exception)
        {
            await FailAsync(message, exception.Code, user, cancellationToken);
            return;
        }

        message.MarkSent(clock.UtcNow);
        db.AuditEntries.Add(AuditEntry.Record(
            clock.UtcNow,
            null,
            message.OrganizationId,
            "user.invitation-emailed",
            $"{(message.Kind == EmailKind.CredentialResend ? "New sign-in details" : "Invitation")} e-mailed to {user.Email}",
            "user",
            user.Id));
        await db.SaveChangesAsync(cancellationToken);
        LogSent(logger, message.Id, message.Attempts);
    }

    private async Task FailAsync(EmailMessage message, string code, User? user, CancellationToken cancellationToken)
    {
        message.MarkAttemptFailed(code, clock.UtcNow);
        if (message.Status == EmailStatus.Failed)
        {
            db.AuditEntries.Add(AuditEntry.Record(
                clock.UtcNow,
                null,
                message.OrganizationId,
                "user.invitation-email-failed",
                $"Invitation e-mail could not be delivered after {message.Attempts} attempts ({message.LastError}). Use Resend invitation.",
                "user",
                user?.Id ?? message.UserId));
        }

        await db.SaveChangesAsync(cancellationToken);
        LogAttemptFailed(logger, message.Id, message.Attempts, code, message.Status.ToString());
    }

    private Uri LoginUrl()
    {
        var baseUrl = configuration["App:PublicBaseUrl"];
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var root))
        {
            throw new InvalidOperationException("App:PublicBaseUrl must be an absolute URL.");
        }

        return new Uri(root, "/login");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail {MessageId} delivered (attempt {Attempt})")]
    private static partial void LogSent(ILogger logger, Guid messageId, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "E-mail {MessageId} attempt {Attempt} failed: {Code}; now {Status}")]
    private static partial void LogAttemptFailed(ILogger logger, Guid messageId, int attempt, string code, string status);

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail {MessageId} changed concurrently; skipped this round")]
    private static partial void LogConcurrent(ILogger logger, Guid messageId);
}
