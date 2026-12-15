using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Common.Reports;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Application.Admin.History;

// CPanel history exports (CSV and PDF): subscription history, scans and activity. Only business and operations
// history – never alert data. At most ReportExporter.MaxRows rows; every export is written to the audit log.

/// <summary>Module names for exports; codes that are no longer listed (hidden modules) are shown as they are.</summary>
public sealed class ModuleNames(IModuleRegistryReader registry)
{
    public async Task<Func<string, string>> LoadAsync(CancellationToken cancellationToken)
    {
        var modules = await registry.GetVisibleModulesAsync(cancellationToken);
        var names = modules.ToDictionary(m => m.Code, m => m.Name, StringComparer.Ordinal);
        return code => names.TryGetValue(code, out var name) ? name : code;
    }
}

internal static class ExportChecks
{
    public static void EnsureFormat(ReportFormat format)
    {
        if (!Enum.IsDefined(format))
        {
            throw new BusinessRuleException("invalid_format", "Unknown format", "Choose CSV or PDF.");
        }
    }

    public static string Label(ReportFormat format) => format == ReportFormat.Pdf ? "PDF" : "CSV";
}

public sealed class ExportSubscriptionHistoryHandler(
    IAdminQueries queries,
    IAdminStore store,
    ModuleNames moduleNames,
    ReportExporter exporter,
    AdminContext context)
{
    public async Task<ExportFile> HandleAsync(Guid organizationId, SubscriptionHistoryQuery query, ReportFormat format, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ExportChecks.EnsureFormat(format);
        var organization = await OrganizationChecks.LoadAsync(store, organizationId, cancellationToken);
        var history = await queries.GetSubscriptionHistoryAsync(organizationId, query.From, query.To, cancellationToken);
        var name = await moduleNames.LoadAsync(cancellationToken);

        var table = new ReportTable(
            "Subscription history",
            [$"Organization: {organization.Name}", $"Period: {ReportText.Period(query.From, query.To)}"],
            ["Date (IST)", "Event", "What changed", "Plan", "Modules", "Start – end", "Amount (INR)", "Seats (admin / analyst / identifiers)", "Status", "Changed by"],
            history.Take(ReportExporter.MaxRows).Select(h => (IReadOnlyList<string>)
            [
                ReportText.IstDateTime(h.OccurredAt),
                h.Action.ToString(),
                string.Join("; ", h.Changes),
                h.Plan.ToString(),
                SubscriptionChanges.Modules(h.Modules, name),
                $"{ReportText.Date(h.StartsOn)} – {ReportText.Date(h.EndsOn)}",
                ReportText.Number(h.Amount),
                $"{ReportText.Number(h.Allowances.OrgAdmins)} / {ReportText.Number(h.Allowances.Analysts)} / {ReportText.Number(h.Allowances.Identifiers)}",
                h.Status.ToString(),
                h.ChangedBy ?? "System",
            ]).ToList());

        context.Audit(organization.Id, "history.exported", $"Subscription history exported ({ExportChecks.Label(format)}, {ReportText.Rows(table.Rows.Count)})", "organization", organization.Id);
        await store.SaveChangesAsync(cancellationToken);
        return exporter.Create(table, format, $"subscription-history-{ReportExporter.Slug(organization.Name)}");
    }
}

public sealed class ExportScansHandler(
    IScanAdministration scans,
    IAdminStore store,
    ModuleNames moduleNames,
    ReportExporter exporter,
    AdminContext context)
{
    public async Task<ExportFile> HandleAsync(ScanListQuery query, ReportFormat format, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ExportChecks.EnsureFormat(format);
        var organization = query.OrganizationId is { } id ? await OrganizationChecks.LoadAsync(store, id, cancellationToken) : null;
        var rows = await scans.ExportAsync(query, ReportExporter.MaxRows, cancellationToken);
        var name = await moduleNames.LoadAsync(cancellationToken);

        var details = new List<string> { $"Organization: {organization?.Name ?? "All organizations"}", $"Period: {ReportText.Period(query.From, query.To)}" };
        if (!string.IsNullOrWhiteSpace(query.Module))
        {
            details.Add($"Module: {name(query.Module)}");
        }

        if (query.Status is { } status)
        {
            details.Add($"Status: {status}");
        }

        if (query.Trigger is { } trigger)
        {
            details.Add($"Trigger: {trigger}");
        }

        var table = new ReportTable(
            "Scan history",
            details,
            ["Requested (IST)", "Organization", "Module", "Trigger", "Status", "Targets", "Assets found", "Alerts opened", "Alerts fixed", "Duration", "Requested by", "Reason"],
            rows.Select(s => (IReadOnlyList<string>)
            [
                ReportText.IstDateTime(s.CreatedAt),
                s.OrganizationName ?? string.Empty,
                name(s.ModuleCode),
                s.Trigger.ToString(),
                s.Status.ToString(),
                $"{ReportText.Number(s.TargetsDone)} / {ReportText.Number(s.TargetsTotal)}",
                ReportText.Number(s.AssetsFound),
                ReportText.Number(s.FindingsOpened),
                ReportText.Number(s.FindingsResolved),
                Duration(s.StartedAt, s.FinishedAt),
                s.RequestedByName ?? "System",
                Reason(s),
            ]).ToList());

        context.Audit(organization?.Id, "history.exported", $"Scan history exported ({ExportChecks.Label(format)}, {ReportText.Rows(table.Rows.Count)})", "organization", organization?.Id);
        await store.SaveChangesAsync(cancellationToken);
        var stem = organization is null ? "scan-history" : $"scan-history-{ReportExporter.Slug(organization.Name)}";
        return exporter.Create(table, format, stem);
    }

    /// <summary>"4 min 05 s", "35 s" or empty while not finished.</summary>
    public static string Duration(DateTimeOffset? started, DateTimeOffset? finished)
    {
        if (started is not { } start || finished is not { } end || end < start)
        {
            return string.Empty;
        }

        var span = end - start;
        return span.TotalMinutes >= 1
            ? $"{ReportText.Number((int)span.TotalMinutes)} min {span.Seconds:00} s"
            : $"{span.Seconds} s";
    }

    private static string Reason(ScanListItemDto scan) =>
        scan.Status == ScanStatus.Skipped ? ScanSkipMessages.For(scan.ErrorCode) : scan.ErrorCode ?? string.Empty;
}

public sealed class ExportActivityHandler(
    IAdminQueries queries,
    IAdminStore store,
    ReportExporter exporter,
    AdminContext context)
{
    public async Task<ExportFile> HandleAsync(ActivityListQuery query, ReportFormat format, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ExportChecks.EnsureFormat(format);
        var organization = query.OrganizationId is { } id ? await OrganizationChecks.LoadAsync(store, id, cancellationToken) : null;
        var rows = await queries.ExportActivityAsync(query, ReportExporter.MaxRows, cancellationToken);
        var scope = organization?.Name ?? (query.PlatformOnly == true ? "Platform only" : "All organizations");

        var table = new ReportTable(
            "Activity",
            [$"Organization: {scope}", $"Period: {ReportText.Period(query.From, query.To)}"],
            ["Date (IST)", "Organization", "Activity", "By"],
            rows.Select(a => (IReadOnlyList<string>)
            [
                ReportText.IstDateTime(a.OccurredAt),
                a.OrganizationName ?? "Platform",
                a.Summary,
                a.ActorName ?? "System",
            ]).ToList());

        context.Audit(organization?.Id, "history.exported", $"Activity exported ({ExportChecks.Label(format)}, {ReportText.Rows(table.Rows.Count)})", "organization", organization?.Id);
        await store.SaveChangesAsync(cancellationToken);
        var stem = organization is null ? "activity" : $"activity-{ReportExporter.Slug(organization.Name)}";
        return exporter.Create(table, format, stem);
    }
}