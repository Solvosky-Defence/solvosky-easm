using System.Text.RegularExpressions;

using SolvoSky.Easm.Infrastructure.Scanning;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;

/// <summary>A link of the page (script, stylesheet, image, frame, anchor or form), made absolute.</summary>
/// <param name="Own">On the page's host or inside the organisation's domain.</param>
internal sealed record PageLink(Uri Url, bool Own);

/// <summary>
/// What a page's links and meta tags reveal, read from the HTML only (nothing is fetched): the page types of the site's
/// own links (.php, .aspx, .jsp …), libraries loaded from public CDNs (package and version from the CDN path),
/// third-party services by the host they load from, and the generator meta tag.
/// </summary>
internal static partial class TechLinks
{
    public const string PublicCdn = "Public CDN";
    public const string SiteGenerator = "Site generator";

    private const int MaxLinks = 600;
    private const int MaxUnknownPackages = 25;
    private const int MaxSnippet = 160;

    /// <summary>Own links ending in these extensions show the server-side technology.</summary>
    private static readonly (string Extension, string Tech)[] PageTypes =
    [
        (".php", "PHP"), (".aspx", "ASP.NET"), (".ashx", "ASP.NET"), (".asmx", "ASP.NET"), (".axd", "ASP.NET"),
        (".jsp", "Java"), (".jspx", "Java"), (".do", "Java"), (".action", "Java"), (".cfm", "ColdFusion"), (".asp", "Classic ASP"),
    ];

    /// <summary>Package names on public CDNs → our technology names (others are listed under their package name).</summary>
    private static readonly Dictionary<string, string> Packages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jquery"] = "jQuery",
        ["jquery-migrate"] = "jQuery Migrate",
        ["jqueryui"] = "jQuery UI",
        ["jquery-ui"] = "jQuery UI",
        ["jquery-ui-dist"] = "jQuery UI",
        ["bootstrap"] = "Bootstrap",
        ["twitter-bootstrap"] = "Bootstrap",
        ["react"] = "React",
        ["react-dom"] = "React",
        ["vue"] = "Vue.js",
        ["angular.js"] = "AngularJS",
        ["angularjs"] = "AngularJS",
        ["@angular/core"] = "Angular",
        ["font-awesome"] = "Font Awesome",
        ["@fortawesome/fontawesome-free"] = "Font Awesome",
        ["moment"] = "Moment.js",
        ["moment.js"] = "Moment.js",
        ["lodash"] = "Lodash",
        ["lodash.js"] = "Lodash",
        ["chart.js"] = "Chart.js",
        ["popper.js"] = "Popper",
        ["@popperjs/core"] = "Popper",
        ["swiper"] = "Swiper",
        ["slick-carousel"] = "Slick",
        ["owl.carousel"] = "Owl Carousel",
        ["owl-carousel"] = "Owl Carousel",
        ["gsap"] = "GSAP",
        ["axios"] = "Axios",
        ["alpinejs"] = "Alpine.js",
        ["htmx.org"] = "htmx",
        ["select2"] = "Select2",
        ["datatables"] = "DataTables",
        ["datatables.net"] = "DataTables",
        ["sweetalert2"] = "SweetAlert2",
        ["sweetalert"] = "SweetAlert",
        ["aos"] = "AOS",
        ["animate.css"] = "Animate.css",
        ["three"] = "Three.js",
        ["three.js"] = "Three.js",
        ["d3"] = "D3",
        ["leaflet"] = "Leaflet",
        ["tailwindcss"] = "Tailwind CSS",
        ["bulma"] = "Bulma",
        ["foundation"] = "Foundation",
        ["foundation-sites"] = "Foundation",
        ["materialize"] = "Materialize CSS",
        ["materialize-css"] = "Materialize CSS",
        ["lightbox2"] = "Lightbox",
        ["fancybox"] = "Fancybox",
        ["@fancyapps/ui"] = "Fancybox",
        ["modernizr"] = "Modernizr",
        ["underscore"] = "Underscore.js",
        ["underscore.js"] = "Underscore.js",
        ["handlebars"] = "Handlebars",
        ["handlebars.js"] = "Handlebars",
        ["socket.io"] = "Socket.IO",
        ["socket.io-client"] = "Socket.IO",
        ["hammer.js"] = "Hammer.js",
        ["isotope-layout"] = "Isotope",
        ["masonry-layout"] = "Masonry",
        ["jquery.lazy"] = "jQuery Lazy",
        ["lazysizes"] = "lazysizes",
        ["toastr.js"] = "toastr",
        ["toastr"] = "toastr",
        ["video.js"] = "Video.js",
        ["plyr"] = "Plyr",
        ["mathjax"] = "MathJax",
        ["prism"] = "Prism",
        ["highlight.js"] = "highlight.js",
        ["clipboard.js"] = "clipboard.js",
        ["clipboard"] = "clipboard.js",
        ["dayjs"] = "Day.js",
        ["flatpickr"] = "flatpickr",
        ["jquery-validate"] = "jQuery Validation",
        ["jquery-validation"] = "jQuery Validation",
        ["js-cookie"] = "JavaScript Cookie",
        ["particles.js"] = "particles.js",
        ["wow"] = "WOW.js",
        ["wowjs"] = "WOW.js",
        ["waypoints"] = "Waypoints",
        ["magnific-popup.js"] = "Magnific Popup",
        ["magnific-popup"] = "Magnific Popup",
        ["slick"] = "Slick",

        // Usual file names of the same libraries when a site hosts them itself
        ["chart"] = "Chart.js",
        ["magnific"] = "Magnific Popup",
        ["jquery.magnific-popup"] = "Magnific Popup",
        ["jquery.stellar"] = "Stellar.js",
        ["stellar"] = "Stellar.js",
        ["jquery.meanmenu"] = "meanMenu",
        ["meanmenu"] = "meanMenu",
        ["form-validator"] = "jQuery Form Validator",
        ["jquery.form-validator"] = "jQuery Form Validator",
        ["jquery.validate"] = "jQuery Validation",
        ["jquery.easing"] = "jQuery Easing",
        ["jquery.counterup"] = "Counter-Up",
        ["jquery.waypoints"] = "Waypoints",
        ["jquery.scrollup"] = "scrollUp",
        ["isotope"] = "Isotope",
        ["imagesloaded"] = "imagesLoaded",
        ["swiper-bundle"] = "Swiper",
        ["owl.carousel2"] = "Owl Carousel",
        ["jquery.fancybox"] = "Fancybox",
        ["popper"] = "Popper",
        ["jquery.dataTables"] = "DataTables",
        ["dataTables.bootstrap"] = "DataTables",
        ["jquery.nicescroll"] = "NiceScroll",
        ["jquery.sticky"] = "Sticky",
        ["jquery.nav"] = "jQuery One Page Nav",
        ["jquery.mixitup"] = "MixItUp",
        ["mixitup"] = "MixItUp",
        ["jquery.cookie"] = "jQuery Cookie",
        ["jquery.lazyload"] = "jQuery Lazy Load",
        ["jquery.matchHeight"] = "jQuery matchHeight",
        ["jquery.slimscroll"] = "SlimScroll",
        ["jquery.blockui"] = "BlockUI",
        ["jquery.inputmask"] = "Inputmask",
        ["inputmask"] = "Inputmask",
        ["vue.global"] = "Vue.js",
        ["angular"] = "AngularJS",
    };

    /// <summary>Third-party services by the host a page loads them from (the host or any name below it).</summary>
    private static readonly (string Domain, string Name, string Category)[] Services =
    [
        // Analytics and tag management
        ("google-analytics.com", "Google Analytics", "Analytics"), ("static.hotjar.com", "Hotjar", "Analytics"),
        ("clarity.ms", "Microsoft Clarity", "Analytics"), ("cdn.segment.com", "Segment", "Analytics"),
        ("cdn.mxpnl.com", "Mixpanel", "Analytics"), ("cdn.amplitude.com", "Amplitude", "Analytics"),
        ("plausible.io", "Plausible", "Analytics"), ("static.cloudflareinsights.com", "Cloudflare Web Analytics", "Analytics"),
        ("cdn.heapanalytics.com", "Heap", "Analytics"), ("edge.fullstory.com", "FullStory", "Analytics"),
        ("cdn.mouseflow.com", "Mouseflow", "Analytics"), ("script.crazyegg.com", "Crazy Egg", "Analytics"),
        ("mc.yandex.ru", "Yandex Metrica", "Analytics"), ("web-sdk.smartlook.com", "Smartlook", "Analytics"),
        ("sc.omtrdc.net", "Adobe Analytics", "Analytics"), ("assets.adobedtm.com", "Adobe Experience Platform Tags", "Tag manager"),
        ("tags.tiqcdn.com", "Tealium", "Tag manager"), ("cdn.optimizely.com", "Optimizely", "A/B testing"),
        ("dev.visualwebsiteoptimizer.com", "VWO", "A/B testing"), ("quantserve.com", "Quantcast", "Analytics"),

        // Advertising and social
        ("connect.facebook.net", "Meta Pixel", "Advertising"), ("snap.licdn.com", "LinkedIn Insight Tag", "Advertising"),
        ("analytics.tiktok.com", "TikTok Pixel", "Advertising"), ("static.ads-twitter.com", "X (Twitter) Ads", "Advertising"),
        ("bat.bing.com", "Microsoft Advertising", "Advertising"), ("googleadservices.com", "Google Ads", "Advertising"),
        ("googlesyndication.com", "Google AdSense", "Advertising"), ("doubleclick.net", "Google Marketing Platform", "Advertising"),
        ("static.criteo.net", "Criteo", "Advertising"), ("cdn.taboola.com", "Taboola", "Advertising"),
        ("widgets.outbrain.com", "Outbrain", "Advertising"), ("amazon-adsystem.com", "Amazon Ads", "Advertising"),
        ("platform.twitter.com", "X (Twitter) widgets", "Social"), ("platform.linkedin.com", "LinkedIn widgets", "Social"),
        ("static.addtoany.com", "AddToAny", "Social"), ("s7.addthis.com", "AddThis", "Social"),
        ("platform-api.sharethis.com", "ShareThis", "Social"), ("disqus.com", "Disqus", "Social"),

        // Marketing automation and e-mail
        ("js.hs-scripts.com", "HubSpot", "Marketing automation"), ("js.hsforms.net", "HubSpot", "Marketing automation"),
        ("js.hs-analytics.net", "HubSpot", "Marketing automation"), ("munchkin.marketo.net", "Marketo", "Marketing automation"),
        ("pi.pardot.com", "Salesforce Pardot", "Marketing automation"), ("chimpstatic.com", "Mailchimp", "Marketing automation"),
        ("list-manage.com", "Mailchimp", "Marketing automation"), ("static.klaviyo.com", "Klaviyo", "Marketing automation"),
        ("cdn.onesignal.com", "OneSignal", "Marketing automation"), ("webengage.com", "WebEngage", "Marketing automation"),
        ("cdn.moengage.com", "MoEngage", "Marketing automation"), ("sibautomation.com", "Brevo", "Marketing automation"),

        // Live chat and support
        ("widget.intercom.io", "Intercom", "Live chat"), ("js.intercomcdn.com", "Intercom", "Live chat"),
        ("embed.tawk.to", "Tawk.to", "Live chat"), ("client.crisp.chat", "Crisp", "Live chat"),
        ("js.driftt.com", "Drift", "Live chat"), ("static.zdassets.com", "Zendesk", "Live chat"),
        ("wchat.freshchat.com", "Freshchat", "Live chat"), ("cdn.livechatinc.com", "LiveChat", "Live chat"),
        ("code.tidio.co", "Tidio", "Live chat"), ("static.olark.com", "Olark", "Live chat"),
        ("salesiq.zoho.com", "Zoho SalesIQ", "Live chat"), ("salesiq.zoho.in", "Zoho SalesIQ", "Live chat"),

        // Payments
        ("js.stripe.com", "Stripe", "Payments"), ("paypalobjects.com", "PayPal", "Payments"), ("paypal.com", "PayPal", "Payments"),
        ("checkout.razorpay.com", "Razorpay", "Payments"), ("sdk.cashfree.com", "Cashfree", "Payments"),
        ("ccavenue.com", "CCAvenue", "Payments"), ("js.braintreegateway.com", "Braintree", "Payments"),
        ("pay.google.com", "Google Pay", "Payments"), ("secure.paytmpayments.com", "Paytm", "Payments"),

        // Monitoring
        ("browser.sentry-cdn.com", "Sentry", "Monitoring"), ("js.sentry-cdn.com", "Sentry", "Monitoring"),
        ("js-agent.newrelic.com", "New Relic", "Monitoring"), ("bam.nr-data.net", "New Relic", "Monitoring"),
        ("datadoghq-browser-agent.com", "Datadog RUM", "Monitoring"), ("cdn.logrocket.io", "LogRocket", "Monitoring"),
        ("rum-static.pingdom.net", "Pingdom", "Monitoring"),

        // Cookie consent
        ("cdn.cookielaw.org", "OneTrust", "Cookie consent"), ("consent.cookiebot.com", "Cookiebot", "Cookie consent"),
        ("cdn.iubenda.com", "iubenda", "Cookie consent"), ("cdn.cookie-script.com", "CookieScript", "Cookie consent"),
        ("app.termly.io", "Termly", "Cookie consent"), ("app.usercentrics.eu", "Usercentrics", "Cookie consent"),

        // Fonts, media, maps, forms and widgets
        ("fonts.googleapis.com", "Google Fonts", "Fonts"), ("fonts.gstatic.com", "Google Fonts", "Fonts"),
        ("use.typekit.net", "Adobe Fonts", "Fonts"), ("kit.fontawesome.com", "Font Awesome", "Fonts"),
        ("use.fontawesome.com", "Font Awesome", "Fonts"), ("youtube.com", "YouTube", "Video"),
        ("youtube-nocookie.com", "YouTube", "Video"), ("player.vimeo.com", "Vimeo", "Video"), ("fast.wistia.com", "Wistia", "Video"),
        ("maps.googleapis.com", "Google Maps", "Maps"), ("api.mapbox.com", "Mapbox", "Maps"),
        ("widget.trustpilot.com", "Trustpilot", "Widgets"), ("assets.calendly.com", "Calendly", "Widgets"),
        ("embed.typeform.com", "Typeform", "Widgets"), ("jotform.com", "Jotform", "Widgets"),
        ("res.cloudinary.com", "Cloudinary", "Media"), ("imgix.net", "imgix", "Media"), ("gravatar.com", "Gravatar", "Media"),

        // Captcha
        ("js.hcaptcha.com", "hCaptcha", "Security"), ("challenges.cloudflare.com", "Cloudflare Turnstile", "Security"),

        // Public CDNs the page loads files from
        ("cdn.jsdelivr.net", "jsDelivr", PublicCdn), ("unpkg.com", "unpkg", PublicCdn), ("cdnjs.cloudflare.com", "cdnjs", PublicCdn),
        ("ajax.googleapis.com", "Google Hosted Libraries", PublicCdn), ("code.jquery.com", "jQuery CDN", PublicCdn),
        ("stackpath.bootstrapcdn.com", "BootstrapCDN", PublicCdn), ("maxcdn.bootstrapcdn.com", "BootstrapCDN", PublicCdn),
    ];

    [GeneratedRegex("""\b(?:src|href|action)\s*=\s*(?:"([^"<>]{1,600})"|'([^'<>]{1,600})')""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 500)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"^/npm/(?<p>(?:@[\w.-]+/)?[\w.-]+)@(?<v>\d[\w.-]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JsDelivrRegex();

    [GeneratedRegex(@"^/(?<p>(?:@[\w.-]+/)?[\w.-]+)@(?<v>\d[\w.-]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnpkgRegex();

    [GeneratedRegex(@"^/ajax/libs/(?<p>[\w.-]+)/(?<v>\d[\w.-]*)/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LibsRegex();

    [GeneratedRegex(@"^/(?:(?<p>jquery(?:-migrate)?)-(?<v>\d[\d.]*?)(?:\.slim)?(?:\.min)?\.js|(?<p>ui)/(?<v>\d[\d.]*)/)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JqueryCdnRegex();

    [GeneratedRegex(@"^/(?<p>bootstrap|font-awesome|twitter-bootstrap)/(?<v>\d[\d.]*)/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BootstrapCdnRegex();

    /// <summary>A file name without its folder: "jquery-3.7.1.min", "owl.carousel.min.js", "bootstrap.bundle.min.css".</summary>
    [GeneratedRegex(@"^(?<n>[a-z][\w.-]*?)(?:[.-]v?(?<v>\d+(?:\.\d+){1,3}))?(?:[.-](?:min|slim|bundle|pkgd|umd|esm|prod|production))*(?:\.(?:js|css|mjs))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FileNameRegex();

    [GeneratedRegex(@"<meta\b[^>]{1,600}>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex MetaTagRegex();

    [GeneratedRegex("""\bname\s*=\s*["']?\s*generator\s*["'\s/>]""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GeneratorNameRegex();

    [GeneratedRegex("""\bcontent\s*=\s*(?:"([^"]{1,200})"|'([^']{1,200})')""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ContentRegex();

    [GeneratedRegex(@"^(?<n>[^\d].*?)\s+v?(?<v>\d+(?:\.\d+){0,3})(?:\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex NameVersionRegex();

    /// <summary>All links of the page, absolute, http(s) only, without duplicates (at most 600).</summary>
    public static IReadOnlyList<PageLink> Extract(PageResult page, string? organisationDomain)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.Url is null || page.Html.Length == 0)
        {
            return [];
        }

        var links = new List<PageLink>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (Match match in LinkRegex().Matches(page.Html))
            {
                if (links.Count >= MaxLinks)
                {
                    break;
                }

                var raw = System.Net.WebUtility.HtmlDecode(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value).Trim();
                if (raw.Length == 0 || raw[0] == '#'
                    || !Uri.TryCreate(page.Url, raw, out var url)
                    || url.Scheme is not ("http" or "https")
                    || !seen.Add(url.AbsoluteUri))
                {
                    continue;
                }

                links.Add(new PageLink(url, IsOwn(url.Host, page.Url.Host, organisationDomain)));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // keep the links read so far
        }

        return links;
    }

    /// <summary>Technologies shown by the links and the generator tag (no implied ones; the detector adds those).</summary>
    public static IReadOnlyList<DetectedTech> Detect(PageResult page, string? organisationDomain)
    {
        ArgumentNullException.ThrowIfNull(page);
        var found = new List<DetectedTech>();
        var links = Extract(page, organisationDomain);

        // 1. Page types of the site's own links.
        foreach (var (extension, tech) in PageTypes)
        {
            var link = links.FirstOrDefault(l => l.Own && l.Url.AbsolutePath.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
            if (link is not null)
            {
                found.Add(Known(tech, null, $"link to a {extension} page", link.Url.AbsolutePath));
            }
        }

        // 2. Libraries from public CDNs, with the version in the CDN path.
        var unknown = 0;
        foreach (var link in links)
        {
            if (CdnPackage(link.Url) is not { } package)
            {
                continue;
            }

            if (Packages.TryGetValue(package.Name, out var name))
            {
                found.Add(Known(name, package.Version, $"public CDN ({link.Url.Host})", link.Url.AbsoluteUri));
            }
            else if (unknown++ < MaxUnknownPackages)
            {
                found.Add(new DetectedTech(package.Name, TechSignatures.JsLibrary, package.Version, $"public CDN ({link.Url.Host})", Clip(link.Url.AbsoluteUri), null));
            }
        }

        // 3. Libraries the site hosts itself, by the script or stylesheet file name (jquery-3.7.1.min, owl.carousel.min.js).
        foreach (var link in links)
        {
            if (FileLibrary(link.Url) is { } library && Packages.TryGetValue(library.Name, out var name))
            {
                found.Add(Known(name, library.Version, "script or stylesheet file name", link.Url.AbsolutePath));
            }
        }

        // 4. Third-party services by the host the page loads them from.
        foreach (var link in links.Where(l => !l.Own))
        {
            var host = link.Url.Host;
            foreach (var (domain, service, category) in Services)
            {
                if (host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(TechSignatures.Find(service) is { } signature
                        ? new DetectedTech(service, signature.Category, null, $"loaded from {host}", Clip(link.Url.AbsoluteUri), signature.EolProduct)
                        : new DetectedTech(service, category, null, $"loaded from {host}", Clip(link.Url.AbsoluteUri), null));
                    break;
                }
            }
        }

        // 5. The generator meta tag(s).
        found.AddRange(Generators(page.Html));
        return found;
    }

    /// <summary>Package name (lower-case) and version from a public CDN address, or null.</summary>
    internal static (string Name, string Version)? CdnPackage(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var path = url.AbsolutePath;
        var match = url.Host.ToLowerInvariant() switch
        {
            "cdn.jsdelivr.net" or "fastly.jsdelivr.net" or "gcore.jsdelivr.net" => JsDelivrRegex().Match(path),
            "unpkg.com" => UnpkgRegex().Match(path),
            "cdnjs.cloudflare.com" or "ajax.googleapis.com" or "ajax.aspnetcdn.com" => LibsRegex().Match(path),
            "code.jquery.com" => JqueryCdnRegex().Match(path),
            "stackpath.bootstrapcdn.com" or "maxcdn.bootstrapcdn.com" or "netdna.bootstrapcdn.com" => BootstrapCdnRegex().Match(path),
            _ => null,
        };
        if (match is not { Success: true })
        {
            return null;
        }

        var name = match.Groups["p"].Value.ToLowerInvariant();
        if (url.Host.Equals("code.jquery.com", StringComparison.OrdinalIgnoreCase) && name == "ui")
        {
            name = "jquery-ui";
        }

        var version = match.Groups["v"].Value.TrimEnd('.', '-');
        return name.Length is > 0 and <= 60 && version.Length is > 0 and <= 20 ? (name, version) : null;
    }

    /// <summary>
    /// Library name (lower case) and version (if any) from the last part of a script or stylesheet address, e.g.
    /// "/js/vendor/jquery-3.7.1.min" → (jquery, 3.7.1), "/js/owl.carousel.min.js" → (owl.carousel, null). Only names in
    /// <see cref="Packages"/> are reported, so a site's own "main.js" is never listed.
    /// </summary>
    internal static (string Name, string? Version)? FileLibrary(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var file = url.Segments.Length > 0 ? Uri.UnescapeDataString(url.Segments[^1]) : string.Empty;
        if (file.Length is 0 or > 120 || file.EndsWith('/'))
        {
            return null;
        }

        // Only script and stylesheet files, or a ".min" file without its extension (jquery-3.7.1.min).
        var isAsset = file.EndsWith(".js", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".mjs", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(".min", StringComparison.OrdinalIgnoreCase);
        if (!isAsset || FileNameRegex().Match(file) is not { Success: true } match)
        {
            return null;
        }

        var version = match.Groups["v"].Success ? match.Groups["v"].Value : null;
        return (match.Groups["n"].Value.ToLowerInvariant(), version);
    }

    /// <summary>Generator meta tags ("WordPress 6.4.2", "Wix.com Website Builder", "Drupal 10 (https://…)").</summary>
    internal static IReadOnlyList<DetectedTech> Generators(string html)
    {
        var found = new List<DetectedTech>();
        if (string.IsNullOrEmpty(html))
        {
            return found;
        }

        try
        {
            foreach (Match tag in MetaTagRegex().Matches(html).Take(100))
            {
                if (!GeneratorNameRegex().IsMatch(tag.Value) || ContentRegex().Match(tag.Value) is not { Success: true } content)
                {
                    continue;
                }

                var text = System.Net.WebUtility.HtmlDecode(content.Groups[1].Success ? content.Groups[1].Value : content.Groups[2].Value);
                text = text.Split(new[] { ';', '|', '(', ',' }, 2)[0].Split(" - ", 2)[0].Trim();
                if (text.StartsWith("Powered by ", StringComparison.OrdinalIgnoreCase))
                {
                    text = text["Powered by ".Length..].Trim();
                }

                string name = text;
                string? version = null;
                if (NameVersionRegex().Match(text) is { Success: true } nameVersion)
                {
                    name = nameVersion.Groups["n"].Value.Trim();
                    version = nameVersion.Groups["v"].Value;
                }

                if (OutboundSafety.CleanText(name, 60) is not { Length: >= 2 } clean)
                {
                    continue;
                }

                var signature = TechSignatures.All.FirstOrDefault(s => s.Rules.Count > 0 && StartsWithName(clean, s.Name));
                var snippet = Clip(tag.Value);
                found.Add(signature is not null
                    ? new DetectedTech(signature.Name, signature.Category, version, "generator meta tag", snippet, signature.EolProduct)
                    : new DetectedTech(clean, SiteGenerator, version, "generator meta tag", snippet, null));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            // keep what was read
        }

        return found;
    }

    private static DetectedTech Known(string name, string? version, string foundIn, string snippet) =>
        TechSignatures.Find(name) is { } signature
            ? new DetectedTech(signature.Name, signature.Category, version, foundIn, Clip(snippet), signature.EolProduct)
            : new DetectedTech(name, TechSignatures.JsLibrary, version, foundIn, Clip(snippet), null);

    /// <summary>"Joomla! 4" starts with "Joomla", "Wix.com Website Builder" with "Wix"; "Ghostwriter" does not start with "Ghost".</summary>
    private static bool StartsWithName(string text, string name) =>
        text.StartsWith(name, StringComparison.OrdinalIgnoreCase)
        && (text.Length == name.Length || !char.IsLetterOrDigit(text[name.Length]));

    private static bool IsOwn(string host, string pageHost, string? organisationDomain) =>
        host.Equals(pageHost, StringComparison.OrdinalIgnoreCase)
        || (organisationDomain is { Length: > 0 }
            && (host.Equals(organisationDomain, StringComparison.OrdinalIgnoreCase)
                || host.EndsWith("." + organisationDomain, StringComparison.OrdinalIgnoreCase)));

    private static string? Clip(string text) => OutboundSafety.CleanText(text, MaxSnippet);
}