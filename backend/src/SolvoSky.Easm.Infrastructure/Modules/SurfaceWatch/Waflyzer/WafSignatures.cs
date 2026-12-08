using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.SurfaceWatch.Waflyzer;

/// <summary>What a product in front of a site is: a web application firewall, or a CDN that may not filter attacks.</summary>
internal enum EdgeKind
{
    Waf,
    Cdn,
}

/// <summary>One product seen in front of a site and the evidence for it (header, cookie name, CNAME, block page …).</summary>
internal sealed record EdgeSighting(string Vendor, EdgeKind Kind, string Evidence);

/// <summary>
/// Signatures of web application firewalls and CDNs, from response headers, cookie NAMES (values are never read),
/// the CNAME chain and block pages. Based on the public wafw00f signatures; only stable, vendor-specific markers are
/// used, so a generic server header never counts as a firewall.
/// </summary>
internal static class WafSignatures
{
    private sealed record HeaderSign(string Header, string? Contains, string Vendor, EdgeKind Kind);

    /// <summary>A cookie name: exact, or a prefix when <paramref name="Prefix"/> is set. Names only, never values.</summary>
    private sealed record CookieSign(string Name, bool Prefix, string Vendor, EdgeKind Kind)
    {
        public bool Matches(string cookie) => Prefix ? cookie.StartsWith(Name, StringComparison.Ordinal) : cookie == Name;
    }

    private sealed record CnameSign(string Suffix, string Vendor, EdgeKind Kind);

    private sealed record PageSign(string Text, string Vendor);

    private static readonly HeaderSign[] Headers =
    [
        new("cf-ray", null, "Cloudflare", EdgeKind.Waf),
        new("server", "cloudflare", "Cloudflare", EdgeKind.Waf),
        new("x-sucuri-id", null, "Sucuri", EdgeKind.Waf),
        new("x-sucuri-cache", null, "Sucuri", EdgeKind.Waf),
        new("server", "sucuri", "Sucuri", EdgeKind.Waf),
        new("x-iinfo", null, "Imperva Incapsula", EdgeKind.Waf),
        new("x-cdn", "incapsula", "Imperva Incapsula", EdgeKind.Waf),
        new("x-cdn", "imperva", "Imperva Incapsula", EdgeKind.Waf),
        new("server", "bigip", "F5 BIG-IP", EdgeKind.Waf),
        new("server", "big-ip", "F5 BIG-IP", EdgeKind.Waf),
        new("x-wa-info", null, "F5 BIG-IP ASM", EdgeKind.Waf),
        new("server", "fortiweb", "Fortinet FortiWeb", EdgeKind.Waf),
        new("server", "barracuda", "Barracuda WAF", EdgeKind.Waf),
        new("server", "mod_security", "ModSecurity", EdgeKind.Waf),
        new("server", "noyb", "ModSecurity", EdgeKind.Waf),
        new("x-datadome", null, "DataDome", EdgeKind.Waf),
        new("x-datadome-cid", null, "DataDome", EdgeKind.Waf),
        new("x-sl-compstate", null, "Radware AppWall", EdgeKind.Waf),
        new("x-wallarm-node", null, "Wallarm", EdgeKind.Waf),
        new("server", "wallarm", "Wallarm", EdgeKind.Waf),
        new("x-sp-url", null, "StackPath", EdgeKind.Waf),
        new("x-sp-waf", null, "StackPath", EdgeKind.Waf),
        new("server", "akamaighost", "Akamai", EdgeKind.Cdn),
        new("akamai-grn", null, "Akamai", EdgeKind.Cdn),
        new("x-akamai-transformed", null, "Akamai", EdgeKind.Cdn),
        new("x-amz-cf-id", null, "Amazon CloudFront", EdgeKind.Cdn),
        new("via", "cloudfront", "Amazon CloudFront", EdgeKind.Cdn),
        new("x-azure-ref", null, "Azure Front Door", EdgeKind.Cdn),
        new("x-fastly-request-id", null, "Fastly", EdgeKind.Cdn),
        new("server", "ecacc", "Edgio", EdgeKind.Cdn),
        new("server", "ecs (", "Edgio", EdgeKind.Cdn),
    ];

    private static readonly CookieSign[] Cookies =
    [
        new("incap_ses_", true, "Imperva Incapsula", EdgeKind.Waf),
        new("visid_incap_", true, "Imperva Incapsula", EdgeKind.Waf),
        new("nlbi_", true, "Imperva Incapsula", EdgeKind.Waf),
        new("BIGipServer", true, "F5 BIG-IP", EdgeKind.Waf),
        new("barra_counter_session", false, "Barracuda WAF", EdgeKind.Waf),
        new("BNI__BARRACUDA_LB_COOKIE", false, "Barracuda WAF", EdgeKind.Waf),
        new("citrix_ns_id", false, "Citrix NetScaler", EdgeKind.Waf),
        new("NSC_", true, "Citrix NetScaler", EdgeKind.Waf),
        new("FORTIWAFSID", true, "Fortinet FortiWeb", EdgeKind.Waf),
        new("rbzid", false, "Reblaze", EdgeKind.Waf),
        new("datadome", false, "DataDome", EdgeKind.Waf),
        new("sucuri_cloudproxy_", true, "Sucuri", EdgeKind.Waf),
        new("__cf_bm", false, "Cloudflare", EdgeKind.Waf),
        new("__cflb", false, "Cloudflare", EdgeKind.Waf),
        new("cf_clearance", false, "Cloudflare", EdgeKind.Waf),
        new("_abck", false, "Akamai Bot Manager", EdgeKind.Waf),
        new("bm_sz", false, "Akamai Bot Manager", EdgeKind.Waf),
        new("ak_bmsc", false, "Akamai Bot Manager", EdgeKind.Waf),
    ];

    private static readonly CnameSign[] Cnames =
    [
        new("incapdns.net", "Imperva Incapsula", EdgeKind.Waf),
        new("impervadns.net", "Imperva Incapsula", EdgeKind.Waf),
        new("sucuri.net", "Sucuri", EdgeKind.Waf),
        new("cdn.cloudflare.net", "Cloudflare", EdgeKind.Waf),
        new("stackpathdns.com", "StackPath", EdgeKind.Waf),
        new("edgekey.net", "Akamai", EdgeKind.Cdn),
        new("akamaiedge.net", "Akamai", EdgeKind.Cdn),
        new("edgesuite.net", "Akamai", EdgeKind.Cdn),
        new("akamai.net", "Akamai", EdgeKind.Cdn),
        new("cloudfront.net", "Amazon CloudFront", EdgeKind.Cdn),
        new("azurefd.net", "Azure Front Door", EdgeKind.Cdn),
        new("t-msedge.net", "Azure Front Door", EdgeKind.Cdn),
        new("fastly.net", "Fastly", EdgeKind.Cdn),
        new("fastlylb.net", "Fastly", EdgeKind.Cdn),
        new("edgecastcdn.net", "Edgio", EdgeKind.Cdn),
    ];

    /// <summary>Text of block pages (exact, case-sensitive): who blocked the test request.</summary>
    private static readonly PageSign[] BlockPages =
    [
        new("Attention Required! | Cloudflare", "Cloudflare"),
        new("cf-error-details", "Cloudflare"),
        new("Cloudflare Ray ID", "Cloudflare"),
        new("Incapsula incident ID", "Imperva Incapsula"),
        new("_Incapsula_Resource", "Imperva Incapsula"),
        new("Sucuri Website Firewall", "Sucuri"),
        new("The requested URL was rejected. Please consult with your administrator.", "F5 BIG-IP ASM"),
        new("Generated by cloudfront (CloudFront)", "AWS WAF"),
        new("Request blocked. We can't connect to the server for this app or website at this time.", "AWS WAF"),
        new("This error was generated by Mod_Security", "ModSecurity"),
        new("Not Acceptable!", "ModSecurity"),
        new("Generated by Wordfence", "Wordfence"),
        new("A potentially unsafe operation has been detected in your request to this site", "Wordfence"),
        new("You have been blocked by Barracuda", "Barracuda WAF"),
        new("barra_counter_session", "Barracuda WAF"),
        new("FortiWeb", "Fortinet FortiWeb"),
        new(".fgd_icon", "Fortinet FortiGate"),
        new("NS Transaction ID", "Citrix NetScaler"),
        new("Azure Front Door", "Azure WAF"),
        new("The request is blocked.", "Azure WAF"),
        new("Access Denied - Sucuri", "Sucuri"),
        new("Reference #", "Akamai"),
        new("Powered by Wallarm", "Wallarm"),
        new("Unauthorized Activity Has Been Detected", "Radware AppWall"),
    ];

    /// <summary>Products seen in the headers and cookie names of a response.</summary>
    public static IReadOnlyList<EdgeSighting> FromResponse(PageResult page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var found = new List<EdgeSighting>();
        foreach (var sign in Headers)
        {
            if (page.Headers.TryGetValue(sign.Header, out var value)
                && (sign.Contains is null || value.Contains(sign.Contains, StringComparison.OrdinalIgnoreCase)))
            {
                found.Add(new EdgeSighting(sign.Vendor, sign.Kind, sign.Contains is null ? $"{sign.Header} header" : $"{sign.Header}: {value}"));
            }
        }

        foreach (var cookie in page.CookieNames)
        {
            foreach (var sign in Cookies)
            {
                if (sign.Matches(cookie))
                {
                    found.Add(new EdgeSighting(sign.Vendor, sign.Kind, $"cookie {cookie}"));
                }
            }

            if (IsF5AsmCookie(cookie))
            {
                found.Add(new EdgeSighting("F5 BIG-IP ASM", EdgeKind.Waf, $"cookie {cookie}"));
            }
        }

        return found;
    }

    /// <summary>Products seen in the CNAME chain (Imperva, Akamai, CloudFront …).</summary>
    public static IReadOnlyList<EdgeSighting> FromCnames(IReadOnlyList<string> cnameChain)
    {
        ArgumentNullException.ThrowIfNull(cnameChain);
        var found = new List<EdgeSighting>();
        foreach (var raw in cnameChain)
        {
            var name = raw.Trim().TrimEnd('.').ToLowerInvariant();
            foreach (var sign in Cnames)
            {
                if (name == sign.Suffix || name.EndsWith("." + sign.Suffix, StringComparison.Ordinal))
                {
                    found.Add(new EdgeSighting(sign.Vendor, sign.Kind, $"CNAME {name}"));
                }
            }
        }

        return found;
    }

    /// <summary>The vendor named by a block page, or null.</summary>
    public static string? BlockPageVendor(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Length == 0 ? null : BlockPages.FirstOrDefault(sign => body.Contains(sign.Text, StringComparison.Ordinal))?.Vendor;
    }

    /// <summary>F5 BIG-IP ASM session cookie: "TS" and at least six hex digits (TS01a2b3c4).</summary>
    internal static bool IsF5AsmCookie(string cookie) =>
        cookie.Length >= 8 && cookie.StartsWith("TS", StringComparison.Ordinal) && cookie[2..].All(Uri.IsHexDigit);
}