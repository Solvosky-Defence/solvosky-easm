using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// CDN / WAF edge detection shared by the modules: an address that belongs to an edge network (by the owner name
/// the location services report) or that a host reaches through an edge CNAME is the provider's server, not the
/// customer's – SurfaceWatch does not port-scan it, InfraSight reports the host as "behind" it.
/// </summary>
internal static partial class EdgeNetworks
{
    [GeneratedRegex("cloudflare|akamai|fastly|incapsula|imperva|sucuri|stackpath|cdn77|edgecast|limelight|cachefly|bunny", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NetworkRegex();

    [GeneratedRegex(@"\.(cloudfront\.net|cdn\.cloudflare\.net|akamaiedge\.net|edgekey\.net|edgesuite\.net|fastly\.net|fastlylb\.net|incapdns\.net|azurefd\.net|azureedge\.net|sucuri\.net)\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CnameRegex();

    /// <summary>The network owner name is a CDN / WAF provider.</summary>
    public static bool IsEdgeNetwork(string? network) => network is not null && NetworkRegex().IsMatch(network);

    /// <summary>The name is a CDN / WAF edge host name (CloudFront, Akamai, Fastly, Azure Front Door …).</summary>
    public static bool IsEdgeCname(string? name) => name is not null && CnameRegex().IsMatch(name);
}