using System.Diagnostics;
using System.Net;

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

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.OpenPorts;

/// <summary>
/// SurfaceWatch › Open Ports: which TCP services the customer's servers expose. For each verified domain or
/// subdomain, the live hosts AssetScope found are resolved again on both resolvers; their public addresses (and IP
/// address identifiers) are checked on the curated port list (<see cref="PortCatalog"/>) with a plain connect – see
/// <see cref="PortProbe"/> – paced for the whole scan. CDN / WAF edge addresses (by CNAME or network owner) are the
/// provider's servers and are not scanned. An address shared by several identifiers is scanned once per run. One
/// finding per address and open port; a port found closed later resolves on its own, but an address where nothing
/// answered at all keeps its last result (it may be down or blocking the scanner).
/// </summary>
internal sealed partial class OpenPortsScanner(
    EasmDbContext db,
    IDnsOverHttps doh,
    FindingWriter findings,
    AssetObservationWriter observations,
    IOptions<ScanningOptions> options,
    IClock clock,
    ILogger<OpenPortsScanner> logger) : IModuleScanner
{
    private const string FindingType = "port";
    private const int PortParallelism = 16;

    public string ModuleCode => ScanModules.SurfaceWatch;

    public string SubModuleCode => ScanModules.OpenPorts;

    /// <summary>Addresses of domains and subdomains, and IP address identifiers.</summary>
    public IReadOnlySet<ScanTargetKind> TargetKinds => ScanTarget.NamesAndAddresses;

    public async Task RunAsync(ScanRunContext run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        var settings = options.Value;
        using var dnsPacer = new Pacer(settings.SafeDnsRate);
        using var connectPacer = new Pacer(settings.SafePortProbeRate);
        var dns = new DnsVerifier(doh, dnsPacer);
        var scannedThisRun = new HashSet<string>(StringComparer.Ordinal);
        var allKeys = PortCatalog.Ports.Select(p => (string?)OpenPortsRules.Key(p.Port)).ToList();

        foreach (var target in run.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var watch = Stopwatch.StartNew();
            if (!settings.PortScan)
            {
                HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Skipped, 0, watch, "port_scan_off");
                await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
                continue;
            }

            var hosts = await HostScope.HostsAsync(db, run, target, webOnly: false, settings.SafeSurfaceWatchMaxHosts, clock.UtcNow, cancellationToken).ConfigureAwait(false);
            var live = await HostScope.ResolveAsync(hosts, dns, cancellationToken).ConfigureAwait(false);
            var addresses = await AddressesAsync(live, cancellationToken).ConfigureAwait(false);
            var skippedEdge = addresses.Count(a => a.Value.Edge);
            var toScan = addresses
                .Where(a => !a.Value.Edge && scannedThisRun.Add(a.Key))
                .Take(settings.SafeSurfaceWatchMaxHosts)
                .ToList();

            var opened = 0;
            var resolved = 0;
            var openPorts = 0;
            var silent = 0;
            foreach (var (ip, info) in toScan)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var results = new PortResult[PortCatalog.Ports.Count];
                await Parallel.ForEachAsync(
                    Enumerable.Range(0, PortCatalog.Ports.Count),
                    new ParallelOptions { MaxDegreeOfParallelism = PortParallelism, CancellationToken = cancellationToken },
                    async (i, ct) =>
                    {
                        await connectPacer.WaitAsync(ct).ConfigureAwait(false);
                        results[i] = await PortProbe.CheckAsync(info.Address, PortCatalog.Ports[i].Port, ct).ConfigureAwait(false);
                    }).ConfigureAwait(false);

                var asset = await AddressAssets.GetOrAddAsync(db, run.Job.OrganizationId, ip, target.IdentifierId, clock.UtcNow, cancellationToken).ConfigureAwait(false);
                await findings.PreloadAsync(ModuleCode, SubModuleCode, FindingType, [asset], _ => allKeys, cancellationToken).ConfigureAwait(false);

                var open = results.Where(r => r.Open).OrderBy(r => r.Port).ToList();
                var hostNames = info.Hosts.Order(StringComparer.Ordinal).ToList();
                foreach (var result in open)
                {
                    var outcome = OpenPortsRules.Evaluate(ip, result, hostNames, open);
                    opened += await findings.UpsertAsync(ModuleCode, SubModuleCode, FindingType, asset, outcome.Key, outcome.Title, outcome.Rule, outcome.Evidence, cancellationToken).ConfigureAwait(false);
                }

                if (open.Count == 0)
                {
                    // Nothing answered at all: the server may be down or blocking the scanner – keep earlier results.
                    silent++;
                }
                else
                {
                    // A catalog port that is closed now: its earlier finding (if any) resolves after two such scans.
                    var openKeys = open.Select(r => OpenPortsRules.Key(r.Port)).ToHashSet(StringComparer.Ordinal);
                    foreach (var key in allKeys.OfType<string>().Where(k => !openKeys.Contains(k)))
                    {
                        resolved += await findings.MissingAsync(ModuleCode, SubModuleCode, FindingType, asset, key, cancellationToken).ConfigureAwait(false);
                    }
                }

                openPorts += open.Count;
                await HostScope.RecordAsync(db, observations, asset, SubModuleCode, new { ports = open.Select(r => r.Port).ToList() }, cancellationToken).ConfigureAwait(false);
            }

            run.Job.Count(0, opened, resolved);
            HostScope.Step(db, run, SubModuleCode, target.Value, ScanStepStatus.Succeeded, openPorts, watch, skippedEdge > 0 ? $"cdn_addresses_skipped_{skippedEdge}" : null);
            await HostScope.FinishTargetAsync(db, run, cancellationToken).ConfigureAwait(false);
            LogChecked(logger, run.Job.Id, target.Value, toScan.Count, openPorts, skippedEdge, silent);
        }
    }

    private sealed record AddressInfo(IPAddress Address, HashSet<string> Hosts, bool Edge);

    /// <summary>Public addresses of the live hosts with the host names on each; edge = a CDN / WAF server.</summary>
    private async Task<Dictionary<string, AddressInfo>> AddressesAsync(IReadOnlyList<ScopeHost> live, CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, AddressInfo>(StringComparer.Ordinal);
        foreach (var host in live)
        {
            var behindEdge = host.CnameChain.Any(EdgeNetworks.IsEdgeCname);
            foreach (var address in host.Addresses.Where(IpRanges.IsPublic))
            {
                var ip = address.ToString();
                if (!map.TryGetValue(ip, out var info))
                {
                    map[ip] = info = new AddressInfo(address, new HashSet<string>(StringComparer.Ordinal), behindEdge);
                }
                else if (behindEdge && !info.Edge)
                {
                    map[ip] = info = info with { Edge = true };
                }

                if (host.Asset.Kind != AssetKind.IpAddress)
                {
                    info.Hosts.Add(host.Asset.Value);
                }
            }
        }

        if (map.Count > 0)
        {
            // Network owner from earlier location lookups (results.ip_locations): Cloudflare, Akamai … are edges.
            var ips = map.Keys.ToList();
            var networks = await db.IpLocations.AsNoTracking()
                .Where(l => ips.Contains(l.Ip) && l.Network != null)
                .Select(l => new { l.Ip, l.Network })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (var row in networks.Where(n => EdgeNetworks.IsEdgeNetwork(n.Network)))
            {
                if (map.TryGetValue(row.Ip, out var info))
                {
                    map[row.Ip] = info with { Edge = true };
                }
            }
        }

        return map;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scan {ScanId}: Open Ports {Domain} – {Addresses} addresses checked, {Open} open ports, {Edge} CDN addresses skipped, {Silent} silent")]
    private static partial void LogChecked(ILogger logger, Guid scanId, string domain, int addresses, int open, int edge, int silent);
}