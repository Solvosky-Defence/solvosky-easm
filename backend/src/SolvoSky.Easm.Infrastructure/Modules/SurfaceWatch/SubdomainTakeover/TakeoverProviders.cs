namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.SubdomainTakeover;

/// <summary>How sure the public research is that an unclaimed resource of the provider can be claimed by anyone.</summary>
internal enum TakeoverConfidence
{
    /// <summary>Known to be claimable (can-i-take-over-xyz: "Vulnerable").</summary>
    Vulnerable,

    /// <summary>Claimable in some set-ups only (can-i-take-over-xyz: "Edge case").</summary>
    EdgeCase,
}

/// <summary>
/// A hosting service whose resources can be taken over when a CNAME still points to them after they were deleted.
/// <paramref name="NxDomain"/>: a CNAME target that does not exist (NXDOMAIN) can be registered again by anyone at the
/// provider (Azure, Elastic Beanstalk). <paramref name="Fingerprints"/>: text of the provider's "nothing here" page,
/// served when the name still resolves but no customer resource claims it. Matching is exact, case-sensitive text.
/// </summary>
internal sealed record TakeoverProvider(
    string Name,
    IReadOnlyList<string> CnameSuffixes,
    TakeoverConfidence Confidence,
    bool NxDomain,
    IReadOnlyList<string> Fingerprints)
{
    /// <summary>The CNAME target is a host name of this provider (the suffix itself or a name under it).</summary>
    public bool Matches(string cnameTarget) =>
        CnameSuffixes.Any(suffix => cnameTarget.Equals(suffix, StringComparison.Ordinal) || cnameTarget.EndsWith("." + suffix, StringComparison.Ordinal));

    /// <summary>The page is the provider's "no such resource" page.</summary>
    public bool IsUnclaimedPage(string body) => body.Length > 0 && Fingerprints.Any(f => body.Contains(f, StringComparison.Ordinal));
}

/// <summary>
/// Providers checked by SurfaceWatch › Subdomain Takeover. Source: the public can-i-take-over-xyz research (EdOverflow),
/// only services listed as Vulnerable or Edge case with a stable fingerprint; services that verify domain ownership
/// today (Netlify, Webflow, Zendesk …) are left out, so a match is a real finding.
/// </summary>
internal static class TakeoverProviders
{
    private static TakeoverProvider Page(string name, TakeoverConfidence confidence, string[] suffixes, params string[] fingerprints) =>
        new(name, suffixes, confidence, NxDomain: false, fingerprints);

    public static readonly IReadOnlyList<TakeoverProvider> All =
    [
        // Claimable when the CNAME target does not exist: the name is free to register again at the provider.
        new("Microsoft Azure", [
            "azurewebsites.net", "cloudapp.net", "cloudapp.azure.com", "trafficmanager.net", "blob.core.windows.net",
            "azure-api.net", "azurehdinsight.net", "azureedge.net", "azurecontainer.io", "database.windows.net",
            "azuredatalakestore.net", "search.windows.net", "azurecr.io", "redis.cache.windows.net", "servicebus.windows.net",
            "azurestaticapps.net",
        ], TakeoverConfidence.Vulnerable, NxDomain: true, []),
        new("AWS Elastic Beanstalk", ["elasticbeanstalk.com"], TakeoverConfidence.Vulnerable, NxDomain: true, []),

        // Claimable when the provider answers with its "nothing here" page.
        Page("AWS S3", TakeoverConfidence.Vulnerable, ["s3.amazonaws.com"], "<Code>NoSuchBucket</Code>", "The specified bucket does not exist"),
        Page("GitHub Pages", TakeoverConfidence.Vulnerable, ["github.io"], "There isn't a GitHub Pages site here."),
        Page("Bitbucket", TakeoverConfidence.Vulnerable, ["bitbucket.io"], "Repository not found"),
        Page("Pantheon", TakeoverConfidence.Vulnerable, ["pantheonsite.io"], "The gods are wise, but do not know of the site which you seek."),
        Page("Ghost", TakeoverConfidence.Vulnerable, ["ghost.io"], "Failed to resolve DNS path for this host"),
        Page("Surge.sh", TakeoverConfidence.Vulnerable, ["surge.sh"], "project not found"),
        Page("Read the Docs", TakeoverConfidence.Vulnerable, ["readthedocs.io"], "unknown to Read the Docs"),
        Page("Readme.io", TakeoverConfidence.Vulnerable, ["readme.io"], "Project doesnt exist... yet!"),
        Page("WordPress.com", TakeoverConfidence.Vulnerable, ["wordpress.com"], "Do you want to register"),
        Page("Help Scout", TakeoverConfidence.Vulnerable, ["helpscoutdocs.com"], "No settings were found for this company:"),
        Page("Helpjuice", TakeoverConfidence.Vulnerable, ["helpjuice.com"], "We could not find what you're looking for."),
        Page("Agile CRM", TakeoverConfidence.Vulnerable, ["agilecrm.com"], "Sorry, this page is no longer available."),
        Page("Campaign Monitor", TakeoverConfidence.Vulnerable, ["createsend.com"], "Trying to access your account?"),
        Page("Cargo Collective", TakeoverConfidence.Vulnerable, ["cargocollective.com"], "If you're moving your domain away from Cargo you must make this configuration through your registrar's DNS control panel."),
        Page("JetBrains YouTrack", TakeoverConfidence.Vulnerable, ["myjetbrains.com"], "is not a registered InCloud YouTrack"),
        Page("LaunchRock", TakeoverConfidence.Vulnerable, ["launchrock.com"], "It looks like you may have taken a wrong turn somewhere."),
        Page("Ngrok", TakeoverConfidence.Vulnerable, ["ngrok.io"], "ngrok.io not found", "ERR_NGROK_3200"),
        Page("Pingdom", TakeoverConfidence.Vulnerable, ["stats.pingdom.com"], "Sorry, couldn't find the status page"),
        Page("SmartJobBoard", TakeoverConfidence.Vulnerable, ["smartjobboard.com"], "This job board website is either expired or its domain name is invalid."),
        Page("Strikingly", TakeoverConfidence.Vulnerable, ["s.strikinglydns.com"], "But if you're looking to build your own website"),
        Page("Uberflip", TakeoverConfidence.Vulnerable, ["read.uberflip.com"], "The URL you've accessed does not provide a hub."),
        Page("Worksites", TakeoverConfidence.Vulnerable, ["worksites.net"], "Hello! Sorry, but the website you’re looking for doesn’t exist."),
        Page("Anima", TakeoverConfidence.Vulnerable, ["animaapp.io"], "The page you were looking for does not exist"),

        // Claimable in some set-ups only: reported one level lower.
        Page("Heroku", TakeoverConfidence.EdgeCase, ["herokuapp.com", "herokudns.com", "herokussl.com"], "no-such-app.html", "<title>No such app</title>"),
        Page("Shopify", TakeoverConfidence.EdgeCase, ["myshopify.com"], "Sorry, this shop is currently unavailable."),
        Page("Fastly", TakeoverConfidence.EdgeCase, ["fastly.net"], "Fastly error: unknown domain"),
        Page("Tumblr", TakeoverConfidence.EdgeCase, ["domains.tumblr.com"], "Whatever you were looking for doesn't currently exist at this address."),
        Page("Unbounce", TakeoverConfidence.EdgeCase, ["unbouncepages.com"], "The requested URL was not found on this server."),
        Page("Tilda", TakeoverConfidence.EdgeCase, ["tilda.ws"], "Please renew your subscription"),
    ];

    /// <summary>The provider of the first CNAME target in the chain that belongs to one, or null.</summary>
    public static (TakeoverProvider Provider, string Target)? Find(IReadOnlyList<string> cnameChain)
    {
        ArgumentNullException.ThrowIfNull(cnameChain);
        foreach (var target in cnameChain)
        {
            var name = Normalize(target);
            if (IsS3(name))
            {
                return (All.Single(p => p.Name == "AWS S3"), name);
            }

            foreach (var provider in All)
            {
                if (provider.Matches(name))
                {
                    return (provider, name);
                }
            }
        }

        return null;
    }

    /// <summary>Lower-case name without the trailing dot.</summary>
    public static string Normalize(string name) => name.Trim().TrimEnd('.').ToLowerInvariant();

    /// <summary>
    /// S3 bucket and website endpoints: bucket.s3.amazonaws.com, bucket.s3.eu-west-1.amazonaws.com,
    /// bucket.s3-website-us-east-1.amazonaws.com, bucket.s3-website.eu-west-1.amazonaws.com.
    /// </summary>
    private static bool IsS3(string name) =>
        name.EndsWith(".amazonaws.com", StringComparison.Ordinal)
        && name.Split('.').Any(label => label == "s3" || label.StartsWith("s3-", StringComparison.Ordinal));
}