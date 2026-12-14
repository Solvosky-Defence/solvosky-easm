using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SolvoSky.Easm.Application.Common.Time;
using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;
using SolvoSky.Easm.Infrastructure.Scanning.Geo;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.HistoricIp;

/// <summary>
/// InfraSight › IP Tracking (code historic-ip): every address each live host has used – current DNS answers (both
/// resolvers), earlier scans and passive DNS – with location, ASN and hosting network. When a host is behind a
/// CDN/WAF today, earlier direct addresses are tested once over HTTPS: a valid certificate for the host there means
/// the origin is still reachable and the WAF can be bypassed. One finding per host: the table shows its current
/// address, the evidence keeps the full address history for the details dialog. Findings of the earlier layout
/// (one per host and address, keyed by the address) are no longer written and resolve on their own.
/// </summary>
internal sealed partial class HistoricIpScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    PassiveDnsClient passiveDns,
    IIpGeolocator geolocator,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<HistoricIpScanner> logger) : IModuleScanner
{
    private const string FindingType = "historic-ip";
    private const int MaxAddressesPerHost = 25;
    private const int MaxGeoLookupsPerRun = 30;
    private const int MaxOriginChecksPerHost = 5;
    private const int MaxOriginChecksPerRun = 30;

    private int geoLookups;
    private int originChecks;

    public string ModuleCode => ScanModules.AssetScope; // shown as Asset Radar › IP History (formerly InfraSight)

    public string SubModuleCode => ScanModules.HistoricIp;

    /// <summary>Hosts of domains and subdomains, and IP address identifiers (network, location and the host names seen on them).</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.NamesAndAddresses;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var pacer = new Pacer(settings.SafeDnsRate);
        using var geoPacer = new Pacer(1);
        var dns = new DnsVerifier(doh, pacer);

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            var now = clock.UtcNow;
            if (target.IsAddress)
            {
                await TrackAddressAsync(run, target, geoPacer, watch, now, cancellationToken).ConfigureAwait(false);
                continue;
            }

            var hosts = await InfraSightScope.HostsAsync(db, run, target, webOnly: false, settings.SafeInfraSightMaxHosts, now, cancellationToken).ConfigureAwait(false);
            var history = await passiveDns.LookupAsync(target.Domain, cancellationToken).ConfigureAwait(false);
            if (history is null)
            {
                run.MarkPartial("passive_dns_unavailable");
            }

            var byHost = (history ?? Array.Empty<PassiveDnsRecord>()).GroupBy(r => r.Host, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            var hostIds = hosts.Select(h => h.Id).ToList();
            var earlier = await db.Findings
                .Where(f => f.ModuleCode == ModuleCode && f.SubModuleCode == SubModuleCode && hostIds.Contains(f.AssetId))
                .Select(f => new { f.AssetId, f.Key, f.FirstSeenAt, f.Evidence })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            var opened = 0;
            var rows = 0;
            foreach (var host in hosts)
            {
                var resolution = await dns.ResolveAsync(host.Value, cancellationToken).ConfigureAwait(false);
                if (resolution.Kind == ResolutionKind.Unconfirmed)
                {
                    continue; // the resolvers disagree: keep the last result
                }

                var current = resolution.Kind == ResolutionKind.Resolved
                    ? resolution.Addresses.Where(IpRanges.IsPublic).Select(a => a.ToString()).ToHashSet(StringComparer.Ordinal)
                    : new HashSet<string>(StringComparer.Ordinal);

                // Merge the three sources: current DNS, passive DNS, earlier scans.
                var addresses = new Dictionary<string, IpHistory>(StringComparer.Ordinal);
                foreach (var ip in current)
                {
                    Merge(addresses, ip, now, now, "current DNS (both resolvers)");
                }

                foreach (var record in byHost.GetValueOrDefault(host.Value) ?? new List<PassiveDnsRecord>())
                {
                    Merge(addresses, record.Ip, record.FirstSeen, record.LastSeen, "passive DNS (AlienVault OTX)");
                }

                foreach (var row in earlier.Where(e => e.AssetId == host.Id))
                {
                    if (row.Key.Length > 0)
                    {
                        // Earlier layout: one finding per address.
                        var (_, lastSeen) = EarlierDates(row.Evidence);
                        Merge(addresses, row.Key, row.FirstSeenAt, lastSeen, "earlier scans");
                        continue;
                    }

                    foreach (var (ip, first, last) in EarlierAddresses(row.Evidence))
                    {
                        Merge(addresses, ip, first, last, "earlier scans");
                    }
                }

                var selected = addresses.Values
                    .Where(a => IPAddress.TryParse(a.Ip, out _))
                    .OrderByDescending(a => current.Contains(a.Ip))
                    .ThenByDescending(a => a.LastSeen)
                    .Take(MaxAddressesPerHost)
                    .ToList();
                if (selected.Count == 0)
                {
                    continue;
                }

                var places = await LocateAsync(selected.Select(a => a.Ip).ToList(), geoPacer, cancellationToken).ConfigureAwait(false);
                var facts = new HostFacts(host.Value, current, resolution.CnameChain, selected, places);
                var exposed = settings.OriginExposureCheck
                    ? await OriginChecksAsync(facts, settings, cancellationToken).ConfigureAwait(false)
                    : new Dictionary<string, string>(StringComparer.Ordinal);

                var trail = LocationTracking.Read(earlier.FirstOrDefault(e => e.AssetId == host.Id && e.Key.Length == 0)?.Evidence);
                var outcome = HistoricIpRules.Evaluate(facts, exposed, now, trail);
                opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, host, key: null, host.Value, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                rows++;

                // Rows of the earlier one-per-address layout are not shown any more; let them resolve.
                foreach (var legacy in earlier.Where(e => e.AssetId == host.Id && e.Key.Length > 0).Select(e => e.Key).Distinct(StringComparer.Ordinal))
                {
                    await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, host, legacy, cancellationToken).ConfigureAwait(false);
                }

                await InfraSightScope.RecordAsync(db, observations, host, SubModuleCode, new { addresses = current.Order(StringComparer.Ordinal).ToList() }, cancellationToken).ConfigureAwait(false);
            }

            run.Job.Count(0, opened, 0);
            InfraSightScope.Step(db, run, SubModuleCode, target.Domain, history is null ? ScanStepStatus.Failed : ScanStepStatus.Succeeded, rows, watch, history is null ? "passive_dns_unavailable" : null);
            await InfraSightScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Domain, rows, hosts.Count);
        }
    }

    /// <summary>
    /// IP address identifier: one row for the address itself – network, ASN and location now, the host names passive
    /// DNS saw on it, and a change of network owner since the previous scan.
    /// </summary>
    private async Task TrackAddressAsync(ScanRunContext run, ScanTarget target, Pacer geoPacer, Stopwatch watch, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ip = target.Address.ToString();
        var asset = await InfraSightScope.AddressAssetAsync(db, run, target, now, cancellationToken).ConfigureAwait(false);
        var hostnames = await passiveDns.LookupAddressAsync(target.Address, cancellationToken).ConfigureAwait(false);
        if (hostnames is null)
        {
            run.MarkPartial("passive_dns_unavailable");
        }

        var places = await LocateAsync([ip], geoPacer, cancellationToken).ConfigureAwait(false);
        var earlier = await db.Findings
            .Where(f => f.ModuleCode == ModuleCode && f.SubModuleCode == SubModuleCode && f.AssetId == asset.Id && f.Key == string.Empty)
            .Select(f => f.Evidence)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        string[] sources = hostnames is { Count: > 0 } ? ["verified IP identifier", "passive DNS (AlienVault OTX)"] : ["verified IP identifier"];
        var outcome = HistoricIpRules.EvaluateAddress(ip, places.GetValueOrDefault(ip), hostnames ?? [], EarlierNetwork(earlier), sources, now, LocationTracking.Read(earlier));
        var opened = await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, key: null, ip, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
        await InfraSightScope.RecordAsync(db, observations, asset, SubModuleCode, new { network = outcome.Evidence.Profile.Network, asn = outcome.Evidence.Profile.Asn }, cancellationToken).ConfigureAwait(false);

        run.Job.Count(0, opened, 0);
        InfraSightScope.Step(db, run, SubModuleCode, ip, hostnames is null ? ScanStepStatus.Failed : ScanStepStatus.Succeeded, 1, watch, hostnames is null ? "passive_dns_unavailable" : null);
        await InfraSightScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
        LogChecked(logger, run.Job.Id, ip, 1, 1);
    }

    /// <summary>Network owner the previous scan stored for an IP address identifier (evidence.profile.network), when known.</summary>
    internal static string? EarlierNetwork(string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(evidence);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("profile", out var profile) && profile.ValueKind == JsonValueKind.Object
                && profile.TryGetProperty("network", out var network) && network.ValueKind == JsonValueKind.String
                && network.GetString() is { Length: > 0 } value && value != "Unknown network"
                    ? value
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void Merge(Dictionary<string, IpHistory> addresses, string ip, DateTimeOffset? first, DateTimeOffset? last, string source)
    {
        if (!IPAddress.TryParse(ip, out var parsed))
        {
            return;
        }

        var key = parsed.ToString();
        if (!addresses.TryGetValue(key, out var entry))
        {
            addresses[key] = new IpHistory(key, first, last, [source]);
            return;
        }

        addresses[key] = entry with
        {
            FirstSeen = Min(entry.FirstSeen, first),
            LastSeen = Max(entry.LastSeen, last),
            Sources = entry.Sources.Contains(source) ? entry.Sources : [.. entry.Sources, source],
        };
    }

    private static DateTimeOffset? Min(DateTimeOffset? a, DateTimeOffset? b) => a is null ? b : b is null ? a : a < b ? a : b;

    private static DateTimeOffset? Max(DateTimeOffset? a, DateTimeOffset? b) => a is null ? b : b is null ? a : a > b ? a : b;

    /// <summary>First / last seen dates the previous scan stored in the evidence (columns firstSeen, lastSeen).</summary>
    internal static (DateTimeOffset? First, DateTimeOffset? Last) EarlierDates(string? evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return (null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(evidence);
            return (Column(document.RootElement, "firstSeen"), Column(document.RootElement, "lastSeen"));
        }
        catch (JsonException)
        {
            return (null, null);
        }

        static DateTimeOffset? Column(JsonElement root, string name) =>
            root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("columns", out var columns) && columns.ValueKind == JsonValueKind.Object
            && columns.TryGetProperty(name, out var cell) && cell.ValueKind == JsonValueKind.Object
            && cell.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String
            && DateOnly.TryParseExact(text.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
                : null;
    }

    /// <summary>Address history the previous scan stored in the evidence (addresses: ip, firstSeen, lastSeen).</summary>
    internal static IReadOnlyList<(string Ip, DateTimeOffset? First, DateTimeOffset? Last)> EarlierAddresses(string? evidence)
    {
        var result = new List<(string, DateTimeOffset?, DateTimeOffset?)>();
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return result;
        }

        try
        {
            using var document = JsonDocument.Parse(evidence);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("addresses", out var list) || list.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var item in list.EnumerateArray().Take(MaxAddressesPerHost))
            {
                if (item.ValueKind == JsonValueKind.Object && Text(item, "ip") is { } ip && IPAddress.TryParse(ip, out _))
                {
                    result.Add((ip, Day(Text(item, "firstSeen")), Day(Text(item, "lastSeen"))));
                }
            }
        }
        catch (JsonException)
        {
            result.Clear();
        }

        return result;

        static string? Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static DateTimeOffset? Day(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : null;

    /// <summary>Known locations from results.ip_locations; a few unknown addresses are looked up now (1 per second).</summary>
    private async Task<IReadOnlyDictionary<string, IpPlace>> LocateAsync(IReadOnlyList<string> ips, Pacer geoPacer, CancellationToken cancellationToken)
    {
        var known = await db.IpLocations.Where(l => ips.Contains(l.Ip)).ToListAsync(cancellationToken).ConfigureAwait(false);

        // Addresses located earlier in this run (another host of the same domain) are not saved yet.
        known.AddRange(db.IpLocations.Local.Where(l => ips.Contains(l.Ip) && known.All(k => k.Ip != l.Ip)).ToList());
        var places = new Dictionary<string, IpPlace>(StringComparer.Ordinal);
        foreach (var location in known.Where(l => !l.Failed))
        {
            places[location.Ip] = IpPlace.From(location.City, location.Country, location.CountryCode, location.Network, location.Asn);
        }

        foreach (var ip in ips.Where(ip => !places.ContainsKey(ip) && known.All(k => k.Ip != ip)))
        {
            if (!options.Value.GeoLocation || geoLookups >= MaxGeoLookupsPerRun)
            {
                break;
            }

            geoLookups++;
            await geoPacer.WaitAsync(cancellationToken).ConfigureAwait(false);
            var result = await geolocator.LookupAsync(IPAddress.Parse(ip), cancellationToken).ConfigureAwait(false);
            if (result.RateLimited)
            {
                geoLookups = MaxGeoLookupsPerRun;
                break;
            }

            var location = IpLocation.For(ip);
            if (result.Found)
            {
                location.Apply(result.Source ?? geolocator.Source, result.CountryCode, result.Country, result.Region, result.City, result.Latitude, result.Longitude, result.Asn, result.Network, clock.UtcNow);
                places[ip] = IpPlace.From(result.City, result.Country, result.CountryCode, result.Network, result.Asn);
            }
            else
            {
                location.MarkFailed(geolocator.Source, clock.UtcNow);
            }

            db.IpLocations.Add(location);
        }

        return places;
    }

    /// <summary>
    /// Origin exposure: only when the host is behind a CDN/WAF now, only for earlier addresses on a known non-CDN
    /// network. One HTTPS request pinned to that address with the host's name; success with a valid certificate for
    /// the host = exposed. A fresh probe per check so no pooled CDN connection is ever reused.
    /// </summary>
    private async Task<Dictionary<string, string>> OriginChecksAsync(HostFacts facts, ScanningOptions settings, CancellationToken cancellationToken)
    {
        var exposed = new Dictionary<string, string>(StringComparer.Ordinal);
        var edge = HistoricIpRules.EdgeProvider(facts);
        if (edge is null)
        {
            return exposed;
        }

        var candidates = facts.Addresses
            .Where(a => !facts.Current.Contains(a.Ip)
                && !EdgeNetworks.IsEdgeAddress(IPAddress.Parse(a.Ip))
                && facts.Places.TryGetValue(a.Ip, out var place) && place.Network is not null && !HistoricIpRules.IsEdgeNetwork(place.Network))
            .Take(MaxOriginChecksPerHost);
        foreach (var candidate in candidates)
        {
            if (originChecks >= MaxOriginChecksPerRun)
            {
                break;
            }

            originChecks++;
            using var probe = new SafeHttpProbe(settings.SafeUserAgent, 2);
            var result = await probe.ProbeAsync(facts.Host, [IPAddress.Parse(candidate.Ip)], cancellationToken).ConfigureAwait(false);
            if (result.HttpsStatus is { } status)
            {
                exposed[candidate.Ip] = $"HTTPS {status} with a valid certificate for {facts.Host} (bypasses {edge})";
            }
        }

        return exposed;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: IP Tracking {Domain} – {Rows} hosts tracked of {Hosts}")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int rows, int hosts);
}