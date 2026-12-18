using System.Globalization;
using System.Net;
using System.Net.Sockets;

using SolvoSky.Easm.Application.Admin;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Domain.Scope;

namespace SolvoSky.Easm.Application.WatchList.Profile;

/// <summary>Rules of the asset detail page (pure functions, unit-tested).</summary>
public static class WatchListProfileRules
{
    public const int HistoryScans = 20;
    public const int HistoryDiscoveryDays = 15;

    private static readonly ScanStatus[] Finished = [ScanStatus.Succeeded, ScanStatus.Partial, ScanStatus.Failed];

    /// <summary>A and AAAA from the host's last proven resolution, CNAME chain, and name servers from WHOIS.</summary>
    public static WatchListDnsDto Dns(WatchListHostDto? host, WatchListWhoisDto? whois)
    {
        var addresses = host?.Addresses ?? [];
        static bool IsV6(string ip) => IPAddress.TryParse(ip, out var a) && a.AddressFamily == AddressFamily.InterNetworkV6;
        return new WatchListDnsDto(
            addresses.Where(ip => !IsV6(ip)).ToList(),
            addresses.Where(IsV6).ToList(),
            host?.CnameChain ?? [],
            whois?.NameServers.Select(n => n.ToLowerInvariant()).Distinct(StringComparer.Ordinal).ToList() ?? []);
    }

    /// <summary>Latest finished scan and how many scans ran in the last 30 days.</summary>
    public static WatchListScanHealthDto ScanHealth(IReadOnlyList<WatchListScanRow> scans, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(scans);
        var last = scans.Where(s => Finished.Contains(s.Status) && s.FinishedAt is not null).MaxBy(s => s.FinishedAt);
        var since = now.AddDays(-30);
        return new WatchListScanHealthDto(last?.Status, last?.FinishedAt, scans.Count(s => s.CreatedAt >= since));
    }

    /// <summary>
    /// History, newest first: when the identifier was added and verified, the latest scans, and the days new
    /// subdomains were found (India days, last <see cref="HistoryDiscoveryDays"/> days with discoveries).
    /// </summary>
    public static IReadOnlyList<WatchListEventDto> History(
        Workspace.WatchListItemDto item,
        IReadOnlyList<WatchListScanRow> scans,
        IEnumerable<WatchListHostRow> hosts,
        Func<string, string> moduleName)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(scans);
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(moduleName);

        var events = new List<WatchListEventDto> { new(item.SubmittedAt, "added", $"{item.Value} added to Asset Radar") };
        if (item.ReviewedAt is { } reviewed && item.Status == VerificationStatus.Verified)
        {
            events.Add(new WatchListEventDto(reviewed, "verified", "Verified – monitoring started"));
        }

        events.AddRange(scans.Take(HistoryScans).Select(s => new WatchListEventDto(
            s.FinishedAt ?? s.CreatedAt,
            "scan",
            $"{moduleName(s.ModuleCode)} scan {ScanWord(s.Status)}",
            s.Status.ToString())));

        events.AddRange(hosts
            .Where(h => WatchListFootprint.IsSubdomainOf(h, h.RootDomain))
            .DistinctBy(h => h.Name, StringComparer.Ordinal)
            .GroupBy(h => DateOnly.FromDateTime(h.FirstSeenAt.ToOffset(IstCalendar.Offset).DateTime))
            .OrderByDescending(g => g.Key)
            .Take(HistoryDiscoveryDays)
            .Select(g => new WatchListEventDto(
                g.Min(h => h.FirstSeenAt),
                "discovered",
                g.Count() == 1
                    ? $"New subdomain found: {g.First().Name}"
                    : $"{g.Count().ToString("N0", CultureInfo.InvariantCulture)} new subdomains found")));

        return events.OrderByDescending(e => e.At).ToList();
    }

    private static string ScanWord(ScanStatus status) => status switch
    {
        ScanStatus.Succeeded => "completed",
        ScanStatus.Partial => "partly completed",
        ScanStatus.Failed => "failed",
        ScanStatus.Cancelled => "cancelled",
        ScanStatus.Skipped => "skipped",
        ScanStatus.Running => "running",
        _ => "queued",
    };
}