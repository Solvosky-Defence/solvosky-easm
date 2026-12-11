using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Vulnerabilities;

/// <summary>A server product whose CVEs can be looked up by version.</summary>
/// <param name="Code">Stable short name, part of the finding key.</param>
/// <param name="Name">Shown name; for web software the same name Tech Stack uses.</param>
/// <param name="Cpes">NVD names to ask for ("vendor:product", as written in a CPE name).</param>
/// <param name="SearchPhrase">Exact words of the product's CVE texts, to find CVEs NVD has not analysed; null = too common.</param>
/// <param name="VendorNames">"vendor|product" as the vendor writes them in its CVE entries (lower case).</param>
/// <param name="MinParts">Numbers a version needs to name one release: "PHP 8" or "nginx 1.18" does not.</param>
/// <param name="EolProduct">Name on endoflife.date.</param>
/// <param name="Packaged">Usually installed from the Linux distribution, which fixes it without a new version number.</param>
/// <param name="LongTermReleases">Has long-term and regular releases that NVD lists separately (Jenkins).</param>
internal sealed record SoftwareProduct(
    string Code,
    string Name,
    IReadOnlyList<string> Cpes,
    string? SearchPhrase,
    IReadOnlyList<string> VendorNames,
    int MinParts,
    string? EolProduct,
    bool Packaged,
    bool LongTermReleases = false)
{
    /// <summary>The CPE names without escapes ("joomla:joomla!").</summary>
    public IReadOnlySet<string> CpeNames { get; } = Cpes.Select(c => c.Replace("\\", string.Empty, StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);

    public bool IsVendorName(string? vendor, string? product) =>
        product is not null && VendorNames.Contains($"{vendor?.Trim().ToLowerInvariant()}|{product.Trim().ToLowerInvariant()}");
}

/// <summary>
/// The products the Vulnerabilities scanner knows, and how their versions are read from what other scans stored.
/// JavaScript libraries are not here: they belong to the Library Scanner. Products that never show a usable version
/// (IIS, Caddy, LiteSpeed …) are left out – a finding needs a version.
/// </summary>
internal static partial class SoftwareCatalog
{
    public static readonly IReadOnlyList<SoftwareProduct> All =
    [
        // ── Web servers and languages (response headers) ──
        new("nginx", "Nginx", ["f5:nginx", "f5:nginx_open_source"], "NGINX Open Source", ["f5|nginx open source", "f5|nginx"], 3, "nginx", Packaged: true),
        new("apache", "Apache HTTP Server", ["apache:http_server"], "Apache HTTP Server", ["apache software foundation|apache http server"], 3, "apache-http-server", Packaged: true),
        new("tomcat", "Apache Tomcat", ["apache:tomcat"], "Apache Tomcat", ["apache software foundation|apache tomcat"], 3, "tomcat", Packaged: true),
        new("jetty", "Jetty", ["eclipse:jetty"], "Eclipse Jetty", ["eclipse foundation|eclipse jetty", "eclipse foundation|jetty", "eclipse|jetty"], 3, "jetty", Packaged: true),
        new("ibm-http-server", "IBM HTTP Server", ["ibm:http_server"], "IBM HTTP Server", ["ibm|http server", "ibm|ibm http server"], 3, null, Packaged: false),
        new("gunicorn", "Gunicorn", ["gunicorn:gunicorn"], "Gunicorn", ["benoitc|benoitc/gunicorn", "benoitc|gunicorn", "gunicorn|gunicorn"], 3, null, Packaged: true),
        new("passenger", "Phusion Passenger", ["phusion:passenger"], "Phusion Passenger", ["phusion|passenger", "phusion|phusion passenger"], 3, null, Packaged: true),
        new("openssl", "OpenSSL", ["openssl:openssl"], "OpenSSL", ["openssl|openssl"], 3, "openssl", Packaged: true),
        new("php", "PHP", ["php:php"], "PHP versions", ["php group|php"], 3, "php", Packaged: true),
        new("python", "Python", ["python:python"], "CPython", ["python software foundation|cpython", "python_software_foundation|cpython", "python|cpython"], 3, "python", Packaged: true),
        new("ruby", "Ruby", ["ruby-lang:ruby"], null, ["ruby-lang|ruby", "ruby|ruby"], 3, "ruby", Packaged: true),
        new("nextjs", "Next.js", ["vercel:next.js"], "Next.js", ["vercel|next.js"], 3, "nextjs", Packaged: false),

        // ── Websites and applications (page, headers) ──
        new("wordpress", "WordPress", ["wordpress:wordpress"], "WordPress core", ["wordpress foundation|wordpress", "wordpress|wordpress", "automattic|wordpress"], 2, "wordpress", Packaged: false),
        new("elementor", "Elementor", ["elementor:website_builder"], "Elementor Website Builder", ["elementor|elementor website builder", "elemntor|elementor website builder", "elemntor|elementor website builder – more than just a page builder", "unknown|elementor website builder"], 3, null, Packaged: false),
        new("woocommerce", "WooCommerce", ["woocommerce:woocommerce"], null, ["automattic|woocommerce", "woocommerce|woocommerce"], 3, null, Packaged: false),
        new("drupal", "Drupal", ["drupal:drupal"], "Drupal core", ["drupal|drupal core"], 2, "drupal", Packaged: false),
        new("joomla", "Joomla", ["joomla:joomla\\!"], "Joomla! CMS", ["joomla! project|joomla! cms"], 3, "joomla", Packaged: false),
        new("typo3", "TYPO3", ["typo3:typo3"], "TYPO3 CMS", ["typo3|typo3 cms"], 3, "typo3", Packaged: false),
        new("ghost", "Ghost", ["ghost:ghost"], null, ["tryghost|ghost"], 3, "ghost", Packaged: false),
        new("jenkins", "Jenkins", ["jenkins:jenkins"], "and earlier, LTS", ["jenkins project|jenkins"], 2, "jenkins", Packaged: false, LongTermReleases: true),
        new("kibana", "Kibana", ["elastic:kibana"], "Kibana", ["elastic|kibana"], 3, "kibana", Packaged: false),
        new("confluence", "Confluence", ["atlassian:confluence_data_center", "atlassian:confluence_server"], "Confluence Data Center", ["atlassian|confluence data center", "atlassian|confluence server"], 3, "confluence", Packaged: false),

        // ── Services on open ports (greetings) ──
        new("openssh", "OpenSSH", ["openbsd:openssh"], "OpenSSH", ["openbsd|openssh"], 2, null, Packaged: true),
        new("dropbear", "Dropbear SSH", ["dropbear_ssh_project:dropbear_ssh"], "Dropbear", ["dropbear ssh project|dropbear ssh", "dropbear|dropbear", "dropbear|dropbear ssh"], 2, null, Packaged: true),
        new("mysql", "MySQL", ["oracle:mysql", "oracle:mysql_server"], "MySQL Server", ["oracle corporation|mysql server", "oracle corporation|mysql cluster"], 3, "mysql", Packaged: true),
        new("mariadb", "MariaDB", ["mariadb:mariadb"], "MariaDB", ["mariadb|server", "mariadb|mariadb", "mariadb foundation|mariadb server"], 3, "mariadb", Packaged: true),
        new("proftpd", "ProFTPD", ["proftpd:proftpd"], "ProFTPD", ["proftpd|proftpd", "proftpd project|proftpd"], 3, null, Packaged: true),
        new("vsftpd", "vsftpd", ["vsftpd_project:vsftpd"], "vsftpd", ["vsftpd|vsftpd"], 3, null, Packaged: true),
        new("exim", "Exim", ["exim:exim"], "Exim", ["exim|exim"], 2, null, Packaged: true),
        new("filezilla-server", "FileZilla Server", ["filezilla-project:filezilla_server"], "FileZilla Server", ["filezilla|filezilla server"], 3, null, Packaged: false),
    ];

    private static readonly Dictionary<string, SoftwareProduct> ByCode = All.ToDictionary(p => p.Code, StringComparer.Ordinal);

    /// <summary>Products Tech Stack can show (the others are only read from greetings).</summary>
    private static readonly Dictionary<string, SoftwareProduct> ByName = All.ToDictionary(p => p.Name, StringComparer.Ordinal);

    /// <summary>Named by the package version only (".el8"), so the exact distribution is not known.</summary>
    public const string RedHatBased = "Red Hat based Linux";

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"OpenSSH_(?:for_Windows_)?(?<v>\d+(?:\.\d+)+(?:p\d+)?)", Options)]
    private static partial Regex OpenSsh();

    [GeneratedRegex(@"dropbear_(?<v>\d+(?:\.\d+)+)", Options)]
    private static partial Regex Dropbear();

    [GeneratedRegex(@"(?<v>\d+\.\d+\.\d+)-MariaDB", Options)]
    private static partial Regex MariaDb();

    [GeneratedRegex(@"^MySQL (?<v>\d+\.\d+\.\d+)", Options)]
    private static partial Regex MySql();

    [GeneratedRegex(@"ProFTPD (?<v>\d+\.\d+\.\d+(?:rc\d+|[a-z])?)", Options)]
    private static partial Regex ProFtpd();

    [GeneratedRegex(@"vsFTPd (?<v>\d+\.\d+\.\d+)", Options)]
    private static partial Regex VsFtpd();

    [GeneratedRegex(@"\bExim (?<v>\d+\.\d+(?:\.\d+)?)", Options)]
    private static partial Regex Exim();

    [GeneratedRegex(@"FileZilla Server (?:version )?(?<v>\d+\.\d+\.\d+)", Options)]
    private static partial Regex FileZilla();

    private static readonly (string Code, string Marker, Regex Version)[] Greetings =
    [
        ("openssh", "OpenSSH", OpenSsh()),
        ("dropbear", "dropbear", Dropbear()),
        ("mariadb", "MariaDB", MariaDb()),
        ("mysql", "MySQL", MySql()),
        ("proftpd", "ProFTPD", ProFtpd()),
        ("vsftpd", "vsFTPd", VsFtpd()),
        ("exim", "Exim", Exim()),
        ("filezilla-server", "FileZilla Server", FileZilla()),
    ];

    private static readonly (string Marker, string Name)[] Distributions =
    [
        ("ubuntu", "Ubuntu"), ("debian", "Debian"), ("raspbian", "Raspbian"), ("+deb", "Debian"), ("red hat", "Red Hat"), ("centos", "CentOS"),
        ("almalinux", "AlmaLinux"), ("rocky", "Rocky Linux"), ("oracle linux", "Oracle Linux"), ("fedora", "Fedora"), ("suse", "SUSE"),
        ("amazon linux", "Amazon Linux"), (".el7", RedHatBased), (".el8", RedHatBased), (".el9", RedHatBased), (".el10", RedHatBased), (".amzn", "Amazon Linux"),
    ];

    public static SoftwareProduct? Find(string code) => ByCode.GetValueOrDefault(code);

    /// <summary>The company or project that makes each product, as people know it (the table's Vendor column).</summary>
    private static readonly Dictionary<string, string> Vendors = new(StringComparer.Ordinal)
    {
        ["nginx"] = "F5 (NGINX)",
        ["apache"] = "Apache Software Foundation",
        ["tomcat"] = "Apache Software Foundation",
        ["jetty"] = "Eclipse Foundation",
        ["ibm-http-server"] = "IBM",
        ["gunicorn"] = "Gunicorn",
        ["passenger"] = "Phusion",
        ["openssl"] = "OpenSSL Project",
        ["php"] = "PHP Group",
        ["python"] = "Python Software Foundation",
        ["ruby"] = "Ruby",
        ["nextjs"] = "Vercel",
        ["wordpress"] = "WordPress",
        ["elementor"] = "Elementor",
        ["woocommerce"] = "Automattic",
        ["drupal"] = "Drupal",
        ["joomla"] = "Joomla!",
        ["typo3"] = "TYPO3",
        ["ghost"] = "Ghost Foundation",
        ["jenkins"] = "Jenkins Project",
        ["kibana"] = "Elastic",
        ["confluence"] = "Atlassian",
        ["openssh"] = "OpenBSD",
        ["dropbear"] = "Dropbear SSH",
        ["mysql"] = "Oracle",
        ["mariadb"] = "MariaDB Foundation",
        ["proftpd"] = "ProFTPD Project",
        ["vsftpd"] = "vsftpd",
        ["exim"] = "Exim",
        ["filezilla-server"] = "FileZilla Project",
    };

    /// <summary>The product's vendor; a product added without one falls back to the vendor part of its first CPE name.</summary>
    public static string VendorOf(SoftwareProduct product)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (Vendors.TryGetValue(product.Code, out var vendor))
        {
            return vendor;
        }

        var cpe = product.Cpes.Count > 0 ? product.Cpes[0].Split(':')[0].Replace('_', ' ') : product.Name;
        return cpe.Length == 0 ? product.Name : char.ToUpperInvariant(cpe[0]) + cpe[1..];
    }

    /// <summary>"Nginx 1.18.0" (a Tech Stack card) → product and version; the version is null when it is hidden or too short to be one release.</summary>
    public static (SoftwareProduct Product, string? Version)? FromTechnology(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (ByName.TryGetValue(label, out var hidden))
        {
            return (hidden, null);
        }

        var space = label.LastIndexOf(' ');
        return space > 0 && ByName.TryGetValue(label[..space], out var product) && SoftwareVersion.IsVersion(label[(space + 1)..])
            ? (product, Usable(product, label[(space + 1)..]))
            : null;
    }

    /// <summary>"SSH-2.0-OpenSSH_8.9p1 Ubuntu-3ubuntu0.6" → OpenSSH 8.9p1.</summary>
    public static (SoftwareProduct Product, string? Version)? FromGreeting(string greeting)
    {
        ArgumentNullException.ThrowIfNull(greeting);
        foreach (var (code, marker, pattern) in Greetings)
        {
            if (!greeting.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var product = ByCode[code];
            var match = pattern.Match(greeting);
            return (product, match.Success ? Usable(product, match.Groups["v"].Value) : null);
        }

        return null;
    }

    /// <summary>The Linux distribution the text names, or null.</summary>
    public static string? Distribution(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        foreach (var (marker, name) in Distributions)
        {
            if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
        }

        return null;
    }

    /// <summary>True: the text says Windows; false: it says Unix or Linux; null: it does not say.</summary>
    public static bool? Windows(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (text.Contains("(Win", StringComparison.OrdinalIgnoreCase) || text.Contains("Windows", StringComparison.OrdinalIgnoreCase) || text.Contains("Microsoft-IIS", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Distribution(text) is not null || text.Contains("Unix", StringComparison.OrdinalIgnoreCase) || text.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? false : null;
    }

    private static string? Usable(SoftwareProduct product, string version) => SoftwareVersion.Parts(version) >= product.MinParts ? version.ToLowerInvariant() : null;
}