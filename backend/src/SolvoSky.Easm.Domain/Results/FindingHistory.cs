using System.Security.Cryptography;
using System.Text;

using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Results;

/// <summary>
/// What a scan saw on an asset, stored only when it differs from the previous observation of the same kind
/// (e.g. "subdomain": addresses, CNAME, HTTP result; "whois": registrar, dates, name servers). Together they are the
/// asset's change history ("IP changed from A to B on 5 Dec"). Never updated (application interceptor + database
/// trigger); rows older than the retention period are deleted by the Worker, except the latest one of each kind.
/// </summary>
public sealed class AssetObservation : Entity, ITenantOwned
{
    public const int KindMaxLength = 30;
    public const int HashLength = 64;
    public const int DataMaxLength = 64 * 1024;

    private AssetObservation()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid AssetId { get; private set; }

    /// <summary>The scan that made the observation; null when recorded outside a scan.</summary>
    public Guid? ScanJobId { get; private set; }

    /// <summary>Observation type, e.g. subdomain, whois, ports, mail-records.</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>The observed values as a JSON document (jsonb), built by a JSON serializer.</summary>
    public string Data { get; private set; } = string.Empty;

    /// <summary>SHA-256 of <see cref="Data"/> (lower-case hex) to compare observations cheaply.</summary>
    public string Hash { get; private set; } = string.Empty;

    public DateTimeOffset ObservedAt { get; private set; }

    public static AssetObservation Record(Asset asset, Guid? scanJobId, string kind, string data, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(data);
        if (kind.Length > KindMaxLength || data.Length > DataMaxLength)
        {
            throw new ArgumentException("Observation kind or data is too long.");
        }

        return new AssetObservation
        {
            OrganizationId = asset.OrganizationId,
            AssetId = asset.Id,
            ScanJobId = scanJobId,
            Kind = kind,
            Data = data,
            Hash = HashOf(data),
            ObservedAt = now,
        };
    }

    public static string HashOf(string data) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(data ?? string.Empty)));
}

/// <summary>
/// A scan that saw a finding (one row per finding and scan): "seen in 12 of the last 14 scans" and per-scan
/// timelines. Kept for the retention period.
/// </summary>
public sealed class FindingScan : Entity, ITenantOwned
{
    private FindingScan()
    {
    }

    public Guid OrganizationId { get; private set; }

    public Guid FindingId { get; private set; }

    public Guid ScanJobId { get; private set; }

    public DateTimeOffset SeenAt { get; private set; }

    public static FindingScan Record(Finding finding, Guid scanJobId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(finding);
        if (scanJobId == Guid.Empty)
        {
            throw new ArgumentException("A scan is required.", nameof(scanJobId));
        }

        return new FindingScan { OrganizationId = finding.OrganizationId, FindingId = finding.Id, ScanJobId = scanJobId, SeenAt = now };
    }
}
