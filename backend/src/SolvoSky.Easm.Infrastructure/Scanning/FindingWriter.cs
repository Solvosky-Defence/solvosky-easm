using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning.Rules;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// Creates or updates the finding of one asset in one sub-module (idempotent through the fingerprint) and writes
/// every change to the finding's history. Runs inside a scan, with the organisation set for the tenant filter.
/// </summary>
internal sealed class FindingWriter(EasmDbContext db, IClock clock)
{
    /// <summary>Returns 1 when a new finding was opened, else 0.</summary>
    public async Task<int> UpsertAsync(string moduleCode, string subModuleCode, string type, Asset asset, string title, RuleResult rule, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(rule);

        var now = clock.UtcNow;
        var fingerprint = Fingerprint(moduleCode, subModuleCode, type, asset);
        var finding = await FindAsync(asset.OrganizationId, fingerprint, cancellationToken).ConfigureAwait(false);

        if (finding is null)
        {
            var reference = await NextReferenceAsync(asset.OrganizationId, subModuleCode, cancellationToken).ConfigureAwait(false);
            finding = Finding.Open(asset.OrganizationId, reference, moduleCode, subModuleCode, type, asset.Id, fingerprint, title, rule.Note, rule.Severity, now);
            db.Findings.Add(finding);
            db.FindingEvents.Add(FindingEvent.For(finding, FindingEventKind.Created, null, null, rule.Severity.ToString(), rule.Note));
            return 1;
        }

        foreach (var change in finding.Observe(title, rule.Note, rule.Severity, now))
        {
            db.FindingEvents.Add(FindingEvent.For(finding, change));
        }

        return 0;
    }

    /// <summary>The asset's issue was not seen in this scan. Returns 1 when the finding was auto-resolved.</summary>
    public async Task<int> MissingAsync(string moduleCode, string subModuleCode, string type, Asset asset, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var fingerprint = Fingerprint(moduleCode, subModuleCode, type, asset);
        var finding = await FindAsync(asset.OrganizationId, fingerprint, cancellationToken).ConfigureAwait(false);
        if (finding?.ObserveMissing(clock.UtcNow) is not { } change)
        {
            return 0;
        }

        db.FindingEvents.Add(FindingEvent.For(finding, change));
        return 1;
    }

    /// <summary>
    /// Loads the findings of many assets in one query (instead of one query per asset), so a domain with thousands
    /// of subdomains is written in seconds. Call it after <c>ChangeTracker.Clear()</c>; it replaces the previous set.
    /// </summary>
    public async Task PreloadAsync(string moduleCode, string subModuleCode, string type, IEnumerable<Asset> assets, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assets);
        preloaded.Clear();
        foreach (var group in assets.GroupBy(a => a.OrganizationId))
        {
            var fingerprints = group.Select(a => Fingerprint(moduleCode, subModuleCode, type, a)).Distinct(StringComparer.Ordinal).ToList();
            foreach (var chunk in fingerprints.Chunk(1000))
            {
                var organizationId = group.Key;
                await ForOrganization(organizationId).Where(f => chunk.Contains(f.Fingerprint)).LoadAsync(cancellationToken).ConfigureAwait(false);
            }

            preloaded.UnionWith(fingerprints.Select(f => (group.Key, f)));
        }
    }

    private readonly HashSet<(Guid OrganizationId, string Fingerprint)> preloaded = [];

    /// <summary>
    /// Looks a finding up by its unique key (organisation + fingerprint) – the asset's organisation, never the
    /// ambient tenant, so the result is the same in the Worker, in tests and in maintenance jobs.
    /// </summary>
    private async Task<Finding?> FindAsync(Guid organizationId, string fingerprint, CancellationToken cancellationToken)
    {
        var local = db.Findings.Local.FirstOrDefault(f => f.OrganizationId == organizationId && f.Fingerprint == fingerprint);
        if (local is not null || preloaded.Contains((organizationId, fingerprint)))
        {
            return local; // preloaded and not in the database = a new finding, no extra query
        }

        return await ForOrganization(organizationId).SingleOrDefaultAsync(f => f.Fingerprint == fingerprint, cancellationToken).ConfigureAwait(false);
    }

    // Explicit organisation filter in place of the global tenant filter (findings are not soft-deleted).
    private IQueryable<Finding> ForOrganization(Guid organizationId) =>
        db.Findings.IgnoreQueryFilters().Where(f => f.OrganizationId == organizationId);

    /// <summary>SHA-256 of module, sub-module, type and the asset's kind and name (lower-case hex, 64 characters).</summary>
    internal static string Fingerprint(string moduleCode, string subModuleCode, string type, Asset asset) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{moduleCode}|{subModuleCode}|{type}|{asset.Kind}|{asset.Value}")));

    /// <summary>
    /// Next Alert ID of the organisation in this sub-module: one atomic statement (insert the counter or add one),
    /// safe with several Workers. The number is taken even if the scan later fails to save – a rare gap is acceptable,
    /// a duplicate never is (unique index on organisation + reference).
    /// </summary>
    private async Task<string> NextReferenceAsync(Guid organizationId, string subModuleCode, CancellationToken cancellationToken)
    {
        // Parameterised (interpolated FormattableString) – no input is concatenated into the SQL.
        var next = await db.Database.SqlQuery<long>($"""
            INSERT INTO results.finding_counters (organization_id, sub_module_code, last_value)
            VALUES ({organizationId}, {subModuleCode}, 1)
            ON CONFLICT (organization_id, sub_module_code)
            DO UPDATE SET last_value = results.finding_counters.last_value + 1
            RETURNING last_value AS "Value"
            """).ToListAsync(cancellationToken).ConfigureAwait(false);

        // ToListAsync, not SingleAsync: an INSERT … RETURNING cannot be wrapped in a SELECT, and any LINQ operator
        // after SqlQuery (Single, First, Take …) makes EF Core compose one ("non-composable SQL" error).
        return FormatReference(ScanModules.ReferencePrefix(subModuleCode), IstCalendar.Today(clock), next[0]);
    }

    /// <summary>
    /// Alert ID: prefix, two-digit year and month of first detection (India date), number of the organisation in the
    /// sub-module, e.g. AS-SD-2612-0001 = AssetScope Subdomain Mapper, December 2026, first finding. Numbers above
    /// 9999 simply get more digits.
    /// </summary>
    internal static string FormatReference(string prefix, DateOnly detectedOn, long number) =>
        string.Create(CultureInfo.InvariantCulture, $"{prefix}-{detectedOn:yyMM}-{number:0000}");
}
