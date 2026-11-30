using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Notifications;
using SolvoSky.Easm.Domain.Notifications;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Notifications;

/// <summary>
/// Adds outbox rows to the request's DbContext, so they are committed together with the user change that caused them
/// (or not at all). Cancellations are tracked changes too – nothing is written before the caller saves.
/// </summary>
internal sealed class EfEmailOutbox(EasmDbContext db, IClock clock, IOptions<EmailOptions> options) : IEmailOutbox
{
    public bool Enabled => options.Value.Enabled;

    public void Queue(EmailKind kind, Guid userId, Guid? organizationId) =>
        db.EmailMessages.Add(EmailMessage.Queue(kind, userId, organizationId, clock.UtcNow));

    public async Task CancelOpenAsync(Guid userId, string reason, CancellationToken cancellationToken)
    {
        var open = await db.EmailMessages
            .Where(m => m.UserId == userId
                && (m.Status == EmailStatus.Pending || m.Status == EmailStatus.Retrying || m.Status == EmailStatus.Sending))
            .ToListAsync(cancellationToken);

        foreach (var message in open)
        {
            message.Cancel(reason);
        }
    }

    public Task<int> CountQueuedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
        db.EmailMessages.CountAsync(m => m.UserId == userId && m.CreatedAt >= since, cancellationToken);
}
