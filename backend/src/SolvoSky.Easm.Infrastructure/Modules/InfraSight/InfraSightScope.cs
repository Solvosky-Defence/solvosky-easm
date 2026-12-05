using System.Diagnostics;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Domain.Scanning;
using SolvoSky.Easm.Infrastructure.Persistence;
using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Dns;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight;

/// <summary>
/// InfraSight's view of the shared <see cref="HostScope"/> (host selection, change history, saving per target),
/// capped by <see cref="ScanningOptions.InfraSightMaxHosts"/> in the scanners.
/// </summary>
internal static class InfraSightScope
{
    /// <param name="webOnly">Only hosts that answered on HTTP or HTTPS in the last AssetScope probe (Tech Stack).</param>
    public static Task<IReadOnlyList<Asset>> HostsAsync(EasmDbContext db, ScanRunContext run, ScanTarget target, bool webOnly, int max, DateTimeOffset now, CancellationToken cancellationToken) =>
        HostScope.HostsAsync(db, run, target, webOnly, max, now, cancellationToken);

    /// <summary>The asset of an IP address identifier (shared by Tech Stack and IP Tracking, see <see cref="AddressAssets"/>).</summary>
    public static Task<Asset> AddressAssetAsync(EasmDbContext db, ScanRunContext run, ScanTarget target, DateTimeOffset now, CancellationToken cancellationToken) =>
        AddressAssets.GetOrAddAsync(db, run, target, now, cancellationToken);

    public static Task<IReadOnlyList<ScopeHost>> ResolveAsync(IReadOnlyList<Asset> hosts, DnsVerifier dns, CancellationToken cancellationToken) =>
        HostScope.ResolveAsync(hosts, dns, cancellationToken);

    public static Task RecordAsync(EasmDbContext db, AssetObservationWriter observations, Asset asset, string kind, object state, CancellationToken cancellationToken) =>
        HostScope.RecordAsync(db, observations, asset, kind, state, cancellationToken);

    public static Task FinishTargetAsync(EasmDbContext db, ScanRunContext run, CancellationToken cancellationToken) =>
        HostScope.FinishTargetAsync(db, run, cancellationToken);

    public static void Step(EasmDbContext db, ScanRunContext run, string subModule, string target, ScanStepStatus status, int items, Stopwatch watch, string? error) =>
        HostScope.Step(db, run, subModule, target, status, items, watch, error);
}