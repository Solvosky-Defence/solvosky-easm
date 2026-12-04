using System.Diagnostics;
using System.Net;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight;

/// <summary>A live host of a verified domain with the addresses both resolvers proved now.</summary>
internal sealed record ScopeHost(Asset Asset, IReadOnlyList<IPAddress> Addresses, IReadOnlyList<string> CnameChain);

/// <summary>
/// Which hosts InfraSight looks at: the live hosts AssetScope found for a verified domain or subdomain (the
/// identifier itself first, then the shortest names), capped by <see cref="ScanningOptions.InfraSightMaxHosts"/>.
/// Without an AssetScope scan only the identifier itself is used. Every host is resolved again on both resolvers;
/// only proven public addresses are ever contacted. An IP address identifier is one host of its own: its verified,
/// public address is used as it is (no DNS).
/// </summary>
internal static class InfraSightScope
{
    /// <param name="webOnly">Only hosts that answered on HTTP or HTTPS in the last AssetScope probe (Tech Stack).</param>
    public static async Task<IReadOnlyList<Asset>> HostsAsync(EasmDbContext db, ScanRunContext run, ScanTarget target, bool webOnly, int max, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.IsAddress)
        {
            return [await AddressAssets.GetOrAddAsync(db, run, target, now, cancellationToken).ConfigureAwait(false)];
        }

        var root = target.Domain;
        var assets = await db.Assets
            .Where(a => a.RootDomain == root && (a.Kind == AssetKind.Subdomain || a.Kind == AssetKind.Domain)
                && a.State != AssetState.Inactive && !a.IsWildcard && !a.HasNonPublicAddress
                && (!webOnly || a.Value == root || a.HttpStatus != null || a.HttpsStatus != null))
            .OrderByDescending(a => a.Value == root)
            .ThenBy(a => a.Value.Length)
            .ThenBy(a => a.Value)
            .Take(max * 2)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // One asset per host name (AssetScope's Subdomain asset before WHOIS's Domain asset).
        var hosts = assets
            .GroupBy(a => a.Value, StringComparer.Ordinal)
            .Select(g => g.OrderBy(a => a.Kind == AssetKind.Subdomain ? 0 : 1).First())
            .Take(max)
            .ToList();

        if (!hosts.Any(h => h.Value == root))
        {
            var domain = await db.Assets.SingleOrDefaultAsync(a => a.Kind == AssetKind.Domain && a.Value == root, cancellationToken).ConfigureAwait(false);
            if (domain is null)
            {
                domain = Asset.Discover(run.Job.OrganizationId, AssetKind.Domain, root, root, target.IdentifierId, baseline: true, now);
                db.Assets.Add(domain);
            }

            hosts.Insert(0, domain);
        }

        return hosts;
    }

    /// <summary>The asset of an IP address identifier (shared by Tech Stack and IP Tracking, see <see cref="AddressAssets"/>).</summary>
    public static Task<Asset> AddressAssetAsync(EasmDbContext db, ScanRunContext run, ScanTarget target, DateTimeOffset now, CancellationToken cancellationToken) =>
        AddressAssets.GetOrAddAsync(db, run, target, now, cancellationToken);

    /// <summary>
    /// Resolves the hosts on both resolvers (paced); unresolved or private-only hosts are left out. An IP address
    /// asset needs no DNS: its own address, if public.
    /// </summary>
    public static async Task<IReadOnlyList<ScopeHost>> ResolveAsync(IReadOnlyList<Asset> hosts, DnsVerifier dns, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(dns);
        var resolved = new List<ScopeHost>(hosts.Count);
        foreach (var host in hosts)
        {
            if (host.Kind == AssetKind.IpAddress)
            {
                if (IPAddress.TryParse(host.Value, out var own) && IpRanges.IsPublic(own))
                {
                    resolved.Add(new ScopeHost(host, [own], []));
                }

                continue;
            }

            var resolution = await dns.ResolveAsync(host.Value, cancellationToken).ConfigureAwait(false);
            var addresses = resolution.Kind == ResolutionKind.Resolved
                ? resolution.Addresses.Where(IpRanges.IsPublic).ToList()
                : [];
            if (addresses.Count > 0)
            {
                resolved.Add(new ScopeHost(host, addresses, resolution.CnameChain));
            }
        }

        return resolved;
    }

    /// <summary>
    /// Writes the host's state to its change history (asset_observations) – only when it differs from the last
    /// observation of the same kind, so an unchanged host adds nothing.
    /// </summary>
    public static async Task RecordAsync(EasmDbContext db, AssetObservationWriter observations, Asset asset, string kind, object state, CancellationToken cancellationToken)
    {
        var snapshot = AssetObservationWriter.Snapshot(state);
        var isNew = db.Entry(asset).State == EntityState.Added;
        var previous = isNew
            ? null
            : await db.AssetObservations.Where(o => o.AssetId == asset.Id && o.Kind == kind)
                .OrderByDescending(o => o.ObservedAt)
                .Select(o => o.Data)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        observations.Record(asset, kind, previous is null ? null : Normalize(previous), snapshot);
    }

    /// <summary>The database returns jsonb re-formatted; re-serialise so equal content compares equal.</summary>
    private static string Normalize(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return AssetObservationWriter.Snapshot(document.RootElement);
    }

    /// <summary>Saves one target's results with the scan's progress and starts a clean change tracker.</summary>
    public static async Task FinishTargetAsync(EasmDbContext db, ScanRunContext run, CancellationToken cancellationToken)
    {
        run.Job.TargetDone();
        await db.SaveWithScanJobAsync(run.Job, cancellationToken).ConfigureAwait(false);
        db.ChangeTracker.Clear();
        db.Attach(run.Job);
    }

    public static void Step(EasmDbContext db, ScanRunContext run, string subModule, string target, ScanStepStatus status, int items, Stopwatch watch, string? error) =>
        db.ScanSteps.Add(ScanStep.Record(run.Job, subModule, target, status, items, watch.Elapsed, error));
}