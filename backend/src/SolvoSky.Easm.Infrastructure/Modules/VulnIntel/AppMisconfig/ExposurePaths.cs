using System.Text.RegularExpressions;

using SolvoSky.Easm.Domain.Results;
using SolvoSky.Easm.Infrastructure.Scanning.Http;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.AppMisconfig;

/// <summary>
/// One address App Misconfiguration asks for on each site, and how to recognise a real hit. A path counts only when the
/// answer is 200 AND its content matches the file's own signature (".git/HEAD" starts with "ref: refs/", a dump has
/// "CREATE TABLE" …): many sites answer every address with "200 OK" and their home page, so the status alone proves
/// nothing. <paramref name="AnyContent"/>: read the start of a binary answer too (archives, SQLite).
/// <paramref name="Escalate"/>: a stricter match that raises the severity (a .env with passwords is Critical).
/// <paramref name="Severity"/>: this file's own level when it differs from the check's (an .htaccess is Medium).
/// </summary>
internal sealed record ExposurePath(
    string Path,
    MisconfigCheck Check,
    Func<RawResponse, bool> Matches,
    string Found,
    bool AnyContent = false,
    Func<RawResponse, bool>? Escalate = null,
    FindingSeverity EscalatedSeverity = FindingSeverity.Critical,
    FindingSeverity? Severity = null);

internal static partial class ExposurePaths
{
    /// <summary>A secret-looking name in a configuration line: PASSWORD=…, "secret": …, DB_PASS …</summary>
    [GeneratedRegex(@"(?im)(pass(word|wd)?|secret|api[_-]?key|private[_-]?key|access[_-]?key|token|connectionstring)\w*""?\s*[=:]\s*[""']?[^\s""'<]{4,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex SecretAssignmentRegex();

    /// <summary>KEY=value lines of a .env file.</summary>
    [GeneratedRegex(@"(?m)^[A-Z][A-Z0-9_]{1,60}\s*=", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex EnvLineRegex();

    /// <summary>Dated log lines with a level or an error ("[2026-12-19 10:15:02] production.ERROR …", "2026/12/19 10:15:02 [error]").</summary>
    [GeneratedRegex(@"(?m)^\[?\d{4}[-/]\d{2}[-/]\d{2}[ T]\d{2}:\d{2}(:\d{2})?.{0,80}?\b(ERROR|WARN(ING)?|CRITICAL|FATAL|Exception|\[error\]|\[warn\]|PHP (Fatal|Warning|Notice))", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex LogLineRegex();

    /// <summary>A directory index page of Apache, nginx, IIS, lighttpd or Python's http.server.</summary>
    [GeneratedRegex(@"<title>\s*(Index of /|Directory listing for /|[^<]{0,60} - /</title>)|<h1>\s*Index of /", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex ListingRegex();

    /// <summary>Password hash lines of an .htpasswd file (user:$apr1$…, user:{SHA}…, user:$2y$…).</summary>
    [GeneratedRegex(@"(?m)^[\w.@-]{1,64}:(\$apr1\$|\$2[aby]\$|\{SHA\}|\$[156]\$)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex HtpasswdRegex();

    /// <summary>Access-log lines in the common/combined format (1.2.3.4 - - [19/Dec/2026:10:15:02 +0000] "GET / …).</summary>
    [GeneratedRegex(@"(?m)^\S+ \S+ \S+ \[\d{2}/\w{3}/\d{4}:\d{2}:\d{2}:\d{2} [+-]\d{4}\] ""(GET|POST|HEAD|PUT|OPTIONS|DELETE) ", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex AccessLogRegex();

    /// <summary>The start of a Subversion 1.6 "entries" file: a format number, then "dir".</summary>
    [GeneratedRegex(@"^\d{1,2}\s*\n\s*\n?dir\b", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex SvnEntriesRegex();

    public static readonly IReadOnlyList<ExposurePath> All =
    [
        // Environment and configuration files.
        new("/.env", MisconfigChecks.EnvFile, r => Text(r) && !Html(r) && EnvLineRegex().Matches(r.Body).Count >= 2,
            "KEY=value environment settings", Escalate: HasSecret),
        new("/.env.production", MisconfigChecks.EnvFile, r => Text(r) && !Html(r) && EnvLineRegex().Matches(r.Body).Count >= 2,
            "KEY=value environment settings", Escalate: HasSecret),
        new("/.env.local", MisconfigChecks.EnvFile, IsEnv, "KEY=value environment settings", Escalate: HasSecret),
        new("/.env.dev", MisconfigChecks.EnvFile, IsEnv, "KEY=value environment settings", Escalate: HasSecret),
        new("/.env.backup", MisconfigChecks.EnvFile, IsEnv, "KEY=value environment settings", Escalate: HasSecret),
        new("/.env.bak", MisconfigChecks.EnvFile, IsEnv, "KEY=value environment settings", Escalate: HasSecret),
        new("/.env.old", MisconfigChecks.EnvFile, IsEnv, "KEY=value environment settings", Escalate: HasSecret),
        new("/web.config", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("<configuration", StringComparison.OrdinalIgnoreCase) && !Html(r),
            "ASP.NET <configuration> file", Escalate: HasSecret),
        new("/appsettings.json", MisconfigChecks.ConfigFile, r => Ok(r) && (r.Body.Contains("\"ConnectionStrings\"", StringComparison.Ordinal) || r.Body.Contains("\"Logging\"", StringComparison.Ordinal)),
            ".NET appsettings.json", Escalate: HasSecret),
        new("/wp-config.php.bak", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("DB_PASSWORD", StringComparison.Ordinal),
            "WordPress configuration copy with DB_PASSWORD", Escalate: _ => true),
        new("/wp-config.php~", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("DB_PASSWORD", StringComparison.Ordinal),
            "WordPress configuration copy with DB_PASSWORD", Escalate: _ => true),
        new("/config.php.bak", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("<?php", StringComparison.Ordinal),
            "PHP configuration copy", Escalate: HasSecret),
        new("/wp-config.php.save", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("DB_PASSWORD", StringComparison.Ordinal),
            "WordPress configuration copy with DB_PASSWORD", Escalate: _ => true),
        new("/wp-config.php.old", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("DB_PASSWORD", StringComparison.Ordinal),
            "WordPress configuration copy with DB_PASSWORD", Escalate: _ => true),
        new("/wp-config.bak", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("DB_PASSWORD", StringComparison.Ordinal),
            "WordPress configuration copy with DB_PASSWORD", Escalate: _ => true),
        new("/config.json", MisconfigChecks.ConfigFile, r => Ok(r) && !Html(r) && r.Body.TrimStart().StartsWith('{') && HasSecret(r),
            "JSON configuration with password, key or token settings"),
        new("/config.yml", MisconfigChecks.ConfigFile, r => Text(r) && !Html(r) && HasSecret(r),
            "YAML configuration with password, key or token settings"),
        new("/config.yaml", MisconfigChecks.ConfigFile, r => Text(r) && !Html(r) && HasSecret(r),
            "YAML configuration with password, key or token settings"),
        new("/docker-compose.yml", MisconfigChecks.ConfigFile, r => Text(r) && !Html(r) && r.Body.Contains("services:", StringComparison.Ordinal)
                && (r.Body.Contains("image:", StringComparison.Ordinal) || r.Body.Contains("build:", StringComparison.Ordinal)),
            "Docker Compose file", Escalate: HasSecret),
        new("/WEB-INF/web.xml", MisconfigChecks.ConfigFile, r => Ok(r) && r.Body.Contains("<web-app", StringComparison.Ordinal),
            "Java web application descriptor", Escalate: HasSecret),
        new("/.htpasswd", MisconfigChecks.ConfigFile, r => Text(r) && !Html(r) && SafeMatch(HtpasswdRegex(), r.Body),
            "Apache password file with password hashes", Escalate: _ => true),
        new("/.htaccess", MisconfigChecks.ConfigFile, r => Text(r) && !Html(r)
                && (r.Body.Contains("RewriteEngine", StringComparison.OrdinalIgnoreCase) || r.Body.Contains("RewriteRule", StringComparison.OrdinalIgnoreCase)
                    || r.Body.Contains("AuthUserFile", StringComparison.OrdinalIgnoreCase) || r.Body.Contains("Deny from", StringComparison.OrdinalIgnoreCase)),
            "Apache .htaccess rules", Severity: FindingSeverity.Medium),
        new("/.aws/credentials", MisconfigChecks.ConfigFile, r => Text(r) && !Html(r) && r.Body.Contains("aws_access_key_id", StringComparison.OrdinalIgnoreCase),
            "AWS credentials file", Escalate: _ => true),
        new("/.npmrc", MisconfigChecks.ConfigFile, r => Text(r) && !Html(r) && (r.Body.Contains("_authToken", StringComparison.Ordinal) || r.Body.Contains("registry=", StringComparison.Ordinal)),
            "npm configuration", Escalate: r => r.Body.Contains("_authToken", StringComparison.Ordinal) || r.Body.Contains("_password", StringComparison.Ordinal)),
        new("/sftp-config.json", MisconfigChecks.ConfigFile, r => Ok(r) && !Html(r) && r.Body.Contains("\"host\"", StringComparison.Ordinal) && r.Body.Contains("\"user", StringComparison.Ordinal),
            "SFTP upload settings (Sublime Text)", Escalate: r => r.Body.Contains("\"password\"", StringComparison.Ordinal)),
        new("/.vscode/sftp.json", MisconfigChecks.ConfigFile, r => Ok(r) && !Html(r) && r.Body.Contains("\"host\"", StringComparison.Ordinal) && r.Body.Contains("\"username\"", StringComparison.Ordinal),
            "SFTP upload settings (VS Code)", Escalate: r => r.Body.Contains("\"password\"", StringComparison.Ordinal)),
        new("/id_rsa", MisconfigChecks.ConfigFile, IsPrivateKey, "SSH private key", Escalate: _ => true),
        new("/.ssh/id_rsa", MisconfigChecks.ConfigFile, IsPrivateKey, "SSH private key", Escalate: _ => true),

        // Version control.
        new("/.git/HEAD", MisconfigChecks.VersionControl, r => Ok(r) && (r.Body.StartsWith("ref: refs/", StringComparison.Ordinal) || IsCommitId(r.Body)),
            "Git HEAD reference"),
        new("/.git/config", MisconfigChecks.VersionControl, r => Ok(r) && r.Body.Contains("[core]", StringComparison.Ordinal) && !Html(r),
            "Git repository configuration"),
        new("/.svn/wc.db", MisconfigChecks.VersionControl, r => Ok(r) && r.Body.StartsWith("SQLite format 3", StringComparison.Ordinal),
            "Subversion working-copy database", AnyContent: true),
        new("/.hg/requires", MisconfigChecks.VersionControl, r => Ok(r) && !Html(r) && (r.Body.Contains("revlogv1", StringComparison.Ordinal) || r.Body.Contains("store", StringComparison.Ordinal)) && r.Body.Length < 1000,
            "Mercurial repository file"),
        new("/.git/index", MisconfigChecks.VersionControl, r => Ok(r) && r.Body.StartsWith("DIRC", StringComparison.Ordinal), "Git index (list of every file)", AnyContent: true),
        new("/.svn/entries", MisconfigChecks.VersionControl, r => Text(r) && !Html(r) && SafeMatch(SvnEntriesRegex(), r.Body), "Subversion entries file"),
        new("/.DS_Store", MisconfigChecks.DirectoryListing, r => Ok(r) && r.Body.Length > 8 && r.Body.AsSpan(4, 4).SequenceEqual("Bud1"),
            "macOS .DS_Store (lists the folder's files)", AnyContent: true),

        // Source code copies.
        new("/index.php.bak", MisconfigChecks.SourceCode, r => Ok(r) && r.Body.Contains("<?php", StringComparison.Ordinal), "PHP source code"),
        new("/index.php~", MisconfigChecks.SourceCode, r => Ok(r) && r.Body.Contains("<?php", StringComparison.Ordinal), "PHP source code"),
        new("/index.php.old", MisconfigChecks.SourceCode, r => Ok(r) && r.Body.Contains("<?php", StringComparison.Ordinal), "PHP source code"),

        // Backups and database dumps.
        new("/backup.zip", MisconfigChecks.BackupFile, IsZip, "ZIP archive", AnyContent: true),
        new("/site.zip", MisconfigChecks.BackupFile, IsZip, "ZIP archive", AnyContent: true),
        new("/www.zip", MisconfigChecks.BackupFile, IsZip, "ZIP archive", AnyContent: true),
        new("/backup.tar.gz", MisconfigChecks.BackupFile, IsGzip, "gzip archive", AnyContent: true),
        new("/www.tar.gz", MisconfigChecks.BackupFile, IsGzip, "gzip archive", AnyContent: true),
        new("/site.tar.gz", MisconfigChecks.BackupFile, IsGzip, "gzip archive", AnyContent: true),
        new("/backup.tar", MisconfigChecks.BackupFile, IsTar, "tar archive", AnyContent: true),
        new("/backup.rar", MisconfigChecks.BackupFile, IsRar, "RAR archive", AnyContent: true),
        new("/backup.sql.gz", MisconfigChecks.DatabaseBackup, IsGzip, "compressed SQL dump", AnyContent: true),
        new("/dump.sql.gz", MisconfigChecks.DatabaseBackup, IsGzip, "compressed SQL dump", AnyContent: true),
        new("/db.sql.gz", MisconfigChecks.DatabaseBackup, IsGzip, "compressed SQL dump", AnyContent: true),
        new("/backup.sql", MisconfigChecks.DatabaseBackup, IsSqlDump, "SQL dump (CREATE TABLE / INSERT INTO)", AnyContent: true),
        new("/dump.sql", MisconfigChecks.DatabaseBackup, IsSqlDump, "SQL dump (CREATE TABLE / INSERT INTO)", AnyContent: true),
        new("/database.sql", MisconfigChecks.DatabaseBackup, IsSqlDump, "SQL dump (CREATE TABLE / INSERT INTO)", AnyContent: true),
        new("/db.sql", MisconfigChecks.DatabaseBackup, IsSqlDump, "SQL dump (CREATE TABLE / INSERT INTO)", AnyContent: true),

        // Logs.
        new("/error.log", MisconfigChecks.LogFile, IsLog, "application log with dated error lines"),
        new("/debug.log", MisconfigChecks.LogFile, IsLog, "application log with dated error lines"),
        new("/logs/error.log", MisconfigChecks.LogFile, IsLog, "application log with dated error lines"),
        new("/storage/logs/laravel.log", MisconfigChecks.LogFile, IsLog, "Laravel log with dated error lines"),
        new("/wp-content/debug.log", MisconfigChecks.LogFile, IsLog, "WordPress debug log"),
        new("/access.log", MisconfigChecks.LogFile, IsAccessLog, "web server access log (visitor addresses and addresses requested)"),
        new("/logs/access.log", MisconfigChecks.LogFile, IsAccessLog, "web server access log (visitor addresses and addresses requested)"),

        // Directory listings of common folders.
        new("/uploads/", MisconfigChecks.DirectoryListing, IsListing, "directory index page"),
        new("/backup/", MisconfigChecks.DirectoryListing, IsListing, "directory index page"),
        new("/files/", MisconfigChecks.DirectoryListing, IsListing, "directory index page"),
        new("/wp-content/uploads/", MisconfigChecks.DirectoryListing, IsListing, "directory index page"),

        // Debug and diagnostic pages (admin pages such as /server-status and /actuator are Admin Exposure's).
        new("/phpinfo.php", MisconfigChecks.DebugInfo, IsPhpInfo, "phpinfo() page"),
        new("/info.php", MisconfigChecks.DebugInfo, IsPhpInfo, "phpinfo() page"),
        new("/php_info.php", MisconfigChecks.DebugInfo, IsPhpInfo, "phpinfo() page"),
        new("/test.php", MisconfigChecks.DebugInfo, IsPhpInfo, "phpinfo() page"),
        new("/server-info", MisconfigChecks.Diagnostic, r => Ok(r) && r.Body.Contains("Apache Server Information", StringComparison.Ordinal), "Apache server-info page"),
        new("/elmah.axd", MisconfigChecks.Diagnostic, r => Ok(r) && r.Body.Contains("Error Log for", StringComparison.Ordinal) && r.Body.Contains("ELMAH", StringComparison.OrdinalIgnoreCase), "ELMAH error log"),
        new("/trace.axd", MisconfigChecks.Diagnostic, r => Ok(r) && r.Body.Contains("Application Trace", StringComparison.Ordinal), "ASP.NET request trace"),
        new("/_profiler/", MisconfigChecks.Diagnostic, r => Ok(r) && r.Body.Contains("Symfony Profiler", StringComparison.Ordinal), "Symfony profiler"),
        new("/debug/pprof/", MisconfigChecks.Diagnostic, r => Ok(r) && r.Body.Contains("Types of profiles available", StringComparison.Ordinal), "Go pprof profiler"),
        new("/examples/", MisconfigChecks.DefaultPage, r => Ok(r) && r.Body.Contains("Apache Tomcat Examples", StringComparison.Ordinal), "Tomcat sample applications"),
    ];

    /// <summary>
    /// Backups named after the site, often left behind by hand (hdfc.zip, www.example.com.sql): built from the root
    /// domain's first label, the root domain and the site name.
    /// </summary>
    public static IReadOnlyList<ExposurePath> SiteNamed(string site, string rootDomain)
    {
        var label = rootDomain.Split('.')[0];
        var names = new[] { label, rootDomain, site }
            .Where(n => n.Length is > 0 and <= 100 && n.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var paths = new List<ExposurePath>();
        foreach (var name in names)
        {
            paths.Add(new($"/{name}.zip", MisconfigChecks.BackupFile, IsZip, "ZIP archive named after the site", AnyContent: true));
            paths.Add(new($"/{name}.sql", MisconfigChecks.DatabaseBackup, IsSqlDump, "SQL dump named after the site", AnyContent: true));
        }

        paths.Add(new($"/{label}.tar.gz", MisconfigChecks.BackupFile, IsGzip, "gzip archive named after the site", AnyContent: true));
        return paths.DistinctBy(p => p.Path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Every address asked for on one site: the fixed list, then the backups named after it.</summary>
    public static IReadOnlyList<ExposurePath> ForSite(string site, string rootDomain) =>
        [.. All, .. SiteNamed(site, rootDomain).Where(n => !All.Any(a => string.Equals(a.Path, n.Path, StringComparison.OrdinalIgnoreCase)))];

    /// <summary>A directory index page (also used for the home page itself).</summary>
    internal static bool IsListingText(string html) => SafeMatch(ListingRegex(), html);

    private static bool IsEnv(RawResponse r) => Text(r) && !Html(r) && SafeCount(EnvLineRegex(), r.Body) >= 2;

    private static bool IsPrivateKey(RawResponse r) =>
        Ok(r) && r.Body.Contains("-----BEGIN", StringComparison.Ordinal) && r.Body.Contains("PRIVATE KEY-----", StringComparison.Ordinal);

    private static bool IsTar(RawResponse r) => Ok(r) && r.Body.Length > 262 && r.Body.AsSpan(257, 5).SequenceEqual("ustar");

    private static bool IsRar(RawResponse r) => Ok(r) && r.Body.StartsWith("Rar!", StringComparison.Ordinal);

    private static bool IsAccessLog(RawResponse r) => Text(r) && !Html(r) && SafeCount(AccessLogRegex(), r.Body) >= 2;

    private static bool Ok(RawResponse r) => r.Status == 200 && r.Body.Length > 0;

    private static bool Html(RawResponse r) =>
        (r.Header("content-type")?.Contains("html", StringComparison.OrdinalIgnoreCase) ?? false)
        || r.Body.TrimStart().StartsWith('<');

    private static bool Text(RawResponse r) => Ok(r) && !r.Body.Contains('\0', StringComparison.Ordinal);

    private static bool IsCommitId(string body) =>
        body.Trim() is { Length: 40 or 64 } id && id.All(Uri.IsHexDigit);

    private static bool IsZip(RawResponse r) => Ok(r) && r.Body.StartsWith("PK\u0003\u0004", StringComparison.Ordinal);

    private static bool IsGzip(RawResponse r) => Ok(r) && r.Body.StartsWith('\u001f') && !Html(r);

    private static bool IsSqlDump(RawResponse r) =>
        Ok(r) && !Html(r)
        && (r.Body.Contains("CREATE TABLE", StringComparison.OrdinalIgnoreCase) || r.Body.Contains("INSERT INTO", StringComparison.OrdinalIgnoreCase))
        && (r.Body.Contains("-- MySQL dump", StringComparison.Ordinal) || r.Body.Contains("PostgreSQL database dump", StringComparison.Ordinal)
            || r.Body.Contains(");", StringComparison.Ordinal));

    private static bool IsLog(RawResponse r) => Text(r) && !Html(r) && SafeCount(LogLineRegex(), r.Body) >= 2;

    private static bool IsListing(RawResponse r) => Ok(r) && SafeMatch(ListingRegex(), r.Body);

    private static bool IsPhpInfo(RawResponse r) =>
        Ok(r) && r.Body.Contains("phpinfo()", StringComparison.Ordinal) && r.Body.Contains("PHP Version", StringComparison.Ordinal);

    /// <summary>A password, key or token with a value in the file (the value itself is never stored).</summary>
    internal static bool HasSecret(RawResponse r) => SafeMatch(SecretAssignmentRegex(), r.Body);

    private static bool SafeMatch(Regex regex, string text)
    {
        try
        {
            return regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static int SafeCount(Regex regex, string text)
    {
        try
        {
            return regex.Matches(text).Count;
        }
        catch (RegexMatchTimeoutException)
        {
            return 0;
        }
    }
}