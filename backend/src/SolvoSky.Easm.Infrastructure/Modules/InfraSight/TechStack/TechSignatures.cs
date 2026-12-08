using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Infrastructure.Modules.InfraSight.TechStack;

/// <summary>Where a signature looks: a response header, a cookie name, the HTML, or the host's CNAME chain.</summary>
internal enum SignalSource
{
    Header,
    Cookie,
    Html,
    Cname,
}

/// <summary>
/// One detection rule. Patterns run with <see cref="RegexOptions.NonBacktracking"/> (linear time on hostile pages);
/// a named group <c>v</c> captures the version where the page reveals it.
/// </summary>
internal sealed record SignalRule(SignalSource Source, Regex Pattern, string? Header = null);

/// <param name="EolProduct">Product name on endoflife.date, for the end-of-life check (null = not tracked there).</param>
/// <param name="Implies">Technologies that must be present when this one is (WordPress → PHP).</param>
internal sealed record TechSignature(string Name, string Category, string? EolProduct, IReadOnlyList<SignalRule> Rules, IReadOnlyList<string>? Implies = null);

/// <summary>
/// Our own signature set (common web servers, languages, frameworks, CMS, JavaScript libraries, CDN/WAF and
/// hosting). Written for this product – not copied from a third-party dataset. Order inside a category is the
/// display order.
/// </summary>
internal static class TechSignatures
{
    public const string WebServer = "Web server";
    public const string Language = "Programming language";
    public const string Framework = "Framework";
    public const string Cms = "CMS";
    public const string Ecommerce = "E-commerce";
    public const string JsFramework = "JavaScript framework";
    public const string JsLibrary = "JavaScript library";
    public const string Cdn = "CDN";
    public const string Waf = "WAF";
    public const string Hosting = "Hosting";
    public const string Analytics = "Analytics";
    public const string Security = "Security";
    public const string Application = "Web application";
    public const string LoadBalancer = "Load balancer";
    public const string Cache = "Cache";
    public const string Email = "Email provider";
    public const string EmailDelivery = "Email delivery";
    public const string Dns = "DNS provider";
    public const string Verified = "Verified service";

    /// <summary>Category that best describes a host, most specific first (Template "Category" column).</summary>
    public static readonly string[] CategoryPriority =
        [Cms, Ecommerce, Application, Framework, Language, JsFramework, WebServer, LoadBalancer, Waf, Cdn, Hosting, Cache, JsLibrary,
         TechLinks.SiteGenerator, Analytics, Security, Email, EmailDelivery, Dns, Verified];

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

    private const string Ver = @"(?<v>\d+(?:\.\d+){0,3}[a-z]?)";

    private static SignalRule Header(string name, string pattern) => new(SignalSource.Header, new Regex(pattern, Options), name);

    private static SignalRule Cookie(string pattern) => new(SignalSource.Cookie, new Regex(pattern, Options));

    private static SignalRule Html(string pattern) => new(SignalSource.Html, new Regex(pattern, Options));

    private static SignalRule Cname(string suffixPattern) => new(SignalSource.Cname, new Regex(suffixPattern, Options));

    public static readonly IReadOnlyList<TechSignature> All =
    [
        // ── Web servers ──
        new("Nginx", WebServer, "nginx", [Header("server", $"^nginx(?:/{Ver})?")]),
        new("OpenResty", WebServer, null, [Header("server", $"^openresty(?:/{Ver})?")]),
        new("Apache HTTP Server", WebServer, "apache-http-server", [Header("server", $"^Apache(?:/{Ver})?")]),
        new("Microsoft IIS", WebServer, null, [Header("server", $"^Microsoft-IIS(?:/{Ver})?")]),
        new("LiteSpeed", WebServer, null, [Header("server", "^LiteSpeed"), Header("x-litespeed-cache", "."), Header("x-turbo-charged-by", "LiteSpeed")]),
        new("Caddy", WebServer, "caddy", [Header("server", "^Caddy")]),
        new("Envoy", WebServer, "envoy", [Header("server", "^envoy")]),
        new("Apache Tomcat", WebServer, "tomcat", [Html($"Apache Tomcat/{Ver}"), Header("server", $"Tomcat(?:/{Ver})?"), Header("server", "^Apache-Coyote")], ["Java"]),
        new("JBoss / WildFly", WebServer, null, [Header("x-powered-by", "JBoss|WildFly|Undertow"), Header("server", "JBoss|WildFly|Undertow")], ["Java"]),
        new("Oracle WebLogic", WebServer, null, [Header("x-oracle-dms-ecid", "."), Header("x-oracle-dms-rid", ".")], ["Java"]),
        new("IBM HTTP Server", WebServer, null, [Header("server", $"^IBM_HTTP_Server(?:/{Ver})?")]),
        new("Oracle HTTP Server", WebServer, null, [Header("server", "^Oracle-HTTP-Server|^Oracle-Application-Server")]),
        new("Jetty", WebServer, null, [Header("server", $@"^Jetty\({Ver}")], ["Java"]),
        new("Gunicorn", WebServer, null, [Header("server", $"^gunicorn(?:/{Ver})?")], ["Python"]),
        new("Kestrel", WebServer, null, [Header("server", "^Kestrel")]),
        new("Phusion Passenger", WebServer, null, [Header("server", $"Phusion Passenger(?: {Ver})?"), Header("x-powered-by", $"Phusion Passenger(?: {Ver})?")]),
        new("Varnish", Cache, "varnish", [Header("via", "varnish"), Header("x-varnish", ".")]),
        new("Plesk", Hosting, null, [Header("x-powered-by", "PleskLin|PleskWin")]),
        new("OpenSSL", Security, "openssl", [Header("server", $"OpenSSL/{Ver}")]),

        // ── Languages ──
        new("PHP", Language, "php", [Header("x-powered-by", $"PHP(?:/{Ver})?"), Header("server", $"PHP/{Ver}"), Cookie("^PHPSESSID$")]),
        new("Python", Language, "python", [Header("server", $"Python/{Ver}")]),
        new("Java", Language, null, [Cookie("^JSESSIONID$"), Header("x-powered-by", "Servlet|JSP")]),
        new("Node.js", Language, "nodejs", [Header("x-powered-by", "^Node")]),
        new("Classic ASP", Language, null, [Cookie("^ASPSESSIONID")], ["Microsoft IIS"]),

        // ── Frameworks ──
        new("ASP.NET", Framework, null, [Header("x-aspnet-version", Ver), Header("x-powered-by", @"ASP\.NET"), Cookie(@"^ASP\.NET_SessionId$|^\.ASPXAUTH$|^\.ASPXANONYMOUS$"), Html("__VIEWSTATE|__EVENTVALIDATION|WebResource\\.axd|ScriptResource\\.axd")]),
        new("ASP.NET Core", Framework, "dotnet", [Cookie(@"^\.AspNetCore\."), Html("_framework/blazor")]),
        new("Blazor", JsFramework, null, [Html(@"_framework/blazor\.(?:web|server|webassembly)\.js")], ["ASP.NET Core"]),
        new("ASP.NET MVC", Framework, null, [Header("x-aspnetmvc-version", Ver)]),
        new("Express", Framework, "express", [Header("x-powered-by", "^Express")], ["Node.js"]),
        new("Next.js", JsFramework, "nextjs", [Header("x-powered-by", $@"Next\.js(?: {Ver})?"), Html("/_next/static/|__NEXT_DATA__"), Header("x-nextjs-cache", ".")], ["React"]),
        new("Gatsby", JsFramework, null, [Html($@"content=""Gatsby {Ver}"), Html("___gatsby")], ["React"]),
        new("SvelteKit", JsFramework, null, [Html("__sveltekit|/_app/immutable/")]),
        new("Astro", JsFramework, null, [Html($@"content=""Astro v?{Ver}"), Html("astro-island")]),
        new("Remix", JsFramework, null, [Html("__remixContext")], ["React"]),
        new("Ember.js", JsFramework, null, [Html("ember-application|data-ember-")]),
        new("Nuxt", JsFramework, "nuxt", [Html("/_nuxt/"), Header("x-powered-by", "Nuxt")], ["Vue.js"]),
        new("Laravel", Framework, "laravel", [Cookie("^laravel_session$")], ["PHP"]),
        new("Yii", Framework, null, [Cookie("^YII_CSRF_TOKEN$|^_csrf-frontend$")], ["PHP"]),
        new("Symfony", Framework, "symfony", [Header("x-debug-token", "."), Cookie("^sf_redirect$")], ["PHP"]),
        new("CodeIgniter", Framework, null, [Cookie("^ci_session$")], ["PHP"]),
        new("CakePHP", Framework, "cakephp", [Cookie("^CAKEPHP$")], ["PHP"]),
        new("Django", Framework, "django", [Html("csrfmiddlewaretoken"), Cookie("^django_language$")], ["Python"]),
        new("Ruby on Rails", Framework, "rails", [Html(@"name=""csrf-param"" content=""authenticity_token"""), Header("x-powered-by", "Rails")], ["Ruby"]),
        new("Ruby", Language, "ruby", [Header("server", $"Ruby/{Ver}")]),
        new("Spring", Framework, "spring-framework", [Html("Whitelabel Error Page")], ["Java"]),
        new("ColdFusion", Framework, "coldfusion", [Cookie("^CFID$|^CFTOKEN$")]),

        // ── CMS / applications ──
        new("WordPress", Cms, "wordpress", [Html($@"<meta name=""generator"" content=""WordPress {Ver}"), Html("/wp-content/|/wp-includes/|/wp-json/"), Header("x-redirect-by", "WordPress"), Header("link", "api\\.w\\.org"), Header("x-pingback", "xmlrpc\\.php")], ["PHP", "MySQL"]),
        new("Elementor", Cms, null, [Html($@"content=""Elementor {Ver}"), Html("elementor-kit-|/plugins/elementor/")], ["WordPress"]),
        new("Drupal", Cms, "drupal", [Header("x-generator", $"Drupal {Ver}"), Html($@"content=""Drupal {Ver}"), Html(@"Drupal\.settings|/sites/default/files/"), Header("x-drupal-cache", ".")], ["PHP"]),
        new("Joomla", Cms, "joomla", [Html($@"content=""Joomla!? ?{Ver}?"), Html("/media/jui/|/media/system/js/")], ["PHP"]),
        new("TYPO3", Cms, "typo3", [Html($@"content=""TYPO3 (?:CMS )?{Ver}?"), Html("/typo3conf/|/typo3temp/")], ["PHP"]),
        new("Umbraco", Cms, "umbraco", [Html("/umbraco/")], ["ASP.NET"]),
        new("Ghost", Cms, null, [Html($@"content=""Ghost {Ver}")]),
        new("Sitecore", Cms, null, [Cookie("^SC_ANALYTICS_GLOBAL_COOKIE$")]),
        new("Adobe Experience Manager", Cms, null, [Html("/etc.clientlibs/|/etc/designs/")]),
        new("Wix", Cms, null, [Header("x-wix-request-id", "."), Html("static.wixstatic.com")]),
        new("HubSpot CMS", Cms, null, [Header("x-hs-hub-id", "."), Html("hs-sites\\.com|/hubfs/")]),
        new("Blogger", Cms, null, [Html("blogger\\.com/static|www\\.blogger\\.com/feeds")]),
        new("Squarespace", Cms, null, [Html("static1.squarespace.com")]),
        new("Webflow", Cms, null, [Html("assets.website-files.com|data-wf-site")]),
        new("Moodle", Application, "moodle", [Cookie("^MoodleSession")], ["PHP"]),
        new("phpMyAdmin", Application, "phpmyadmin", [Html("<title>phpMyAdmin")], ["PHP"]),
        new("Roundcube", Application, "roundcube", [Html("rcmloginuser|roundcube_sessid"), Cookie("^roundcube_sessid$")], ["PHP"]),
        new("GitLab", Application, "gitlab", [Html(@"content=""GitLab""")]),
        new("Jenkins", Application, "jenkins", [Header("x-jenkins", Ver)], ["Java"]),
        new("Grafana", Application, "grafana", [Html("grafanaBootData")]),
        new("Kibana", Application, "kibana", [Header("kbn-version", Ver), Header("kbn-name", ".")]),
        new("Confluence", Application, "confluence", [Header("x-confluence-request-time", "."), Html($@"ajs-version-number"" content=""{Ver}")], ["Java"]),
        new("Microsoft SharePoint", Application, null, [Header("microsoftsharepointteamservices", Ver)], ["ASP.NET"]),
        new("Outlook Web App", Application, null, [Html("/owa/auth/")], ["Microsoft IIS"]),

        // ── E-commerce ──
        new("Magento", Ecommerce, "magento", [Html(@"Mage\.Cookies|/static/version\d+/frontend/")], ["PHP"]),
        new("Shopify", Ecommerce, null, [Header("x-shopify-stage", "."), Header("x-shopid", "."), Cookie("^_shopify_"), Html(@"cdn\.shopify\.com")]),
        new("WooCommerce", Ecommerce, null, [Html($@"content=""WooCommerce {Ver}"), Html("woocommerce")], ["WordPress"]),
        new("PrestaShop", Ecommerce, null, [Cookie("^PrestaShop-"), Html(@"var prestashop\s*=")], ["PHP"]),
        new("OpenCart", Ecommerce, null, [Cookie("^OCSESSID$"), Html(@"index\.php\?route=")], ["PHP"]),
        new("BigCommerce", Ecommerce, null, [Html(@"cdn\d*\.bigcommerce\.com")]),

        // ── JavaScript ──
        new("React", JsFramework, "react", [Html($@"react-dom(?:@|[.-]){Ver}"), Html("data-reactroot|react-dom")]),
        new("Vue.js", JsFramework, "vue", [Html($@"vue(?:@|[.-]){Ver}(?:/dist)?[^""']{{0,40}}\.js"), Html(@"data-v-[0-9a-f]{8}|data-v-app")]),
        new("Angular", JsFramework, "angular", [Html($@"ng-version=""{Ver}"), Html("_nghost-|_ngcontent-")]),
        new("AngularJS", JsFramework, "angularjs", [Html($@"angular(?:js)?[/.-]{Ver}[^""']{{0,20}}\.js"), Html(@"\sng-app[=\s>]")]),
        new("jQuery", JsLibrary, "jquery", [Html($@"jquery[.-]{Ver}(?:\.min|\.slim)*\.js"), Html($@"jquery(?:\.min)?\.js\?ver={Ver}"), Html(@"/jquery(?:\.min)?\.js")]),
        new("jQuery Migrate", JsLibrary, null, [Html($@"jquery-migrate(?:[.-]{Ver})?(?:\.min)?\.js")]),
        new("jQuery UI", JsLibrary, "jquery-ui", [Html($@"jquery-ui[.-]{Ver}"), Html(@"jquery-ui(?:\.min)?\.js")]),
        new("Bootstrap", JsLibrary, "bootstrap", [Html($@"bootstrap[@/.-]{Ver}"), Html(@"bootstrap(?:\.bundle)?(?:\.min)?\.(?:js|css)")]),
        new("Moment.js", JsLibrary, null, [Html($@"moment(?:[@.-]{Ver})?(?:\.min)?\.js")]),
        new("Lodash", JsLibrary, null, [Html($@"lodash(?:[@.-]{Ver})?(?:\.min)?\.js")]),
        new("Chart.js", JsLibrary, null, [Html(@"chart(?:\.umd)?(?:\.min)?\.js")]),
        new("Font Awesome", JsLibrary, null, [Html(@"font-awesome|fontawesome")]),
        new("Tailwind CSS", JsLibrary, null, [Html(@"cdn\.tailwindcss\.com|/tailwind(?:\.min)?\.css")]),

        // ── CDN / WAF / hosting ──
        new("Cloudflare", Cdn, null, [Header("server", "^cloudflare"), Header("cf-ray", "."), Cname(@"\.cdn\.cloudflare\.net$"), Cookie("^__cf_bm$|^cf_clearance$|^__cflb$")]),
        new("Amazon CloudFront", Cdn, null, [Header("x-amz-cf-id", "."), Header("via", "CloudFront"), Cname(@"\.cloudfront\.net$")]),
        new("Akamai", Cdn, null, [Header("server", "^AkamaiGHost|^AkamaiNetStorage"), Header("x-akamai-transformed", "."), Cname(@"\.(?:akamaiedge|edgekey|edgesuite|akamaized)\.net$"), Cookie("^ak_bmsc$|^bm_sz$|^_abck$")]),
        new("Fastly", Cdn, null, [Header("x-fastly-request-id", "."), Cname(@"\.fastly\.net$|\.fastlylb\.net$")]),
        new("Azure Front Door", Cdn, null, [Header("x-azure-ref", "."), Cname(@"\.azurefd\.net$|\.azureedge\.net$")]),
        new("Imperva Incapsula", Waf, null, [Header("x-iinfo", "."), Header("x-cdn", "Incapsula|Imperva"), Cname(@"\.incapdns\.net$"), Cookie("^incap_ses_|^visid_incap_|^nlbi_")]),
        new("F5 BIG-IP", LoadBalancer, null, [Cookie("^BIGipServer"), Header("server", "BigIP|BIG-IP"), Cookie("^TS01[0-9a-f]{6}")]),
        new("Citrix NetScaler", LoadBalancer, null, [Cookie("^NSC_|^citrix_ns_id"), Header("via", "NS-CACHE")]),
        new("AWS Elastic Load Balancing", LoadBalancer, null, [Cookie("^AWSALB|^AWSELB"), Header("server", "^awselb")]),
        new("Azure App Service", Hosting, null, [Cookie("^ARRAffinity")]),
        new("FortiWeb", Waf, null, [Cookie("^FORTIWAFSID")]),
        new("Sucuri", Waf, null, [Header("x-sucuri-id", "."), Header("server", "^Sucuri")]),
        new("Vercel", Hosting, null, [Header("x-vercel-id", "."), Header("server", "^Vercel")]),
        new("Netlify", Hosting, null, [Header("x-nf-request-id", "."), Header("server", "^Netlify")]),
        new("GitHub Pages", Hosting, null, [Header("server", @"^GitHub\.com"), Cname(@"\.github\.io$"), Header("x-github-request-id", ".")]),
        new("Amazon S3", Hosting, null, [Header("server", "^AmazonS3"), Cname(@"\.s3[.-][a-z0-9.-]*amazonaws\.com$")]),
        new("Google Cloud", Hosting, null, [Header("server", "^Google Frontend"), Header("x-goog-generation", ".")]),
        new("Heroku", Hosting, null, [Header("via", "vegur"), Cname(@"\.herokudns\.com$|\.herokuapp\.com$")]),
        new("Microsoft Azure", Hosting, null, [Cname(@"\.azurewebsites\.net$|\.cloudapp\.azure\.com$|\.trafficmanager\.net$")]),

        // ── Analytics / security ──
        new("Google Analytics", Analytics, null, [Html(@"google-analytics\.com/analytics\.js|googletagmanager\.com/gtag/js|google-analytics\.com/ga\.js")]),
        new("Matomo", Analytics, null, [Html(@"matomo\.js|piwik\.js|_paq\.push")]),
        new("Google Tag Manager", Analytics, null, [Html(@"googletagmanager\.com/gtm\.js")]),
        new("HubSpot", Analytics, null, [Html(@"js\.hs-scripts\.com|js\.hsforms\.net")]),
        new("reCAPTCHA", Security, null, [Html(@"google\.com/recaptcha|recaptcha/api\.js")]),
        new("HSTS", Security, null, [Header("strict-transport-security", "max-age")]),

        // ── Implied only (never detected on their own) ──
        new("MySQL", "Database", "mysql", []),
    ];

    public static TechSignature? Find(string name) => All.FirstOrDefault(s => s.Name == name);
}