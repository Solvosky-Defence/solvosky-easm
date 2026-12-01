using SolvoSky.Easm.Domain.Notifications;

namespace SolvoSky.Easm.Application.Notifications;

/// <summary>
/// Queues e-mails in the same database transaction as the change that causes them (transactional outbox), so an
/// invitation is never lost and never sent for a change that was rolled back. Delivery happens in the background.
/// </summary>
public interface IEmailOutbox
{
    /// <summary>False when e-mail delivery is switched off (Email:Enabled) – callers then keep the manual flow.</summary>
    bool Enabled { get; }

    void Queue(EmailKind kind, Guid userId, Guid? organizationId);

    /// <summary>Cancels messages for the user that were not sent yet (a newer one replaces them).</summary>
    Task CancelOpenAsync(Guid userId, string reason, CancellationToken cancellationToken);

    Task<int> CountQueuedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken);
}

/// <summary>A rendered e-mail. Values inside <see cref="Html"/> are already HTML-encoded.</summary>
public sealed record OutgoingEmail(string ToAddress, string ToName, string Subject, string Html, string Text);

/// <summary>Sends one e-mail (SMTP in production; a fake in tests). Never logs the body.</summary>
public interface IEmailSender
{
    Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken);
}

/// <summary>Delivery failed. <see cref="Code"/> is short and secret-free (stored on the outbox row).</summary>
public sealed class EmailDeliveryException : Exception
{
    public EmailDeliveryException(string code, Exception? inner)
        : base($"E-mail delivery failed: {code}", inner)
    {
        Code = code;
    }

    public EmailDeliveryException()
        : this("unknown")
    {
    }

    public EmailDeliveryException(string code)
        : this(code, null)
    {
    }

    public string Code { get; }
}
