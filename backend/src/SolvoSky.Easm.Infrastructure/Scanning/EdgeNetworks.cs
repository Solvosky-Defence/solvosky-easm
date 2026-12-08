using System.Net;
using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// CDN / WAF edge detection shared by the modules: an address that belongs to an edge network (by the owner name
/// the location services report) or that a host reaches through an edge CNAME is the provider's server, not the
/// customer's – SurfaceWatch does not port-scan it, InfraSight reports the host as "behind" it.
/// </summary>
internal static partial class EdgeNetworks
{
    /// <summary>
    /// Cloudflare's published address ranges (https://www.cloudflare.com/ips-v4 and /ips-v6, checked 2026-12-07).
    /// A proxied Cloudflare site resolves straight to these addresses (no CNAME), and Cloudflare answers on many ports
    /// itself (80, 443, 2052–2096, 8080, 8443, 8880) – without this list those would look like the customer's own open
    /// ports whenever the location lookup is off or has not run yet. Update when Cloudflare changes its list.
    /// </summary>
    private static readonly IPNetwork[] CloudflareRanges =
    [
        IPNetwork.Parse("173.245.48.0/20"), IPNetwork.Parse("103.21.244.0/22"), IPNetwork.Parse("103.22.200.0/22"),
        IPNetwork.Parse("103.31.4.0/22"), IPNetwork.Parse("141.101.64.0/18"), IPNetwork.Parse("108.162.192.0/18"),
        IPNetwork.Parse("190.93.240.0/20"), IPNetwork.Parse("188.114.96.0/20"), IPNetwork.Parse("197.234.240.0/22"),
        IPNetwork.Parse("198.41.128.0/17"), IPNetwork.Parse("162.158.0.0/15"), IPNetwork.Parse("104.16.0.0/13"),
        IPNetwork.Parse("104.24.0.0/14"), IPNetwork.Parse("172.64.0.0/13"), IPNetwork.Parse("131.0.72.0/22"),
        IPNetwork.Parse("2400:cb00::/32"), IPNetwork.Parse("2606:4700::/32"), IPNetwork.Parse("2803:f800::/32"),
        IPNetwork.Parse("2405:b500::/32"), IPNetwork.Parse("2405:8100::/32"), IPNetwork.Parse("2a06:98c0::/29"),
        IPNetwork.Parse("2c0f:f248::/32"),
    ];

    [GeneratedRegex("cloudflare|akamai|fastly|incapsula|imperva|sucuri|stackpath|cdn77|edgecast|limelight|cachefly|bunny", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NetworkRegex();

    [GeneratedRegex(@"\.(cloudfront\.net|cdn\.cloudflare\.net|akamaiedge\.net|edgekey\.net|edgesuite\.net|fastly\.net|fastlylb\.net|incapdns\.net|azurefd\.net|azureedge\.net|sucuri\.net)\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CnameRegex();

    /// <summary>The network owner name is a CDN / WAF provider.</summary>
    public static bool IsEdgeNetwork(string? network) => network is not null && NetworkRegex().IsMatch(network);

    /// <summary>The address belongs to a CDN / WAF edge network known by its published ranges (Cloudflare).</summary>
    public static bool IsEdgeAddress(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        foreach (var range in CloudflareRanges)
        {
            if (range.BaseAddress.AddressFamily == address.AddressFamily && range.Contains(address))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The name is a CDN / WAF edge host name (CloudFront, Akamai, Fastly, Azure Front Door …).</summary>
    public static bool IsEdgeCname(string? name) => name is not null && CnameRegex().IsMatch(name);
}