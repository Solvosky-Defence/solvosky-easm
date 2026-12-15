using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Scanning;

namespace SolvoSky.Easm.Application.Admin.History;

/// <summary>
/// Scan history summary of one organisation (CPanel → Organization → Modules): totals by result, scans this month
/// (India time) and one line per module. Counts only – the CPanel never shows alert details.
/// </summary>
public sealed class GetScanSummaryHandler(IScanAdministration scans, IAdminStore store, IClock clock)
{
    /// <summary>Most recent scans that are summarised (years of daily scans of every module fit easily).</summary>
    public const int MaxScans = 50_000;

    public async Task<ScanSummaryDto> HandleAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        await OrganizationChecks.LoadAsync(store, organizationId, cancellationToken);
        var rows = await scans.ListForSummaryAsync(organizationId, MaxScans, cancellationToken);
        var today = IstCalendar.Today(clock);
        var monthStart = new DateTimeOffset(today.Year, today.Month, 1, 0, 0, 0, IstCalendar.Offset);
        return ScanSummaryBuilder.Build(rows, monthStart);
    }
}