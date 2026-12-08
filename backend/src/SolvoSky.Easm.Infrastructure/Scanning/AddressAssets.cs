using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// The asset of an IP address identifier, shared by every module that scans addresses (today InfraSight: Tech
/// Stack and IP Tracking): one asset per organisation and address, whichever sub-module saw it first. Like a domain identifier it
/// is Active from the start (the customer named it; it is not a discovery).
/// </summary>
internal static class AddressAssets
{
    public static Task<Asset> GetOrAddAsync(EasmDbContext db, ScanRunContext run, ScanTarget target, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(target);
        return GetOrAddAsync(db, run.Job.OrganizationId, target.Address.ToString(), target.IdentifierId, now, cancellationToken);
    }

    /// <summary>
    /// The asset of a public address found under a verified identifier (e.g. an address a verified domain resolves
    /// to – SurfaceWatch Open Ports). <paramref name="ip"/> must be canonical text of a public address.
    /// </summary>
    public static async Task<Asset> GetOrAddAsync(EasmDbContext db, Guid organizationId, string ip, Guid identifierId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var asset = await FindAsync(db, ip, cancellationToken).ConfigureAwait(false);
        if (asset is null)
        {
            asset = Asset.Discover(organizationId, AssetKind.IpAddress, ip, ip, identifierId, baseline: true, now);
            db.Assets.Add(asset);
        }

        return asset;
    }

    /// <summary>The existing asset of an address, or null – never adds one.</summary>
    public static async Task<Asset?> FindAsync(EasmDbContext db, string ip, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentException.ThrowIfNullOrWhiteSpace(ip);
        return db.Assets.Local.FirstOrDefault(a => a.Kind == AssetKind.IpAddress && a.Value == ip)
            ?? await db.Assets.SingleOrDefaultAsync(a => a.Kind == AssetKind.IpAddress && a.Value == ip, cancellationToken).ConfigureAwait(false);
    }
}