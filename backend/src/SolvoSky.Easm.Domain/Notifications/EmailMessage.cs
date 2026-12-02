using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Notifications;

public enum EmailKind
{
    /// <summary>First invitation of an organisation user (Org Admin or Analyst).</summary>
    Invitation,

    /// <summary>New temporary password after "Resend invitation"; the previous one no longer works.</summary>
    CredentialResend,

    /// <summary>"Forgot password" link (30 minutes, single use) for an active account.</summary>
    PasswordReset,

    /// <summary>Notice that the user's authenticator was reset (no secret inside).</summary>
    MfaReset,

    /// <summary>One-time code to set up a new authenticator after losing the old one (10 minutes, single use).</summary>
    MfaEmailCode,
}

public enum EmailStatus
{
    Pending,
    Sending,
    Retrying,
    Sent,
    Failed,
    Cancelled,
}

/// <summary>
/// One queued e-mail (transactional outbox, SRS FR-AUTH-06). It holds WHAT to send and to WHOM (a user ID), never
/// the content: the temporary password is created only at the moment of sending, stored as a hash on the user, and
/// exists in plain text only inside the e-mail itself. Not tenant-owned: the platform sends for every organisation.
/// </summary>
public sealed class EmailMessage : Entity
{
    public const int MaxAttempts = 5;
    public const int ErrorMaxLength = 200;

    /// <summary>Wait before the next attempt after attempt 1, 2, 3, 4 failed.</summary>
    public static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(60),
    ];

    private EmailMessage()
    {
    }

    public EmailKind Kind { get; private set; }

    public Guid UserId { get; private set; }

    public Guid? OrganizationId { get; private set; }

    public EmailStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    /// <summary>While Sending: another processor may take over after this time (crash recovery).</summary>
    public DateTimeOffset? LockedUntil { get; private set; }

    /// <summary>Short, secret-free reason of the last failure (an error code, never a message body).</summary>
    public string? LastError { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public static EmailMessage Queue(EmailKind kind, Guid userId, Guid? organizationId, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("A recipient user is required.", nameof(userId));
        }

        return new EmailMessage
        {
            Kind = kind,
            UserId = userId,
            OrganizationId = organizationId,
            Status = EmailStatus.Pending,
            NextAttemptAt = now,
        };
    }

    public bool IsOpen => Status is EmailStatus.Pending or EmailStatus.Sending or EmailStatus.Retrying;

    /// <summary>Claims the message for one attempt (the database claim does the same atomically).</summary>
    public void StartAttempt(DateTimeOffset now, TimeSpan lockFor)
    {
        if (!IsOpen)
        {
            throw new InvalidOperationException("Only open messages can be sent.");
        }

        Status = EmailStatus.Sending;
        Attempts++;
        LockedUntil = now.Add(lockFor);
    }

    public void MarkSent(DateTimeOffset now)
    {
        Status = EmailStatus.Sent;
        SentAt = now;
        LockedUntil = null;
        LastError = null;
    }

    /// <summary>Schedules a retry with back-off, or gives up after <see cref="MaxAttempts"/>.</summary>
    public void MarkAttemptFailed(string errorCode, DateTimeOffset now)
    {
        LastError = Trim(errorCode);
        LockedUntil = null;
        if (Attempts >= MaxAttempts)
        {
            Status = EmailStatus.Failed;
            return;
        }

        Status = EmailStatus.Retrying;
        NextAttemptAt = now.Add(RetryDelays[Math.Clamp(Attempts - 1, 0, RetryDelays.Length - 1)]);
    }

    /// <summary>Nothing to send any more (user activated, disabled or removed, or a newer message replaced it).</summary>
    public void Cancel(string reason)
    {
        if (!IsOpen)
        {
            return;
        }

        Status = EmailStatus.Cancelled;
        LockedUntil = null;
        LastError = Trim(reason);
    }

    private static string Trim(string value)
    {
        var text = string.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim();
        return text.Length <= ErrorMaxLength ? text : text[..ErrorMaxLength];
    }
}