using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Time;

namespace SolvoSky.Easm.Application.Findings;

/// <summary>
/// Sets one status on many findings at once (rows ticked in a table). All or nothing: every ID must be a finding of
/// the signed-in organisation in a module of its subscription, else nothing changes (404 / 403, so other
/// organisations' IDs reveal nothing). Each finding gets the same history event and audit line as a single change.
/// </summary>
public sealed class BulkFindingStatusHandler(FindingAccess access, IFindingStore store, IAppCache cache, IClock clock)
{
    public async Task<BulkFindingStatusResult> HandleAsync(BulkFindingStatusRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var organizationId = access.OrganizationId;
        var ids = (request.Ids ?? []).Distinct().ToList();
        var findings = await store.FindManyAsync(ids, cancellationToken);
        if (ids.Count == 0 || findings.Count != ids.Count)
        {
            throw new NotFoundException("finding");
        }

        foreach (var module in findings.Select(f => f.ModuleCode).Distinct(StringComparer.Ordinal))
        {
            await access.EnsureModuleAsync(module, cancellationToken);
        }

        var userId = access.UserId;
        var now = clock.UtcNow;
        var changed = 0;
        foreach (var finding in findings)
        {
            if (ChangeFindingStatusHandler.RecordStatus(store, finding, request.Status, userId, now))
            {
                changed++;
            }
        }

        await store.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.OrganizationArea(organizationId, "findings"), cancellationToken);
        return new BulkFindingStatusResult(changed, findings.Count - changed);
    }
}