using SolvoSky.Easm.Infrastructure.Scanning;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;

/// <summary>
/// What a domain's public DNS records reveal (read with the two-resolver lookups, nothing else is contacted): the email
/// provider (MX), services allowed to send its email (SPF includes), its DNS host (NS) and services it has verified
/// ownership with (TXT). Listed on the domain's own row in Tech Stack.
/// </summary>
internal static class TechDns
{
    private const int MaxSnippet = 160;

    private static readonly (string Suffix, string Name)[] MailProviders =
    [
        ("aspmx.l.google.com", "Google Workspace"), ("googlemail.com", "Google Workspace"), ("google.com", "Google Workspace"),
        ("mail.protection.outlook.com", "Microsoft 365"), ("zoho.com", "Zoho Mail"), ("zoho.in", "Zoho Mail"), ("zoho.eu", "Zoho Mail"),
        ("pphosted.com", "Proofpoint"), ("ppe-hosted.com", "Proofpoint Essentials"), ("mimecast.com", "Mimecast"),
        ("barracudanetworks.com", "Barracuda Email Protection"), ("messagelabs.com", "Broadcom Email Security"),
        ("secureserver.net", "GoDaddy Email"), ("titan.email", "Titan Email"), ("hostinger.com", "Hostinger Email"),
        ("yandex.net", "Yandex Mail"), ("protonmail.ch", "Proton Mail"), ("icloud.com", "iCloud Mail"),
        ("emailsrvr.com", "Rackspace Email"), ("messagingengine.com", "Fastmail"), ("rediffmailpro.com", "Rediffmail Pro"),
        ("mailgun.org", "Mailgun"), ("amazonaws.com", "Amazon SES"), ("sophos.com", "Sophos Email"),
        ("trendmicro.com", "Trend Micro Email Security"), ("iphmx.com", "Cisco Secure Email"),
    ];

    private static readonly (string Include, string Name)[] Senders =
    [
        ("_spf.google.com", "Google Workspace"), ("spf.protection.outlook.com", "Microsoft 365"), ("sendgrid.net", "SendGrid"),
        ("mailgun.org", "Mailgun"), ("amazonses.com", "Amazon SES"), ("servers.mcsv.net", "Mailchimp"),
        ("mandrillapp.com", "Mailchimp Transactional"), ("spf.brevo.com", "Brevo"), ("sendinblue.com", "Brevo"),
        ("zoho.com", "Zoho Mail"), ("zoho.in", "Zoho Mail"), ("zohomail.com", "Zoho Mail"), ("_spf.salesforce.com", "Salesforce"),
        ("mail.zendesk.com", "Zendesk"), ("freshdesk.com", "Freshdesk"), ("hubspotemail.net", "HubSpot"),
        ("sparkpostmail.com", "SparkPost"), ("spf.mtasv.net", "Postmark"), ("mailjet.com", "Mailjet"),
        ("pphosted.com", "Proofpoint"), ("mimecast.com", "Mimecast"), ("secureserver.net", "GoDaddy Email"),
        ("netcorecloud.net", "Netcore Cloud"), ("pepipost.net", "Netcore Cloud"), ("elasticemail.com", "Elastic Email"),
    ];

    private static readonly (string Prefix, string Name)[] Verifications =
    [
        ("google-site-verification=", "Google Search Console"), ("ms=", "Microsoft 365"),
        ("facebook-domain-verification=", "Meta Business"), ("atlassian-domain-verification=", "Atlassian"),
        ("docusign=", "DocuSign"), ("apple-domain-verification=", "Apple"), ("adobe-idp-site-verification=", "Adobe"),
        ("zoom_verify_", "Zoom"), ("stripe-verification=", "Stripe"), ("slack-domain-verification=", "Slack"),
        ("yandex-verification:", "Yandex Webmaster"), ("globalsign-domain-verification=", "GlobalSign"),
        ("dropbox-domain-verification=", "Dropbox"), ("webexdomainverification", "Webex"), ("zoho-verification=", "Zoho"),
        ("hubspot-developer-verification=", "HubSpot"), ("miro-verification=", "Miro"), ("canva-site-verification=", "Canva"),
        ("openai-domain-verification=", "OpenAI"), ("onetrust-domain-verification=", "OneTrust"), ("cisco-ci-domain-verification=", "Cisco"),
    ];

    private static readonly (string Suffix, string Name)[] DnsHosts =
    [
        ("ns.cloudflare.com", "Cloudflare DNS"), ("awsdns", "Amazon Route 53"), ("azure-dns", "Azure DNS"),
        ("googledomains.com", "Google Cloud DNS"), ("domaincontrol.com", "GoDaddy DNS"), ("dns-parking.com", "Hostinger DNS"),
        ("registrar-servers.com", "Namecheap DNS"), ("nsone.net", "NS1"), ("dynect.net", "Oracle Dyn"), ("ultradns", "UltraDNS"),
        ("akam.net", "Akamai Edge DNS"), ("wixdns.net", "Wix DNS"), ("digitalocean.com", "DigitalOcean DNS"),
        ("linode.com", "Linode DNS"), ("bluehost.com", "Bluehost DNS"), ("hostgator.com", "HostGator DNS"),
        ("cloudns.net", "ClouDNS"), ("dnsmadeeasy.com", "DNS Made Easy"), ("vercel-dns.com", "Vercel DNS"),
        ("hostingraja.in", "HostingRaja DNS"), ("bigrock.in", "BigRock DNS"), ("netlify.com", "Netlify DNS"),
    ];

    public static IReadOnlyList<DetectedTech> Detect(IReadOnlyList<string> mxHosts, IReadOnlyList<string> txtRecords, IReadOnlyList<string> nsHosts)
    {
        ArgumentNullException.ThrowIfNull(mxHosts);
        ArgumentNullException.ThrowIfNull(txtRecords);
        ArgumentNullException.ThrowIfNull(nsHosts);
        var found = new Dictionary<string, DetectedTech>(StringComparer.Ordinal);

        foreach (var host in mxHosts.Select(Name))
        {
            if (Match(MailProviders, host) is { } provider)
            {
                found.TryAdd(provider, new DetectedTech(provider, TechSignatures.Email, null, "DNS MX record", Clip($"MX {host}"), null));
            }
        }

        foreach (var record in txtRecords.Select(r => r.Trim()))
        {
            if (record.StartsWith("v=spf1", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var include in record.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(t => t.StartsWith("include:", StringComparison.OrdinalIgnoreCase) || t.StartsWith("redirect=", StringComparison.OrdinalIgnoreCase))
                    .Select(t => Name(t[(t.IndexOfAny(new[] { ':', '=' }) + 1)..])))
                {
                    if (Match(Senders, include) is { } sender)
                    {
                        found.TryAdd(sender, new DetectedTech(sender, TechSignatures.EmailDelivery, null, "DNS SPF record", Clip(record), null));
                    }
                }

                continue;
            }

            foreach (var (prefix, service) in Verifications)
            {
                if (record.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    // Only the service name is kept: verification tokens are not stored.
                    found.TryAdd(service, new DetectedTech(service, TechSignatures.Verified, null, "DNS TXT record", $"{prefix.TrimEnd('=', ':', '_')} …", null));
                    break;
                }
            }
        }

        foreach (var host in nsHosts.Select(Name))
        {
            if (Match(DnsHosts, host, contains: true) is { } dnsHost)
            {
                found.TryAdd(dnsHost, new DetectedTech(dnsHost, TechSignatures.Dns, null, "DNS NS record", Clip($"NS {host}"), null));
            }
        }

        return found.Values.ToList();
    }

    /// <summary>The host name of a record ("10 aspmx.l.google.com." → "aspmx.l.google.com"), lower case.</summary>
    private static string Name(string data) =>
        (data.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty).TrimEnd('.').ToLowerInvariant();

    private static string? Match((string Key, string Name)[] table, string host, bool contains = false)
    {
        foreach (var (key, name) in table)
        {
            if (host.Equals(key, StringComparison.Ordinal)
                || host.EndsWith("." + key, StringComparison.Ordinal)
                || (contains && host.Contains(key, StringComparison.Ordinal)))
            {
                return name;
            }
        }

        return null;
    }

    private static string? Clip(string text) => OutboundSafety.CleanText(text, MaxSnippet);
}