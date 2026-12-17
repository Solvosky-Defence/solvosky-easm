using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Activity;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Activity;

/// <summary>
/// Downloads (audit log) and screen activity – pages opened and clicks (audit.ui_events). Written only for a
/// signed-in user inside an organisation; the audit row gets the client address from the auditing interceptor.
/// </summary>
internal sealed class ActivityLog(
    EasmDbContext db,
    ICurrentUser currentUser,
    ICurrentOrganization currentOrganization,
    IClientAddress clientAddress,
    IClock clock)
    : IActivityLog
{
    public async Task RecordAsync(string action, string summary, string? targetType, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId || currentOrganization.OrganizationId is not { } organizationId)
        {
            return;
        }

        db.AuditEntries.Add(AuditEntry.Record(clock.UtcNow, userId, organizationId, action, summary, targetType));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RecordPageViewAsync(string path, string title, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId || currentOrganization.OrganizationId is not { } organizationId)
        {
            return;
        }

        var now = clock.UtcNow;
        var since = (now - UiActivity.RepeatWindow).ToUniversalTime();
        var repeated = await db.UiEvents.AsNoTracking()
            .AnyAsync(e => e.UserId == userId && e.Kind == UiEventKind.PageView && e.Path == path && e.OccurredAt >= since, cancellationToken)
            .ConfigureAwait(false);
        if (repeated)
        {
            return;
        }

        db.UiEvents.Add(UiEvent.PageView(organizationId, userId, path, title, clientAddress.IpAddress, now));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task RecordClicksAsync(IReadOnlyList<ClickEvent> clicks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(clicks);
        if (clicks.Count == 0 || currentUser.UserId is not { } userId || currentOrganization.OrganizationId is not { } organizationId)
        {
            return;
        }

        // The server's clock for every click; a batch keeps its order with one microsecond between clicks.
        var now = clock.UtcNow;
        var start = now - TimeSpan.FromTicks(10 * clicks.Count);
        for (var i = 0; i < clicks.Count; i++)
        {
            var click = clicks[i];
            db.UiEvents.Add(UiEvent.Click(organizationId, userId, click.Path, click.Title, click.Label, clientAddress.IpAddress, start + TimeSpan.FromTicks(10 * (i + 1))));
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}