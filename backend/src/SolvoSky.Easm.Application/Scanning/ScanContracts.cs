using SolvoSky.Easm.Domain.Scanning;

namespace SolvoSky.Easm.Application.Scanning;

/// <summary>Module and sub-module codes that have a scanner (catalogue codes from CatalogSeed).</summary>
public static class ScanModules
{
    public const string AssetScope = "assetscope";
    public const string SubdomainMapper = "subdomain-mapper";
    public const string WhoisWatchGuard = "whois-watchguard";

    public const string MailShield = "mailshield"; // shown as "Email Security"
    public const string EmailSpoofing = "email-spoofing";
    public const string MailSecurity = "mail-security";
    public const string BimiRecords = "bimi-records";

    public const string SurfaceWatch = "surfacewatch";
    public const string HeaderHealth = "header-health";
    public const string CertPulse = "certpulse";

    public const string OpenPorts = "open-ports";
    public const string SubdomainTakeover = "subdomain-takeover";
    public const string Waflyzer = "waflyzer";

    public const string RepuTrac = "reputrac";
    public const string IpReputation = "ip-reputation";
    public const string DomainReputation = "domain-reputation";

    public const string VulnIntel = "vulnintel";
    public const string Vulnerabilities = "vulnerabilities";
    public const string LibraryScanner = "library-scanner";
    public const string AdminPortal = "admin-portal";

    public const string InfraSight = "infrasight";
    public const string TechStack = "tech-stack";
    public const string HistoricIp = "historic-ip";

    /// <summary>Identifier type codes (catalog.identifier_types) the scanners understand.</summary>
    public const string DomainType = "domain";
    public const string SubdomainType = "subdomain";
    public const string IpAddressType = "ip-address";

    /// <summary>
    /// Which identifier types each scannable module works on. Verifying an identifier of one of these types
    /// starts the module's first (onboarding) scan; a scan reads all of them, and each sub-module picks the kinds it
    /// supports (AssetScope and Email Security: host names only; InfraSight and SurfaceWatch Open Ports: names and IP addresses). Later modules (app URL …) add their entry here.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> IdentifierTypes =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [AssetScope] = new HashSet<string>(StringComparer.Ordinal) { DomainType, SubdomainType },
            [MailShield] = new HashSet<string>(StringComparer.Ordinal) { DomainType, SubdomainType },
            [InfraSight] = new HashSet<string>(StringComparer.Ordinal) { DomainType, SubdomainType, IpAddressType },

            // Header Health and CertPulse check web sites by name; Open Ports also checks IP address identifiers.
            [SurfaceWatch] = new HashSet<string>(StringComparer.Ordinal) { DomainType, SubdomainType, IpAddressType },

            // IP Reputation checks the addresses of verified domains and verified IP addresses; Domain Reputation the names.
            [RepuTrac] = new HashSet<string>(StringComparer.Ordinal) { DomainType, SubdomainType, IpAddressType },

            // Vulnerabilities works on the software InfraSight and SurfaceWatch found on the identifiers' servers;
            // Library Scanner and Admin Portal check the live web sites of domains and subdomains.
            [VulnIntel] = new HashSet<string>(StringComparer.Ordinal) { DomainType, SubdomainType, IpAddressType },
        };

    public static IReadOnlyList<string> SubModulesOf(string moduleCode) => moduleCode switch
    {
        AssetScope => [SubdomainMapper, WhoisWatchGuard],
        MailShield => [EmailSpoofing, MailSecurity, BimiRecords],
        InfraSight => [TechStack, HistoricIp],
        SurfaceWatch => [HeaderHealth, CertPulse, OpenPorts, SubdomainTakeover, Waflyzer],
        RepuTrac => [IpReputation, DomainReputation],
        VulnIntel => [Vulnerabilities, LibraryScanner, AdminPortal],
        _ => [],
    };

    public static bool IsScannable(string moduleCode) => IdentifierTypes.ContainsKey(moduleCode);

    /// <summary>Alert ID prefix per sub-module (AS-SD-2612-0001: prefix, year and month, number per organisation).</summary>
    public static string ReferencePrefix(string subModuleCode) => subModuleCode switch
    {
        SubdomainMapper => "AS-SD",
        WhoisWatchGuard => "AS-WH",
        EmailSpoofing => "ES-SP",
        MailSecurity => "ES-MS",
        BimiRecords => "ES-BI",
        TechStack => "IS-TS",
        HistoricIp => "IS-HI",
        HeaderHealth => "SW-HH",
        CertPulse => "SW-CP",
        OpenPorts => "SW-OP",
        SubdomainTakeover => "SW-TK",
        Waflyzer => "SW-WF",
        IpReputation => "RT-IP",
        DomainReputation => "RT-DM",
        Vulnerabilities => "VI-CV",
        LibraryScanner => "VI-LB",
        AdminPortal => "VI-AP",
        _ => throw new ArgumentOutOfRangeException(nameof(subModuleCode), "No reference prefix for this sub-module."),
    };
}

/// <summary>Platform setting keys for scanning.</summary>
public static class ScanSettingKeys
{
    /// <summary>Kill switch: false stops all scanning platform-wide.</summary>
    public const string Enabled = "scanning.enabled";

    public const string DailyManualLimit = "scanning.daily-manual-limit";
}

/// <summary>Reasons a scan is skipped (stored as the scan's error code, shown in the CPanel).</summary>
public static class ScanSkipReasons
{
    public const string KillSwitch = "scanning_disabled_platform";
    public const string OrganizationCannotScan = "organization_cannot_scan";
    public const string ModuleNotInPlan = "module_not_in_plan";
    public const string ModuleNotScannable = "module_not_scannable";
    public const string NoVerifiedIdentifiers = "no_verified_identifiers";
    public const string DailyLimit = "daily_manual_limit";
}

/// <param name="IdentifierId">The identifier whose verification started the scan (onboarding); informational.</param>
public sealed record ScanRequest(Guid OrganizationId, string ModuleCode, string? SubModuleCode, ScanTrigger Trigger, Guid? RequestedBy, Guid? IdentifierId);

/// <param name="AlreadyQueued">A scan of this module was already waiting; the request joined it.</param>
public sealed record ScanQueueResult(Guid ScanId, ScanStatus Status, string? Reason, bool AlreadyQueued);

/// <summary>
/// Queues scans after the pre-checks (organisation active and within its subscription, scanning on, module in
/// the plan and scannable, kill switch off, at least one verified identifier, daily manual limit). A refused
/// request is stored as a Skipped scan with the reason. Nothing is scanned inside the caller's request.
/// The caller's unit of work is not used: the queue saves on its own so a scan request is never lost or doubled.
/// </summary>
public interface IScanQueue
{
    Task<ScanQueueResult> EnqueueAsync(ScanRequest request, CancellationToken cancellationToken);

    /// <summary>Cancels a queued scan at once or asks a running one to stop. False when it already finished.</summary>
    Task<bool> CancelAsync(Guid organizationId, Guid scanId, CancellationToken cancellationToken);
}