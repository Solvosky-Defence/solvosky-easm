using System.Net;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Dashboard;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Dashboard;

/// <summary>
/// Global Threat Map. Assets and findings are read through the tenant filter (current organisation only); the IP
/// location cache is shared reference data and is only joined to this organisation's own addresses.
/// </summary>
internal sealed partial class DashboardQueries(EasmDbContext db) : IDashboardQueries
{
    private const int MaxListed = 5;

    public async Task<ThreatMapDto> ThreatMapAsync(int maxPoints, CancellationToken cancellationToken)
    {
        var assets = await db.Assets.AsNoTracking()
            .Where(a => a.State != AssetState.Inactive && a.Addresses.Count > 0)
            .Select(a => new { a.Id, a.Value, a.Addresses })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var byAddress = new Dictionary<string, List<(Guid Id, string Host)>>(StringComparer.Ordinal);
        foreach (var asset in assets)
        {
            foreach (var raw in asset.Addresses)
            {
                if (IPAddress.TryParse(raw, out var address) && IpRanges.IsPublic(address))
                {
                    var ip = address.ToString();
                    if (!byAddress.TryGetValue(ip, out var list))
                    {
                        byAddress[ip] = list = [];
                    }

                    list.Add((asset.Id, asset.Value));
                }
            }
        }

        if (byAddress.Count == 0)
        {
            return new ThreatMapDto([], 0, 0, 0, null);
        }

        var locations = new List<IpLocation>();
        foreach (var chunk in byAddress.Keys.Chunk(5000))
        {
            locations.AddRange(await db.IpLocations.AsNoTracking()
                .Where(l => chunk.Contains(l.Ip) && !l.Failed && l.Latitude != null && l.Longitude != null)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false));
        }

        var open = (await db.Findings.AsNoTracking()
                .Where(f => f.Status == FindingStatus.Open)
                .GroupBy(f => f.AssetId)
                .Select(g => new { AssetId = g.Key, Count = g.Count(), Max = g.Max(f => f.Severity) })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToDictionary(x => x.AssetId);

        // One point per place: coordinates rounded to 0.1° (about 10 km) so a city's addresses share a marker.
        var points = locations
            .GroupBy(l => (Lat: Math.Round(l.Latitude!.Value, 1), Lon: Math.Round(l.Longitude!.Value, 1)))
            .Select(place =>
            {
                var first = place.First();
                var placeAssets = place.SelectMany(l => byAddress[l.Ip]).DistinctBy(a => a.Id).ToList();
                var findings = placeAssets.Select(a => open.GetValueOrDefault(a.Id)).Where(x => x is not null).ToList();
                return new ThreatMapPointDto(
                    place.Key.Lat,
                    place.Key.Lon,
                    first.City,
                    first.Region,
                    first.Country,
                    first.CountryCode,
                    placeAssets.Count,
                    place.Count(),
                    findings.Sum(x => x!.Count),
                    findings.Count == 0 ? null : findings.Max(x => x!.Max),
                    placeAssets.Select(a => a.Host).Order(StringComparer.Ordinal).Take(MaxListed).ToList(),
                    place.Select(l => l.Ip).Order(StringComparer.Ordinal).Take(MaxListed).ToList(),
                    place.Select(l => l.Network).OfType<string>().Distinct(StringComparer.Ordinal).Take(3).ToList());
            })
            .OrderByDescending(p => p.MaxSeverity ?? (FindingSeverity)(-1))
            .ThenByDescending(p => p.Assets)
            .Take(Math.Clamp(maxPoints, 1, 2000))
            .ToList();

        return new ThreatMapDto(
            points,
            locations.Count,
            byAddress.Count - locations.Count,
            locations.Select(l => l.CountryCode).OfType<string>().Distinct(StringComparer.Ordinal).Count(),
            locations.Count == 0 ? null : locations.Max(l => l.LookedUpAt));
    }
}