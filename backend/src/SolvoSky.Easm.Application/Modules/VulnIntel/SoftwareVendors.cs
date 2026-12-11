namespace SolvoSky.Easm.Application.Modules.VulnIntel;

/// <summary>
/// The company or project that makes each product the Vulnerabilities scanner knows, by the product's shown name
/// (the table's Vendor column). The scanner stores it with each row; rows saved before that get it from here.
/// </summary>
public static class SoftwareVendors
{
    private static readonly Dictionary<string, string> ByProduct = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Nginx"] = "F5 (NGINX)",
        ["Apache HTTP Server"] = "Apache Software Foundation",
        ["Apache Tomcat"] = "Apache Software Foundation",
        ["Jetty"] = "Eclipse Foundation",
        ["IBM HTTP Server"] = "IBM",
        ["Gunicorn"] = "Gunicorn",
        ["Phusion Passenger"] = "Phusion",
        ["OpenSSL"] = "OpenSSL Project",
        ["PHP"] = "PHP Group",
        ["Python"] = "Python Software Foundation",
        ["Ruby"] = "Ruby",
        ["Next.js"] = "Vercel",
        ["WordPress"] = "WordPress",
        ["Elementor"] = "Elementor",
        ["WooCommerce"] = "Automattic",
        ["Drupal"] = "Drupal",
        ["Joomla"] = "Joomla!",
        ["TYPO3"] = "TYPO3",
        ["Ghost"] = "Ghost Foundation",
        ["Jenkins"] = "Jenkins Project",
        ["Kibana"] = "Elastic",
        ["Confluence"] = "Atlassian",
        ["OpenSSH"] = "OpenBSD",
        ["Dropbear SSH"] = "Dropbear SSH",
        ["MySQL"] = "Oracle",
        ["MariaDB"] = "MariaDB Foundation",
        ["ProFTPD"] = "ProFTPD Project",
        ["vsftpd"] = "vsftpd",
        ["Exim"] = "Exim",
        ["FileZilla Server"] = "FileZilla Project",
    };

    /// <summary>The vendor of a product by its shown name ("Nginx" → "F5 (NGINX)"), or null when unknown.</summary>
    public static string? Of(string? product) =>
        product is null ? null : ByProduct.GetValueOrDefault(product.Trim());
}