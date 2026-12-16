using SolvoSky.Easm.Application.Common.Caching;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Findings.Queue;

/// <summary>
/// <c>PUT /findings/{id}/assignee</c> (FR-FND-05): gives a finding to an active Org Admin or Analyst of the same
/// organisation, or to nobody. Written to the finding's append-only history and to the audit log. Another
/// organisation's finding is 404; a person outside the organisation is refused like an unknown one.
/// </summary>
public sealed class AssignFindingHandler(
    FindingAccess access,
    IFindingStore store,
    IFindingQueueQueries queries,
    IAppCache cache,
    IClock clock)
{
    public async Task HandleAsync(Guid findingId, AssignFindingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var organizationId = access.OrganizationId;
        var finding = await store.FindAsync(findingId, cancellationToken) ?? throw new NotFoundException("finding");
        await access.EnsureModuleAsync(finding.ModuleCode, cancellationToken);

        string? name = null;
        if (request.AssigneeId is { } assigneeId)
        {
            var people = await queries.ListAssigneesAsync(organizationId, cancellationToken);
            name = people.FirstOrDefault(p => p.Id == assigneeId)?.Name
                ?? throw new BusinessRuleException(
                    "invalid_assignee",
                    "Cannot assign to this person",
                    "Choose an active Org Admin or Analyst of your organisation.");
        }

        var now = clock.UtcNow;
        if (!finding.Assign(request.AssigneeId, now))
        {
            return;
        }

        var userId = access.UserId;
        var what = name is null ? "Unassigned" : $"Assigned to {name}";
        store.Add(FindingEvent.For(finding, FindingEventKind.Assigned, userId, null, null, what));
        store.AddAudit(AuditEntry.Record(
            now,
            userId,
            organizationId,
            "finding.assigned",
            name is null ? $"Finding {finding.Reference} unassigned" : $"Finding {finding.Reference} assigned to {name}",
            "finding",
            finding.Id));
        await store.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.OrganizationArea(finding.OrganizationId, "findings"), cancellationToken);
    }
}