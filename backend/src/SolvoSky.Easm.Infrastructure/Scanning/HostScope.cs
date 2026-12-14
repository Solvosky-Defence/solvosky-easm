using System.Diagnostics;
using System.Net;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Common.Validation;
using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>A live host of a verified domain with the addresses both resolvers proved now.</summary>
internal sealed record ScopeHost(Asset Asset, IReadOnlyList<IPAddress> Addresses, IReadOnlyList<string> CnameChain);

/// <summary>
/// Which hosts the host-based modules (InfraSight, SurfaceWatch) look at: the live hosts AssetScope found for a
/// verified domain or subdomain (the identifier itself first, then the shortest names), capped by the caller.
/// Without an AssetScope scan only the identifier itself is used. Every host is resolved again on both resolvers;
/// only proven public addresses are ever contacted. An IP address identifier is one host of its own: its verified,
/// public address is used as it is (no DNS).
/// </summary>
internal static class HostScope
{
    /// <summary>
    /// Host names resolved at the same time. Each lookup waits for both DNS-over-HTTPS answers (often 0.1–0.5 s), so one
    /// at a time made 150 hosts take a minute per sub-module; the query rate stays limited by the scan's DNS pacer.
    /// </summary>
    public const int ResolveParallelism = 8;

    /// <param name="webOnly">Only hosts that answered on HTTP or HTTPS in the last AssetScope probe (web checks).</param>
    /// <param name="allAddresses">
    /// Address checks (Open Ports, IP Reputation): every live host, also wildcard names and hosts that have a private
    /// address next to public ones – only their public addresses are ever contacted (<see cref="ResolveAsync"/>).
    /// </param>
    public static async Task<IReadOnlyList<Asset>> HostsAsync(EasmDbContext db, ScanRunContext run, ScanTarget target, bool webOnly, int max, DateTimeOffset now, CancellationToken cancellationToken, bool allAddresses = false)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.IsAddress)
        {
            return [await AddressAssets.GetOrAddAsync(db, run, target, now, cancellationToken).ConfigureAwait(false)];
        }

        var root = target.Domain;
        var assets = await db.Assets
            .Where(a => a.RootDomain == root && (a.Kind == AssetKind.Subdomain || a.Kind == AssetKind.Domain)
                && a.State != AssetState.Inactive && (allAddresses || (!a.IsWildcard && !a.HasNonPublicAddress))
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

    /// <summary>
    /// Resolves the hosts on both resolvers (paced); unresolved or private-only hosts are left out. An IP address
    /// asset needs no DNS: its own address, if public.
    /// </summary>
    /// <param name="keepKnown">
    /// Address checks: when the resolvers disagree right now (a DNS hiccup, not "does not exist"), the public addresses
    /// the Subdomain Mapper proved on both resolvers are used, so no address is skipped because of one bad answer.
    /// </param>
    public static async Task<IReadOnlyList<ScopeHost>> ResolveAsync(IReadOnlyList<Asset> hosts, DnsVerifier dns, CancellationToken cancellationToken, bool keepKnown = false)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        ArgumentNullException.ThrowIfNull(dns);
        var results = new ScopeHost?[hosts.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, hosts.Count),
            new ParallelOptions { MaxDegreeOfParallelism = ResolveParallelism, CancellationToken = cancellationToken },
            async (i, ct) =>
            {
                var host = hosts[i];
                if (host.Kind == AssetKind.IpAddress)
                {
                    if (IPAddress.TryParse(host.Value, out var own) && IpRanges.IsPublic(own))
                    {
                        results[i] = new ScopeHost(host, [own], []);
                    }

                    return;
                }

                var resolution = await dns.ResolveAsync(host.Value, ct).ConfigureAwait(false);
                var addresses = resolution.Kind == ResolutionKind.Resolved
                    ? resolution.Addresses.Where(IpRanges.IsPublic).ToList()
                    : keepKnown && resolution.Kind == ResolutionKind.Unconfirmed
                        ? KnownPublic(host)
                        : [];
                if (addresses.Count > 0)
                {
                    results[i] = new ScopeHost(host, addresses, resolution.CnameChain);
                }
            }).ConfigureAwait(false);

        // Same order as the hosts (the identifier first, then the shortest names).
        return results.OfType<ScopeHost>().ToList();
    }

    /// <summary>Public addresses stored on the host by the Subdomain Mapper (proven on both resolvers then).</summary>
    internal static List<IPAddress> KnownPublic(Asset host) =>
        host.Addresses
            .Select(a => IPAddress.TryParse(a, out var address) ? address : null)
            .OfType<IPAddress>()
            .Where(IpRanges.IsPublic)
            .Distinct()
            .ToList();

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