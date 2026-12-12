using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Application.Catalog;
using SolvoSky.Easm.Application.Findings;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Application.Dashboard;

/// <summary>
/// Turns the raw rows into the overview's lower half, counting only the modules the organisation may open:
/// certificates need SurfaceWatch, domains AssetScope, findings their own module.
/// </summary>
public static class InsightsBuilder
{
    /// <summary>Certificates show when they expire within this many days (or expired up to as long ago).</summary>
    public const int CertificateWindowDays = 30;

    /// <summary>Domains show earlier: renewing a domain can take longer than renewing a certificate.</summary>
    public const int DomainWindowDays = 60;

    public const int ChangeDays = 7;
    public const int MaxExpiring = 8;
    public const int MaxChanges = 12;
    public const int MaxExposed = 8;
    public const int MaxOldest = 3;

    public static readonly (string Label, int FromDays, int ToDays)[] AgeBands =
    [
        ("Under 7 days", 0, 7),
        ("7–30 days", 7, 30),
        ("30–90 days", 30, 90),
        ("Over 90 days", 90, int.MaxValue),
    ];

    public static InsightsDto Build(IReadOnlyList<ModuleDto> modules, InsightsData data, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(data);
        var allowed = modules.Select(m => m.Code).ToHashSet(StringComparer.Ordinal);
        var names = modules.SelectMany(m => m.SubModules).ToDictionary(s => s.Code, s => s.Name, StringComparer.Ordinal);
        var today = DateOnly.FromDateTime(now.ToOffset(IstCalendar.Offset).DateTime);
        var open = data.Open.Where(f => allowed.Contains(f.ModuleCode)).ToList();

        return new InsightsDto(
            Expiring(data.Expiries, allowed, today),
            DailyChanges(data.Moments.Where(m => allowed.Contains(m.ModuleCode)).ToList(), today),
            data.Changes
                .Where(c => allowed.Contains(c.ModuleCode) && c.At >= now.AddDays(-ChangeDays))
                .OrderByDescending(c => c.At)
                .Take(MaxChanges)
                .Select(c => new SurfaceChangeDto(
                    c.FindingId, c.Reference, c.Title, c.Severity, c.Fixed, c.At, c.ModuleCode, c.SubModuleCode,
                    names.GetValueOrDefault(c.SubModuleCode, c.SubModuleCode), c.Asset))
                .ToList(),
            Exposed(open),
            AgeBands.Select(b => new AgeBandDto(b.Label, open.Count(f => DaysOpen(f, now) >= b.FromDays && DaysOpen(f, now) < b.ToDays))).ToList(),
            open
                .Where(f => f.Severity >= FindingSeverity.High)
                .OrderByDescending(f => DaysOpen(f, now))
                .ThenByDescending(f => f.Severity)
                .Take(MaxOldest)
                .Select(f => new OldFindingDto(f.FindingId, f.Reference, f.Title, f.Severity, DaysOpen(f, now), f.ModuleCode, f.SubModuleCode))
                .ToList());
    }

    /// <summary>Red when expired or within a week, amber within a month, green after.</summary>
    public static ExpiryUrgency UrgencyOf(int daysLeft) => daysLeft switch
    {
        < 0 => ExpiryUrgency.Expired,
        <= 7 => ExpiryUrgency.Critical,
        <= 30 => ExpiryUrgency.Warning,
        _ => ExpiryUrgency.Healthy,
    };

    private static List<ExpiringItemDto> Expiring(IEnumerable<ExpiryRow> rows, HashSet<string> allowed, DateOnly today) =>
        rows
            .Select(r =>
            {
                var (module, sub, window) = r.Kind == ExpiryKind.Certificate
                    ? (ScanModules.SurfaceWatch, ScanModules.CertPulse, CertificateWindowDays)
                    : (ScanModules.AssetScope, ScanModules.WhoisWatchGuard, DomainWindowDays);
                var days = FindingColumns.RemainingDays(r.ExpiresAt, today) ?? int.MaxValue;
                return (Row: r, Module: module, Sub: sub, Days: days, Window: window);
            })
            .Where(x => allowed.Contains(x.Module) && x.Days <= x.Window && x.Days >= -CertificateWindowDays)
            .OrderBy(x => x.Days)
            .ThenBy(x => x.Row.Name, StringComparer.Ordinal)
            .DistinctBy(x => (x.Row.Kind, x.Row.Name))
            .Take(MaxExpiring)
            .Select(x => new ExpiringItemDto(x.Row.Kind, x.Row.Name, today.AddDays(x.Days), x.Days, UrgencyOf(x.Days), x.Module, x.Sub))
            .ToList();

    /// <summary>The last <see cref="ChangeDays"/> India days, oldest first: found per severity and fixed, zero when quiet.</summary>
    private static List<ChangeDayDto> DailyChanges(List<ChangeMoment> moments, DateOnly today)
    {
        DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(IstCalendar.Offset).DateTime);
        var byDay = moments.ToLookup(m => DayOf(m.At));
        return Enumerable.Range(0, ChangeDays)
            .Select(i => today.AddDays(i - ChangeDays + 1))
            .Select(day =>
            {
                var found = byDay[day].Where(m => !m.Fixed).ToList();
                int Of(FindingSeverity s) => found.Count(m => m.Severity == s);
                return new ChangeDayDto(
                    day,
                    new SeverityCountsDto(Of(FindingSeverity.Critical), Of(FindingSeverity.High), Of(FindingSeverity.Medium), Of(FindingSeverity.Low)),
                    byDay[day].Count(m => m.Fixed));
            })
            .ToList();
    }

    private static List<ExposedAssetDto> Exposed(List<OpenFindingRow> open) =>
        open
            .GroupBy(f => f.Asset, StringComparer.Ordinal)
            .Select(g =>
            {
                int Of(FindingSeverity s) => g.Count(f => f.Severity == s);
                var worst = g.OrderByDescending(f => f.Severity).First();
                return new ExposedAssetDto(
                    g.Key,
                    new SeverityCountsDto(Of(FindingSeverity.Critical), Of(FindingSeverity.High), Of(FindingSeverity.Medium), Of(FindingSeverity.Low)),
                    worst.ModuleCode,
                    worst.SubModuleCode);
            })
            .OrderByDescending(a => a.Open.Critical)
            .ThenByDescending(a => a.Open.High)
            .ThenByDescending(a => a.Open.Total)
            .ThenBy(a => a.Asset, StringComparer.Ordinal)
            .Take(MaxExposed)
            .ToList();

    private static int DaysOpen(OpenFindingRow finding, DateTimeOffset now) => Math.Max(0, (int)(now - finding.FirstSeenAt).TotalDays);
}