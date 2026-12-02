using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Admin;

/// <summary>
/// Adds identifiers and starts their first scans (product decision 2026-12-02, replaces manual verification of
/// every identifier):
/// <list type="bullet">
/// <item>Identifiers are added by a Super Admin in the CPanel, after the customer's onboarding, so they are verified
/// automatically – the Super Admin who added them is recorded as the reviewer.</item>
/// <item>Exception: a value another organisation already has (not removed, not rejected) stays Pending with a note,
/// so one customer can never start scans of another customer's assets without a person checking ownership.</item>
/// <item>After saving, every scannable module in the organisation's plan gets its first (Onboarding) scan at once,
/// when the organisation can scan. The Worker's scheduler queues any first scan that could not start then (future
/// start date, scanning paused, module added later).</item>
/// </list>
/// </summary>
public sealed class IdentifierOnboarding(IAdminStore store, AdminContext context, IScanQueue queue)
{
    public const string AutoVerifiedNote = "Verified automatically when added in the CPanel.";
    public const string SharedValueNote = "Not verified automatically: this value is also registered for another organization. Check ownership, then verify or reject.";

    /// <summary>Creates the identifiers (verified or held for review) and adds them to the store; does not save.</summary>
    public async Task<IReadOnlyList<Identifier>> AddAsync(
        Guid organizationId,
        IReadOnlyList<(string TypeCode, string Value)> items,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        var shared = await store.GetIdentifierKeysOfOtherOrganizationsAsync(organizationId, items.Select(i => i.Value).ToList(), cancellationToken);

        var added = new List<Identifier>(items.Count);
        foreach (var (typeCode, value) in items)
        {
            var identifier = Identifier.Submit(organizationId, typeCode, value);
            if (shared.Contains($"{typeCode}|{value}"))
            {
                identifier.FlagForReview(SharedValueNote);
            }
            else
            {
                identifier.Approve(context.ActorId, context.Now, AutoVerifiedNote);
            }

            store.Add(identifier);
            added.Add(identifier);
        }

        return added;
    }

    /// <summary>
    /// Queues the first scan of every scannable module in the plan that works on one of these verified identifiers.
    /// Call after saving. A scan already waiting for the module is joined (it reads all verified identifiers when it
    /// starts), so adding many identifiers at once still gives one scan per module.
    /// </summary>
    public async Task<int> QueueFirstScansAsync(Organization organization, IEnumerable<Identifier> identifiers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(organization);
        ArgumentNullException.ThrowIfNull(identifiers);
        if (!organization.CanScan(context.Today))
        {
            return 0;
        }

        var verified = identifiers.Where(i => i.Status == VerificationStatus.Verified && !i.IsDeleted).ToList();
        var queued = 0;
        foreach (var (module, types) in ScanModules.IdentifierTypes)
        {
            var first = verified.FirstOrDefault(i => types.Contains(i.TypeCode));
            if (first is null || !organization.Modules.Contains(module))
            {
                continue;
            }

            var result = await queue.EnqueueAsync(
                new ScanRequest(organization.Id, module, null, ScanTrigger.Onboarding, context.ActorId, first.Id),
                cancellationToken);
            if (result.Status == ScanStatus.Queued)
            {
                queued++;
            }
        }

        return queued;
    }

    /// <summary>Summary for the audit log, e.g. "3 verified automatically, 1 held for review".</summary>
    public static string Describe(IReadOnlyList<Identifier> identifiers)
    {
        ArgumentNullException.ThrowIfNull(identifiers);
        var held = identifiers.Count(i => i.Status == VerificationStatus.Pending);
        var verified = identifiers.Count - held;
        return held == 0 ? $"{verified} verified automatically" : $"{verified} verified automatically, {held} held for ownership review";
    }
}
