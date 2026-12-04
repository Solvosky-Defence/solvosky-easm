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
    public static async Task<Asset> GetOrAddAsync(EasmDbContext db, ScanRunContext run, ScanTarget target, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(target);
        var ip = target.Address.ToString();
        var asset = db.Assets.Local.FirstOrDefault(a => a.Kind == AssetKind.IpAddress && a.Value == ip)
            ?? await db.Assets.SingleOrDefaultAsync(a => a.Kind == AssetKind.IpAddress && a.Value == ip, cancellationToken).ConfigureAwait(false);
        if (asset is null)
        {
            asset = Asset.Discover(run.Job.OrganizationId, AssetKind.IpAddress, ip, ip, target.IdentifierId, baseline: true, now);
            db.Assets.Add(asset);
        }

        return asset;
    }
}