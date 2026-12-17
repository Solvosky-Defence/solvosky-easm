using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Activity;
using SolvoSky.Easm.Application.Common.Security;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Activity;

/// <summary>
/// Downloads (audit log) and page views (audit.page_views). Written only for a signed-in user inside an
/// organisation; the audit row gets the client address from the auditing interceptor on save.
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
        var since = (now - PageViews.RepeatWindow).ToUniversalTime();
        var repeated = await db.PageViews.AsNoTracking()
            .AnyAsync(p => p.UserId == userId && p.Path == path && p.ViewedAt >= since, cancellationToken)
            .ConfigureAwait(false);
        if (repeated)
        {
            return;
        }

        db.PageViews.Add(PageView.Record(organizationId, userId, path, title, clientAddress.IpAddress, now));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}