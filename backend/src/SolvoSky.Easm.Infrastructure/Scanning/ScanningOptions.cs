using System.Globalization;

using SolvoSky.Easm.Application.Scanning;
using SolvoSky.Easm.Application.Settings;

namespace SolvoSky.Easm.Infrastructure.Scanning;

/// <summary>
/// Scanner settings (section <c>Scanning</c>). Every value has a safe default and is clamped, so a typo cannot
/// turn the scanner into a flood. Data sources and resolvers are fixed in code, not configurable, so configuration
/// can never point the scanner at an internal host (SSRF). The values offered in CPanel → Platform settings → Scanning
/// can be changed there; a saved value wins over the configuration (<see cref="LiveScanningOptions"/>).
/// </summary>
public sealed class ScanningOptions
{
    public const string SectionName = "Scanning";

    /// <summary>Whether this process (the Worker) picks up scans. The API only queues them.</summary>
    public bool ProcessScans { get; set; } = true;

    /// <summary>Scans run in parallel per Worker process (different organisations or modules).</summary>
    public int MaxParallelScans { get; set; } = 2;

    public int MaxSubdomainsPerDomain { get; set; } = 5000;

    public int DomainTimeoutMinutes { get; set; } = 10;

    public int DnsQueriesPerSecond { get; set; } = 50;

    public int HttpProbesPerSecond { get; set; } = 20;

    /// <summary>HTTP/HTTPS probe of resolved subdomains (ports 80 and 443 only).</summary>
    public bool ProbeHttp { get; set; } = true;

    /// <summary>
    /// SurfaceWatch WAFlyzer: after the normal home-page request, one harmless request with attack-like text in an
    /// unused query parameter shows whether a firewall blocks it. Off = headers, cookies and DNS only.
    /// </summary>
    public bool WafProbe { get; set; } = true;

    /// <summary>How often the Worker queues Auto scans (hours between runs of a module set to Auto).</summary>
    public int AutoScanIntervalHours { get; set; } = 24;

    /// <summary>
    /// Queue scans by schedule: daily Auto scans and catch-up first scans. Default on. Off = only scans someone
    /// requested (Scan now, or a first scan queued when an identifier is verified) are run.
    /// </summary>
    public bool AutoScans { get; set; } = true;

    /// <summary>Optional Cert Spotter API key for higher limits. Secret store / user-secrets only, never appsettings.</summary>
    public string? CertSpotterApiKey { get; set; }

    /// <summary>
    /// Also try a built-in list of common host names (www, mail, vpn, api, uat …) through the two DoH resolvers.
    /// Finds hosts no public source knows; a few hundred DNS lookups per domain, paced like every other lookup.
    /// </summary>
    public bool CommonNames { get; set; } = true;

    /// <summary>
    /// Days of change history kept (asset observations, finding-scan links). The latest observation of each asset is
    /// always kept. Finding status history and comments are never deleted.
    /// </summary>
    public int HistoryRetentionDays { get; set; } = 365;

    /// <summary>Look up where the public IP addresses of assets are (Global Threat Map). Default on.</summary>
    public bool GeoLocation { get; set; } = true;

    /// <summary>
    /// Email Security › Mail Security: light STARTTLS test of up to 3 MX hosts on port 25 (EHLO, STARTTLS, QUIT –
    /// never sends mail). Off when the Worker's network blocks outgoing port 25.
    /// </summary>
    public bool SmtpStartTlsTest { get; set; } = true;

    /// <summary>InfraSight: live hosts checked per verified domain (Tech Stack and Historic IP), 10–1000.</summary>
    public int InfraSightMaxHosts { get; set; } = 150;

    /// <summary>InfraSight Historic IP: test whether old (pre-CDN) addresses still serve the site. Default on.</summary>
    public bool OriginExposureCheck { get; set; } = true;

    internal int SafeInfraSightMaxHosts => Math.Clamp(InfraSightMaxHosts, 10, 1000);

    /// <summary>SurfaceWatch: live web hosts checked per verified domain (Header Health and CertPulse), 10–1000.</summary>
    public int SurfaceWatchMaxHosts { get; set; } = 150;

    internal int SafeSurfaceWatchMaxHosts => Math.Clamp(SurfaceWatchMaxHosts, 10, 1000);

    /// <summary>
    /// SurfaceWatch Open Ports: connect to the curated port list on the customer's own (non-CDN) addresses. Switch
    /// off where the customer's contract or the scanner's network does not allow active checks. Default on.
    /// </summary>
    public bool PortScan { get; set; } = true;

    /// <summary>Open Ports: new TCP connections per second for the whole scan (5–200).</summary>
    public int PortProbesPerSecond { get; set; } = 50;

    internal int SafePortProbeRate => Math.Clamp(PortProbesPerSecond, 5, 200);

    /// <summary>Host name the STARTTLS test introduces itself with (EHLO). Should be a name you own.</summary>
    public string SmtpHeloName { get; set; } = "scanner.solvosky.in";

    /// <summary>Optional ipapi.co API key (paid plan) – user-secrets / secret store only, never appsettings.</summary>
    public string? GeoApiKey { get; set; }

    /// <summary>IP addresses looked up per run (every 15 minutes), one per second.</summary>
    public int GeoLookupsPerRun { get; set; } = 120;

    /// <summary>Optional ipinfo.io token (higher limit) – user-secrets / secret store only, never appsettings.</summary>
    public string? GeoIpinfoToken { get; set; }

    internal int SafeGeoLookupsPerRun => Math.Clamp(GeoLookupsPerRun, 1, 1000);

    /// <summary>
    /// RepuTrac IP Reputation: AbuseIPDB API key (secret store only – user-secrets or the hosting dashboard). Without it
    /// the abuse score is not checked; the DNS blocklists still are.
    /// </summary>
    public string? AbuseIpDbKey { get; set; }

    /// <summary>
    /// RepuTrac IP Reputation: Spamhaus Data Query Service key (secret store only). Spamhaus refuses queries through
    /// public resolvers without one, so ZEN is checked only when it is set. The free DQS is for non-commercial use.
    /// </summary>
    public string? SpamhausDqsKey { get; set; }

    /// <summary>
    /// RepuTrac: optional abuse.ch Auth-Key (secret store). Domain Reputation asks URLhaus only with it; the Feodo
    /// Tracker download sends it when set. The free community API is for non-commercial use.
    /// </summary>
    public string? AbuseChAuthKey { get; set; }

    /// <summary>RepuTrac IP Reputation: public addresses checked per identifier, 10–500 (AbuseIPDB free: 1,000 checks a day).</summary>
    public int ReputationMaxAddresses { get; set; } = 100;

    internal int SafeReputationMaxAddresses => Math.Clamp(ReputationMaxAddresses, 10, 500);

    internal TimeSpan SafeHistoryRetention => TimeSpan.FromDays(Math.Clamp(HistoryRetentionDays, 30, 3650));

    public string UserAgent { get; set; } = "SolvoSkyDefender-Scanner/1.0 (+https://solvosky.in/scanner)";

    internal int SafeMaxSubdomains => Math.Clamp(MaxSubdomainsPerDomain, 10, 20_000);

    internal TimeSpan SafeDomainTimeout => TimeSpan.FromMinutes(Math.Clamp(DomainTimeoutMinutes, 1, 60));

    internal int SafeDnsRate => Math.Clamp(DnsQueriesPerSecond, 1, 200);

    internal int SafeHttpRate => Math.Clamp(HttpProbesPerSecond, 1, 50);

    internal int SafeParallelScans => Math.Clamp(MaxParallelScans, 1, 8);

    internal TimeSpan SafeAutoInterval => TimeSpan.FromHours(Math.Clamp(AutoScanIntervalHours, 6, 24 * 7));

    internal string SafeUserAgent => string.IsNullOrWhiteSpace(UserAgent) || UserAgent.Length > 200 || UserAgent.Any(char.IsControl)
        ? "SolvoSkyDefender-Scanner/1.0"
        : UserAgent.Trim();

    /// <summary>A copy with the saved platform settings applied. Unknown or unreadable values are ignored.</summary>
    internal ScanningOptions With(IReadOnlyDictionary<string, string> saved)
    {
        var copy = (ScanningOptions)MemberwiseClone();
        copy.AutoScans = Switch(ScanSettingKeys.AutoScans, AutoScans);
        copy.AutoScanIntervalHours = Number(ScanSettingKeys.AutoIntervalHours, AutoScanIntervalHours);
        copy.MaxParallelScans = Number(ScanSettingKeys.ParallelScans, MaxParallelScans);
        copy.DnsQueriesPerSecond = Number(ScanSettingKeys.DnsPerSecond, DnsQueriesPerSecond);
        copy.HttpProbesPerSecond = Number(ScanSettingKeys.HttpPerSecond, HttpProbesPerSecond);
        copy.PortScan = Switch(ScanSettingKeys.PortScan, PortScan);
        copy.WafProbe = Switch(ScanSettingKeys.WafProbe, WafProbe);
        copy.GeoLocation = Switch(ScanSettingKeys.IpLocation, GeoLocation);
        return copy;

        int Number(string key, int fallback) =>
            saved.TryGetValue(key, out var text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

        bool Switch(string key, bool fallback) =>
            saved.TryGetValue(key, out var text) && bool.TryParse(text, out var value) ? value : fallback;
    }

    /// <summary>The values in effect as platform settings (shown in the CPanel until somebody changes them).</summary>
    internal IReadOnlyDictionary<string, string> ToSettings() => new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [ScanSettingKeys.DailyManualLimit] = "10",
        [ScanSettingKeys.AutoScans] = SettingText.Of(AutoScans),
        [ScanSettingKeys.AutoIntervalHours] = SettingText.Of((int)SafeAutoInterval.TotalHours),
        [ScanSettingKeys.ParallelScans] = SettingText.Of(SafeParallelScans),
        [ScanSettingKeys.DnsPerSecond] = SettingText.Of(SafeDnsRate),
        [ScanSettingKeys.HttpPerSecond] = SettingText.Of(SafeHttpRate),
        [ScanSettingKeys.PortScan] = SettingText.Of(PortScan),
        [ScanSettingKeys.WafProbe] = SettingText.Of(WafProbe),
        [ScanSettingKeys.IpLocation] = SettingText.Of(GeoLocation),
    };
}