namespace SolvoSky.Easm.Application.WatchList;

/// <summary>
/// Tabs of the customer Watch List and the identifier types each one shows (codes of catalog.identifier_types).
/// The order is the tab order. A type that is not listed (a new catalogue type) is still counted in the total.
/// </summary>
public static class WatchListGroups
{
    public const string Domains = "domains";
    public const string IpAddresses = "ip-addresses";
    public const string Subdomains = "subdomains";
    public const string AppUrls = "app-urls";
    public const string SocialMedia = "social-media";
    public const string EmailIds = "email-ids";
    public const string Keywords = "keywords";
    public const string Bin = "bin";

    public static readonly IReadOnlyList<(string Key, IReadOnlyList<string> Types)> All =
    [
        (Domains, ["domain"]),
        (IpAddresses, ["ip-address"]),
        (Subdomains, ["subdomain"]),
        (AppUrls, ["android-app-url", "ios-app-url"]),
        (SocialMedia, ["social-media-url"]),
        (EmailIds, ["vip-email"]),
        (Keywords, ["keyword"]),
        (Bin, ["bin-number"]),
    ];

    public static bool IsKnown(string? key) => key is not null && All.Any(g => g.Key == key);

    /// <summary>Type codes of a tab, or an empty list for an unknown key.</summary>
    public static IReadOnlyList<string> TypesOf(string key) =>
        All.FirstOrDefault(g => g.Key == key).Types ?? [];

    /// <summary>Number of identifiers in every tab (all tabs present, zero when empty).</summary>
    public static IReadOnlyDictionary<string, int> Count(IEnumerable<string> typeCodes)
    {
        ArgumentNullException.ThrowIfNull(typeCodes);
        var byType = typeCodes.GroupBy(t => t, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        return All.ToDictionary(g => g.Key, g => g.Types.Sum(t => byType.GetValueOrDefault(t)), StringComparer.Ordinal);
    }
}