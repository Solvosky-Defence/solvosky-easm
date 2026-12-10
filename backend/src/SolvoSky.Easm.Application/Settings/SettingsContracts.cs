using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Domain.Catalog;
using SolvoSky.Easm.Domain.Tenancy;

namespace SolvoSky.Easm.Application.Settings;

// CPanel → Platform settings (SRS 4.9): General, Scanning and Modules. Super Admin only. Every change is checked
// against the limits below and written to the audit log with the old and new value (FR-DYN-13).
// No secrets here: API keys stay in the server's secret store.

/// <summary>Keys of the General tab (the invitation expiry key lives in <c>IdentitySettingKeys</c>).</summary>
public static class GeneralSettingKeys
{
    public const string TrialDays = "subscription.trial-days";

    public const string TimeZone = "app.default-time-zone";
}

/// <summary>
/// IANA time zones the UI can show times in. A fixed list: every value works in .NET and in browsers.
/// Subscription dates, daily limits and e-mails always use India time.
/// </summary>
public static class DisplayTimeZones
{
    public const string Default = "Asia/Kolkata";

    public static readonly IReadOnlyList<string> All =
    [
        Default,
        "Asia/Dhaka",
        "Asia/Dubai",
        "Asia/Hong_Kong",
        "Asia/Kathmandu",
        "Asia/Riyadh",
        "Asia/Singapore",
        "Asia/Tokyo",
        "Africa/Johannesburg",
        "Africa/Nairobi",
        "Australia/Sydney",
        "Europe/Berlin",
        "Europe/London",
        "America/Chicago",
        "America/Los_Angeles",
        "America/New_York",
        "America/Sao_Paulo",
        "UTC",
    ];
}

/// <summary>One editable setting: how it is named in the audit log and which values are allowed.</summary>
public sealed record SettingDefinition(string Key, string Label, SettingValueType Type, string Description, int Min = 0, int Max = 0)
{
    public bool Allows(int value) => value >= Min && value <= Max;

    public string RangeMessage => $"{Label}: enter a whole number from {Min} to {Max}.";
}

/// <summary>Allowed ranges are the same limits the scanner applies itself, so a saved value is always used as entered.</summary>
public static class SettingDefinitions
{
    public static readonly SettingDefinition TrialDays = new(GeneralSettingKeys.TrialDays, "Free trial length (days)", SettingValueType.Integer, "Length of the free trial in days.", 1, SubscriptionTerms.MaxTrialDays);

    public static readonly SettingDefinition InvitationHours = new(IdentitySettingKeys.InvitationExpiryHours, "Invitation expiry (hours)", SettingValueType.Integer, "Hours before an invitation's temporary password expires (1–72).", 1, 72);

    public static readonly SettingDefinition TimeZone = new(GeneralSettingKeys.TimeZone, "Display time zone", SettingValueType.String, "Time zone used to display dates.");

    public static readonly SettingDefinition DailyManualLimit = new(ScanSettingKeys.DailyManualLimit, "Manual scans per day", SettingValueType.Integer, "Manual scans allowed per organisation and module per day (1-100).", 1, 100);

    public static readonly SettingDefinition AutoScans = new(ScanSettingKeys.AutoScans, "Automatic scans", SettingValueType.Boolean, "Scheduled scans of modules set to Auto, and catch-up first scans.");

    public static readonly SettingDefinition AutoIntervalHours = new(ScanSettingKeys.AutoIntervalHours, "Hours between automatic scans", SettingValueType.Integer, "Hours between automatic scans of a module (6-168).", 6, 168);

    public static readonly SettingDefinition ParallelScans = new(ScanSettingKeys.ParallelScans, "Scans at the same time", SettingValueType.Integer, "Scans one Worker runs in parallel (1-8).", 1, 8);

    public static readonly SettingDefinition DnsPerSecond = new(ScanSettingKeys.DnsPerSecond, "DNS lookups per second", SettingValueType.Integer, "DNS lookups per second and scan (1-200).", 1, 200);

    public static readonly SettingDefinition HttpPerSecond = new(ScanSettingKeys.HttpPerSecond, "Web requests per second", SettingValueType.Integer, "Web requests per second and scan (1-50).", 1, 50);

    public static readonly SettingDefinition PortScan = new(ScanSettingKeys.PortScan, "Port scan", SettingValueType.Boolean, "SurfaceWatch Open Ports: connect to the curated port list.");

    public static readonly SettingDefinition WafProbe = new(ScanSettingKeys.WafProbe, "WAF test request", SettingValueType.Boolean, "SurfaceWatch WAFlyzer: one harmless test request per site.");

    public static readonly SettingDefinition IpLocation = new(ScanSettingKeys.IpLocation, "IP location lookups", SettingValueType.Boolean, "Look up network owner and location of public IP addresses.");

    public static readonly IReadOnlyList<SettingDefinition> General = [TrialDays, InvitationHours, TimeZone];

    public static readonly IReadOnlyList<SettingDefinition> Scanning =
        [DailyManualLimit, AutoScans, AutoIntervalHours, ParallelScans, DnsPerSecond, HttpPerSecond, PortScan, WafProbe, IpLocation];
}

// ── Ports (implemented in Infrastructure) ─────────────────────────────────────────────────────────────

/// <summary>Write-side access to settings and the module catalogue. Shares the unit of work with <c>IAdminStore</c>.</summary>
public interface ISettingsStore
{
    Task<IReadOnlyList<PlatformSetting>> GetSettingsAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    void Add(PlatformSetting setting);

    /// <summary>Every module with its sub-modules (Hidden ones too), tracked for changes.</summary>
    Task<IReadOnlyList<ModuleDefinition>> GetModulesAsync(CancellationToken cancellationToken);

    Task<string?> GetUserNameAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Every identifier type in display order (switched-off ones too), tracked for changes.</summary>
    Task<IReadOnlyList<IdentifierTypeDefinition>> GetIdentifierTypesAsync(CancellationToken cancellationToken);

    /// <summary>Type code → identifiers of all organisations that are not removed.</summary>
    Task<IReadOnlyDictionary<string, int>> CountIdentifiersByTypeAsync(CancellationToken cancellationToken);
}

/// <summary>Scanner values from the server's configuration, used while a setting was never changed here.</summary>
public interface IScanningServerDefaults
{
    /// <summary>Setting key → value ("true"/"false" or a whole number).</summary>
    IReadOnlyDictionary<string, string> Values { get; }
}

// ── DTOs ──────────────────────────────────────────────────────────────────────────────────────────────

/// <summary>Who changed a tab last. Null fields: nobody has changed it yet.</summary>
public sealed record LastChangeDto(DateTimeOffset At, string? By);

public sealed record GeneralSettingsDto(
    int TrialDays,
    int InvitationExpiryHours,
    string TimeZone,
    IReadOnlyList<string> TimeZones,
    LastChangeDto? LastChange);

public sealed record UpdateGeneralSettingsRequest(int TrialDays, int InvitationExpiryHours, string TimeZone);

/// <param name="ServerDefaults">Field names that still use the server's configuration (never changed here).</param>
public sealed record ScanningSettingsDto(
    int DailyManualLimit,
    bool AutoScans,
    int AutoIntervalHours,
    int ParallelScans,
    int DnsPerSecond,
    int HttpPerSecond,
    bool PortScan,
    bool WafProbe,
    bool IpLocation,
    IReadOnlyList<string> ServerDefaults,
    LastChangeDto? LastChange);

public sealed record UpdateScanningSettingsRequest(
    int DailyManualLimit,
    bool AutoScans,
    int AutoIntervalHours,
    int ParallelScans,
    int DnsPerSecond,
    int HttpPerSecond,
    bool PortScan,
    bool WafProbe,
    bool IpLocation);

/// <param name="HasScanner">Without a scanner the status cannot become Active or Beta.</param>
public sealed record SubModuleSettingsDto(string Code, string Name, CatalogStatus Status, bool HasScanner);

public sealed record ModuleSettingsDto(
    string Code,
    string Name,
    string IconKey,
    CatalogStatus Status,
    bool HasScanner,
    IReadOnlyList<SubModuleSettingsDto> SubModules);

public sealed record ModuleSettingsListDto(IReadOnlyList<ModuleSettingsDto> Modules, LastChangeDto? LastChange);

public sealed record UpdateSubModuleInput(string Code, string Name, CatalogStatus Status);

/// <param name="SubModules">All sub-modules of the module, in the order they should appear.</param>
public sealed record UpdateModuleRequest(string Name, CatalogStatus Status, IReadOnlyList<UpdateSubModuleInput> SubModules);

/// <param name="Modules">Codes of the modules selected for a new organisation with this plan.</param>
public sealed record PlanSettingsDto(PlanTier Plan, int OrgAdmins, int Analysts, int Identifiers, IReadOnlyList<string> Modules);

public sealed record PlanSettingsListDto(IReadOnlyList<PlanSettingsDto> Plans, LastChangeDto? LastChange);

public sealed record UpdatePlanRequest(int OrgAdmins, int Analysts, int Identifiers, IReadOnlyList<string> Modules);

/// <param name="ValidationRule">Which values are accepted; fixed.</param>
/// <param name="InUse">Identifiers of this type in all organisations. They stay when the type is switched off.</param>
public sealed record IdentifierTypeSettingsDto(string Code, string Name, string ValidationRule, bool IsActive, int InUse);

public sealed record IdentifierTypeSettingsListDto(IReadOnlyList<IdentifierTypeSettingsDto> Types, LastChangeDto? LastChange);

public sealed record UpdateIdentifierTypeInput(string Code, string Name, bool IsActive);

/// <param name="Types">All identifier types, in the order they should appear.</param>
public sealed record UpdateIdentifierTypesRequest(IReadOnlyList<UpdateIdentifierTypeInput> Types);

/// <param name="Codes">All module codes, in the order they should appear.</param>
public sealed record ReorderModulesRequest(IReadOnlyList<string> Codes);