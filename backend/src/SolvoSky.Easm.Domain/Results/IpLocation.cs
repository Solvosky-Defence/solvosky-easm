using SolvoSky.Easm.Domain.Common;

namespace SolvoSky.Easm.Domain.Results;

/// <summary>
/// Where a public IP address is located (country, city, coordinates) and which network owns it. Shared reference
/// data, not owned by an organisation: it holds no customer information, only facts about a public address, and is
/// reused for every organisation whose assets resolve to the address. Refreshed by the Worker (default every 30 days).
/// </summary>
public sealed class IpLocation : Entity
{
    public const int IpMaxLength = 45;
    public const int TextMaxLength = 100;
    public const int NetworkMaxLength = 200;
    public const int SourceMaxLength = 30;

    private IpLocation()
    {
    }

    /// <summary>Canonical text form of the address (IPv4 dotted, IPv6 compressed).</summary>
    public string Ip { get; private set; } = string.Empty;

    public string? CountryCode { get; private set; }

    public string? Country { get; private set; }

    public string? Region { get; private set; }

    public string? City { get; private set; }

    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    /// <summary>Autonomous system, e.g. AS16509.</summary>
    public string? Asn { get; private set; }

    /// <summary>Network owner, e.g. Amazon.com, Inc.</summary>
    public string? Network { get; private set; }

    public string Source { get; private set; } = string.Empty;

    public DateTimeOffset LookedUpAt { get; private set; }

    /// <summary>The last lookup gave no location (retried later).</summary>
    public bool Failed { get; private set; }

    public static IpLocation For(string ip)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ip);
        if (ip.Length > IpMaxLength)
        {
            throw new ArgumentException("Not an IP address.", nameof(ip));
        }

        return new IpLocation { Ip = ip };
    }

    public void Apply(string source, string? countryCode, string? country, string? region, string? city, double? latitude, double? longitude, string? asn, string? network, DateTimeOffset now)
    {
        var validPoint = latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;
        Source = Clip(source, SourceMaxLength) ?? "unknown";
        CountryCode = Clip(countryCode, 2)?.ToUpperInvariant();
        Country = Clip(country, TextMaxLength);
        Region = Clip(region, TextMaxLength);
        City = Clip(city, TextMaxLength);
        Latitude = validPoint ? latitude : null;
        Longitude = validPoint ? longitude : null;
        Asn = Clip(asn, 20);
        Network = Clip(network, NetworkMaxLength);
        LookedUpAt = now;
        Failed = !validPoint;
    }

    public void MarkFailed(string source, DateTimeOffset now)
    {
        Source = Clip(source, SourceMaxLength) ?? "unknown";
        LookedUpAt = now;
        Failed = true;
    }

    private static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = new string(value.Trim().Where(c => !char.IsControl(c)).ToArray());
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }
}
