using SolvoSky.Easm.Domain.Results;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AppMisconfig;

/// <summary>
/// One kind of finding of App Misconfiguration: its title and category (shown in the table), default severity, OWASP
/// Top 10:2025 category (each check its own, not all A02), what it risks, how to fix it and a reference page.
/// </summary>
internal sealed record MisconfigCheck(
    string Key,
    string Title,
    string Category,
    FindingSeverity Severity,
    string Owasp,
    string Impact,
    string Recommendation,
    string Reference);

/// <summary>
/// The checks of App Misconfiguration (phase 1), by category. Severities are our own: High and Critical only where an
/// attacker gains data or control without further steps; hardening gaps are Medium or Low. Not included on purpose:
/// anything that needs a write request (PUT/DELETE), a logged-in user or knowledge of what the business considers
/// sensitive; admin pages (/server-status, /actuator …) are Admin Exposure's, software versions Tech Fingerprint's.
/// </summary>
internal static class MisconfigChecks
{
    public const string SecurityHeaders = "Security Headers";
    public const string CookieSecurity = "Cookie Security";
    public const string Cors = "CORS Misconfiguration";
    public const string FileExposure = "File & Directory Exposure";
    public const string Disclosure = "Information Disclosure";
    public const string HttpMethods = "HTTP Method Configuration";
    public const string DebugDefault = "Debug & Default Configuration";
    public const string HttpsEnforcement = "HTTPS Enforcement";

    public const string A01 = "A01:2025 – Broken Access Control";
    public const string A02 = "A02:2025 – Security Misconfiguration";
    public const string A04 = "A04:2025 – Cryptographic Failures";
    public const string A07 = "A07:2025 – Authentication Failures";
    public const string A10 = "A10:2025 – Mishandling of Exceptional Conditions";

    private const string Sheets = "https://cheatsheetseries.owasp.org/cheatsheets/";
    private const string HeadersSheet = Sheets + "HTTP_Headers_Cheat_Sheet.html";
    private const string SessionSheet = Sheets + "Session_Management_Cheat_Sheet.html";
    private const string ErrorSheet = Sheets + "Error_Handling_Cheat_Sheet.html";
    private const string TlsSheet = Sheets + "Transport_Layer_Security_Cheat_Sheet.html";
    private const string Wstg = "https://owasp.org/www-project-web-security-testing-guide/latest/4-Web_Application_Security_Testing/";
    private const string CorsGuide = Wstg + "11-Client-side_Testing/07-Testing_Cross_Origin_Resource_Sharing";
    private const string FilesGuide = Wstg + "02-Configuration_and_Deployment_Management_Testing/04-Review_Old_Backup_and_Unreferenced_Files_for_Sensitive_Information";
    private const string MethodsGuide = Wstg + "02-Configuration_and_Deployment_Management_Testing/06-Test_HTTP_Methods";
    private const string ErrorGuide = Wstg + "08-Testing_for_Error_Handling/01-Testing_For_Improper_Error_Handling";
    private const string MisconfigPage = "https://top10.owasp.org/2025/A02_2025-Security_Misconfiguration/";

    // ── Security Headers ──────────────────────────────────────────────────────────
    public static readonly MisconfigCheck HstsMissing = new("hsts_missing", "Missing HSTS", SecurityHeaders, FindingSeverity.Medium, A04,
        "Without HSTS, a user's first visit can be downgraded to plain HTTP by an on-path attacker (SSL stripping).",
        "Send Strict-Transport-Security: max-age=31536000; includeSubDomains once every page works over HTTPS.",
        Sheets + "HTTP_Strict_Transport_Security_Cheat_Sheet.html");

    public static readonly MisconfigCheck HstsWeak = new("hsts_weak", "Insecure HSTS Configuration", SecurityHeaders, FindingSeverity.Medium, A04,
        "HSTS is sent but too short, invalid or switched off, so browsers soon accept plain HTTP again.",
        "Use max-age of at least one year (31536000) and add includeSubDomains.",
        Sheets + "HTTP_Strict_Transport_Security_Cheat_Sheet.html");

    public static readonly MisconfigCheck CspMissing = new("csp_missing", "Missing Content Security Policy (CSP)", SecurityHeaders, FindingSeverity.Medium, A02,
        "No CSP limits where scripts may come from, so any injected script runs (cross-site scripting has full effect).",
        "Publish a Content-Security-Policy, e.g. default-src 'self'; script-src 'self'; object-src 'none'; base-uri 'self'; start in report-only mode to test.",
        Sheets + "Content_Security_Policy_Cheat_Sheet.html");

    public static readonly MisconfigCheck CspWeak = new("csp_weak", "Insecure CSP Configuration", SecurityHeaders, FindingSeverity.Medium, A02,
        "The policy allows inline scripts, eval or scripts from any site, or only reports, so it does little against XSS.",
        "Remove 'unsafe-inline', 'unsafe-eval' and wildcard sources from script-src; use nonces or hashes, and enforce the policy.",
        Sheets + "Content_Security_Policy_Cheat_Sheet.html");

    public static readonly MisconfigCheck Clickjacking = new("clickjacking", "Missing Clickjacking Protection", SecurityHeaders, FindingSeverity.Medium, A02,
        "Other sites can show this page in a hidden frame and trick users into clicking buttons on it (clickjacking).",
        "Send X-Frame-Options: DENY (or SAMEORIGIN), or frame-ancestors 'none' / 'self' in the Content-Security-Policy header.",
        Sheets + "Clickjacking_Defense_Cheat_Sheet.html");

    public static readonly MisconfigCheck NoSniff = new("nosniff", "Missing X-Content-Type-Options", SecurityHeaders, FindingSeverity.Low, A02,
        "Browsers may guess a file's type (MIME sniffing) and run an uploaded file as a script.",
        "Send X-Content-Type-Options: nosniff on every response.", HeadersSheet);

    public static readonly MisconfigCheck ReferrerMissing = new("referrer_missing", "Missing Referrer-Policy", SecurityHeaders, FindingSeverity.Low, A02,
        "Without a policy, older browsers send full page addresses (with any tokens in them) to other sites.",
        "Send Referrer-Policy: strict-origin-when-cross-origin (or no-referrer).", HeadersSheet);

    public static readonly MisconfigCheck ReferrerWeak = new("referrer_weak", "Insecure Referrer-Policy", SecurityHeaders, FindingSeverity.Medium, A02,
        "The policy sends full page addresses to other sites, even from HTTPS to HTTP.",
        "Send Referrer-Policy: strict-origin-when-cross-origin (or no-referrer).", HeadersSheet);

    public static readonly MisconfigCheck PermissionsPolicy = new("permissions_policy", "Missing Permissions-Policy", SecurityHeaders, FindingSeverity.Low, A02,
        "Embedded content may use sensitive browser features (camera, microphone, location) without restriction.",
        "Send a Permissions-Policy that turns off unused features, e.g. camera=(), microphone=(), geolocation=().", HeadersSheet);

    public static readonly MisconfigCheck OpenerPolicy = new("coop", "Missing Cross-Origin-Opener-Policy", SecurityHeaders, FindingSeverity.Low, A02,
        "Pages opened from other sites share the browsing context, risking tab-nabbing and cross-window leaks.",
        "Send Cross-Origin-Opener-Policy: same-origin (or same-origin-allow-popups for payment or login pop-ups).", HeadersSheet);

    public static readonly MisconfigCheck ResourcePolicy = new("corp", "Missing Cross-Origin-Resource-Policy", SecurityHeaders, FindingSeverity.Low, A02,
        "Other sites can load this response cross-origin, which helps side-channel attacks.",
        "Send Cross-Origin-Resource-Policy: same-origin (or same-site).", HeadersSheet);

    // ── Cookie Security (session and login cookies only: analytics cookies carry no access) ──
    public static readonly MisconfigCheck CookieSecure = new("cookie_secure", "Missing Secure Flag", CookieSecurity, FindingSeverity.Medium, A04,
        "The session cookie is also sent over plain HTTP, where anyone on the network can copy it and take over the session.",
        "Set the Secure attribute on every session and login cookie.", SessionSheet);

    public static readonly MisconfigCheck CookieHttpOnly = new("cookie_httponly", "Missing HttpOnly Flag", CookieSecurity, FindingSeverity.Medium, A07,
        "Scripts on the page can read the session cookie, so one XSS flaw is enough to steal sessions.",
        "Set the HttpOnly attribute on every session and login cookie.", SessionSheet);

    public static readonly MisconfigCheck CookieSameSite = new("cookie_samesite", "Insecure SameSite Configuration", CookieSecurity, FindingSeverity.Medium, A07,
        "SameSite=None sends the session cookie with requests started by other sites, which enables cross-site request forgery.",
        "Use SameSite=Lax (or Strict) for session cookies; keep None only where a cross-site login really needs it, with CSRF tokens.", SessionSheet);

    public static readonly MisconfigCheck CookieDomain = new("cookie_domain", "Overly Broad Cookie Domain", CookieSecurity, FindingSeverity.Low, A07,
        "The session cookie is shared with every subdomain, so any weaker or taken-over subdomain can read or set it.",
        "Leave out the Domain attribute (host-only cookie), or use the __Host- prefix.", SessionSheet);

    public static readonly MisconfigCheck CookieOverHttp = new("cookie_over_http", "Sensitive Cookie Over HTTP", CookieSecurity, FindingSeverity.High, A04,
        "The site hands out a session cookie over plain HTTP, readable by anyone on the network path.",
        "Redirect HTTP to HTTPS before any cookie is set, and mark session cookies Secure.", SessionSheet);

    // ── CORS ────────────────────────────────────────────────────────────────────
    public static readonly MisconfigCheck CorsCredentials = new("cors_credentials", "Untrusted Origin with Credentials", Cors, FindingSeverity.High, A01,
        "Any website a logged-in user visits can read this site's responses with the user's cookies (data theft as that user).",
        "Allow only a fixed list of trusted origins; never reflect the Origin header or allow null together with Access-Control-Allow-Credentials: true.",
        CorsGuide);

    public static readonly MisconfigCheck CorsValidation = new("cors_validation", "Insecure Origin Validation", Cors, FindingSeverity.Medium, A01,
        "The origin check only matches part of the name, so an attacker can register a look-alike origin that passes it.",
        "Compare the full origin (scheme, host and port) with an exact allow-list instead of prefix, suffix or substring matching.",
        CorsGuide);

    public static readonly MisconfigCheck CorsReflection = new("cors_reflection", "Arbitrary Origin Reflection", Cors, FindingSeverity.Low, A01,
        "Any website can read this site's responses (without the user's cookies), including data meant for this site's own pages.",
        "Allow only the origins that need access; send Access-Control-Allow-Origin: * only for truly public data.",
        CorsGuide);

    // ── File & Directory Exposure ───────────────────────────────────────────────
    public static readonly MisconfigCheck DirectoryListing = new("directory_listing", "Directory Listing Enabled", FileExposure, FindingSeverity.Medium, A01,
        "Anyone can browse the folder's files, including ones that were never linked (backups, uploads, documents).",
        "Turn off directory listing (Options -Indexes for Apache, autoindex off for nginx, directoryBrowse off for IIS).", FilesGuide);

    public static readonly MisconfigCheck ConfigFile = new("config_file", "Configuration File Exposed", FileExposure, FindingSeverity.High, A01,
        "The application's configuration is readable by anyone and often holds database passwords, keys and internal addresses.",
        "Remove the file from the web root (or block it), then change every password and key it contains.", FilesGuide);

    public static readonly MisconfigCheck EnvFile = new("env_file", "Environment File Exposed", FileExposure, FindingSeverity.High, A01,
        "The .env file is readable by anyone; it usually holds database passwords, API keys and signing secrets.",
        "Block access to dot-files in the web server, move .env outside the web root and change every secret it contains.", FilesGuide);

    public static readonly MisconfigCheck BackupFile = new("backup_file", "Backup File Exposed", FileExposure, FindingSeverity.High, A01,
        "An archive of the site can be downloaded by anyone, with its source code and configuration.",
        "Delete backups from the web root and store them outside it with access control.", FilesGuide);

    public static readonly MisconfigCheck SourceCode = new("source_code", "Source Code Exposed", FileExposure, FindingSeverity.High, A02,
        "The server returns program source instead of running it, revealing logic, paths and often passwords.",
        "Remove editor and backup copies (.bak, ~, .old) of program files from the web root.", FilesGuide);

    public static readonly MisconfigCheck VersionControl = new("version_control", "Version Control Files Exposed", FileExposure, FindingSeverity.High, A02,
        "The repository data (.git / .svn / .hg) can be downloaded, so the whole source code and its history can be rebuilt.",
        "Block access to /.git, /.svn and /.hg in the web server and deploy without repository folders.", FilesGuide);

    public static readonly MisconfigCheck LogFile = new("log_file", "Sensitive Log File Exposed", FileExposure, FindingSeverity.High, A01,
        "An application log is readable by anyone; logs often contain errors, internal paths, user data and tokens.",
        "Move logs outside the web root or block access to them.", FilesGuide);

    public static readonly MisconfigCheck DatabaseBackup = new("database_backup", "Database Backup Exposed", FileExposure, FindingSeverity.Critical, A01,
        "A database dump can be downloaded by anyone: customer data, password hashes and everything else in the database.",
        "Delete the dump from the web root now, check access logs for downloads and treat the data as leaked.", FilesGuide);

    // ── Information Disclosure ──────────────────────────────────────────────────
    public static readonly MisconfigCheck ServerVersion = new("server_version", "Server Version Disclosure", Disclosure, FindingSeverity.Low, A02,
        "The Server header shows the exact web server version, helping attackers pick known exploits.",
        "Hide the version (server_tokens off for nginx, ServerTokens Prod for Apache, removeServerHeader for IIS).", HeadersSheet);

    public static readonly MisconfigCheck TechnologyVersion = new("technology_version", "Technology Version Disclosure", Disclosure, FindingSeverity.Low, A02,
        "The X-Powered-By header names the platform (and often its version) behind the site.",
        "Remove the X-Powered-By header (expose_php Off, app.disable('x-powered-by'), removeServerHeader …).", HeadersSheet);

    public static readonly MisconfigCheck InternalIp = new("internal_ip", "Internal IP Disclosure", Disclosure, FindingSeverity.Low, A02,
        "A private network address is shown publicly, revealing the internal network layout.",
        "Remove internal addresses from headers and error pages (proxy and load-balancer settings).", ErrorGuide);

    public static readonly MisconfigCheck StackTrace = new("stack_trace", "Stack Trace Disclosure", Disclosure, FindingSeverity.Medium, A10,
        "Error pages show a program stack trace: file paths, framework versions and code structure.",
        "Show a generic error page in production and log the details on the server only.", ErrorSheet);

    public static readonly MisconfigCheck VerboseError = new("verbose_error", "Verbose Error Disclosure", Disclosure, FindingSeverity.Medium, A10,
        "Error pages show database or server error messages that help attackers craft injection attacks.",
        "Catch errors and show a generic message; never return database errors to the browser.", ErrorSheet);

    public static readonly MisconfigCheck Secrets = new("secret_in_page", "Sensitive Information Disclosure", Disclosure, FindingSeverity.High, A07,
        "A secret (API key, access token or private key) is written into a public page that anyone can read.",
        "Remove the secret from the page, revoke it at the provider now and keep secrets on the server only.",
        Sheets + "Secrets_Management_Cheat_Sheet.html");

    // ── HTTP Method Configuration ───────────────────────────────────────────────
    public static readonly MisconfigCheck Trace = new("http_trace", "HTTP TRACE Enabled", HttpMethods, FindingSeverity.Low, A02,
        "TRACE echoes requests back, which can expose headers set by proxies and helps cross-site tracing.",
        "Turn off TRACE (TraceEnable off for Apache; nginx and IIS refuse it by default).", MethodsGuide);

    public static readonly MisconfigCheck Methods = new("http_methods", "Unrestricted HTTP Methods", HttpMethods, FindingSeverity.Low, A02,
        "The server advertises write methods (PUT, DELETE, PATCH or WebDAV) on the site root; if they are really allowed, files can be changed.",
        "Allow only the methods the site uses (usually GET, HEAD, POST) and turn off WebDAV.", MethodsGuide);

    // ── Debug & Default Configuration ───────────────────────────────────────────
    public static readonly MisconfigCheck DebugMode = new("debug_mode", "Debug Mode Enabled", DebugDefault, FindingSeverity.Medium, A02,
        "The framework runs in debug mode and shows its debug error page with code, settings and stack traces.",
        "Turn debug mode off in production (DEBUG=False, APP_DEBUG=false, customErrors On …).", MisconfigPage);

    public static readonly MisconfigCheck DebugInfo = new("debug_info", "Debug Information Exposed", DebugDefault, FindingSeverity.Medium, A02,
        "A diagnostic page (phpinfo) shows the full server configuration, paths, modules and environment variables.",
        "Delete phpinfo and similar test pages from the server.", MisconfigPage);

    public static readonly MisconfigCheck Diagnostic = new("diagnostic_interface", "Diagnostic Interface Exposed", DebugDefault, FindingSeverity.High, A02,
        "A diagnostic console (error log, request trace or profiler) is public and shows other users' requests and internal data.",
        "Remove the diagnostic tool from production or restrict it to the internal network with login.", MisconfigPage);

    public static readonly MisconfigCheck DefaultPage = new("default_page", "Default Sample Application Exposed", DebugDefault, FindingSeverity.Low, A02,
        "A default installation page or sample application is still public, which shows the server is not hardened.",
        "Remove default pages and sample applications, or point the site to the real application.", MisconfigPage);

    // ── HTTPS Enforcement ───────────────────────────────────────────────────────
    public static readonly MisconfigCheck NoRedirect = new("http_no_redirect", "Missing HTTP-to-HTTPS Redirect", HttpsEnforcement, FindingSeverity.Low, A04,
        "The site also answers over plain HTTP without redirecting, so users who type the address are not protected.",
        "Redirect every HTTP request to the same address over HTTPS (301), then add HSTS.", TlsSheet);

    public static readonly MisconfigCheck NoHttps = new("https_missing", "HTTPS Not Enabled", HttpsEnforcement, FindingSeverity.Medium, A04,
        "The site is only available over plain HTTP, so everything sent to it can be read or changed in transit.",
        "Install a valid certificate, serve the site over HTTPS and redirect HTTP to it.", TlsSheet);

    public static readonly MisconfigCheck SensitiveOverHttp = new("sensitive_over_http", "Sensitive Page Accessible Over HTTP", HttpsEnforcement, FindingSeverity.High, A04,
        "A page with a password field is served over plain HTTP, so passwords typed into it travel unencrypted.",
        "Serve login pages only over HTTPS and redirect HTTP to HTTPS.", TlsSheet);

    public static readonly MisconfigCheck InsecureForm = new("insecure_form", "Insecure Form Submission", HttpsEnforcement, FindingSeverity.High, A04,
        "A form on the HTTPS page sends its data to a plain-HTTP address, so what users type travels unencrypted.",
        "Change the form's action to an https:// address (or a relative path).", TlsSheet);

    public static readonly MisconfigCheck MixedContent = new("mixed_content", "Insecure Mixed Content", HttpsEnforcement, FindingSeverity.Medium, A04,
        "The HTTPS page loads scripts, styles or frames over plain HTTP, which an attacker can replace (browsers usually block them, breaking the page).",
        "Load every script, style sheet and frame over https:// (or add upgrade-insecure-requests to the CSP).", TlsSheet);

    /// <summary>Every check, for key lookups and resolving earlier findings.</summary>
    public static readonly IReadOnlyList<MisconfigCheck> All =
    [
        HstsMissing, HstsWeak, CspMissing, CspWeak, Clickjacking, NoSniff, ReferrerMissing, ReferrerWeak, PermissionsPolicy, OpenerPolicy, ResourcePolicy,
        CookieSecure, CookieHttpOnly, CookieSameSite, CookieDomain, CookieOverHttp,
        CorsCredentials, CorsValidation, CorsReflection,
        DirectoryListing, ConfigFile, EnvFile, BackupFile, SourceCode, VersionControl, LogFile, DatabaseBackup,
        ServerVersion, TechnologyVersion, InternalIp, StackTrace, VerboseError, Secrets,
        Trace, Methods,
        DebugMode, DebugInfo, Diagnostic, DefaultPage,
        NoRedirect, NoHttps, SensitiveOverHttp, InsecureForm, MixedContent,
    ];
}