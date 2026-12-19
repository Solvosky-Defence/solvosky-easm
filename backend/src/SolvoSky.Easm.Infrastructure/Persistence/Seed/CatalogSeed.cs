using System.Security.Cryptography;
using System.Text;

using SolvoSky.Easm.Domain.Catalog;

using RoleMatrix = SolvoSky.Easm.Application.Workspace.Permissions;

namespace SolvoSky.Easm.Infrastructure.Persistence.Seed;

/// <summary>Deterministic IDs for seed rows: the same name always gives the same ID in every environment.</summary>
internal static class SeedId
{
    public static Guid For(string name)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes("solvosky-easm-seed:" + name))[..16];
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x80); // version 8 (custom, RFC 9562)
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC variant
        return new Guid(bytes);
    }
}

/// <summary>
/// Seed data for the catalogues (SRS 3.7, 5.2, FR-WL-01, 2.2). Changing a row here creates a migration.
/// Release status follows SRS 10: MVP modules Active, later modules ComingSoon.
/// </summary>
internal static class CatalogSeed
{
    private static readonly DateTimeOffset SeededAt = new(2026, 11, 28, 0, 0, 0, TimeSpan.Zero);

    /// <param name="Home">
    /// The module the sub-module was first seeded under, when it moved (its row and column IDs are derived from it and
    /// never change, so moving keeps its columns): Tech Stack and Historic IP came from InfraSight, Admin Portal from
    /// VulnIntel.
    /// </param>
    private sealed record Sub(string Code, string Name, CatalogStatus Status = CatalogStatus.Active, string? Home = null);

    private sealed record Module(string Code, string Name, string Description, CatalogStatus Status, Sub[] SubModules);

    /// <summary>
    /// Modules in sidebar order (display_order 10, 20, …): Brand Defense, Asset Radar, Mail Defense, Surface
    /// Intelligence, Threat Reputation, Vulnerability Radar, Dark Web &amp; Leaks. The codes never change, only the shown
    /// names (migration 20261231000014_ModuleRegrouping). InfraSight was merged into Asset Radar and is kept Hidden with no
    /// sub-modules; Threat Intelligence and Supply Chain are kept but Hidden (not planned now). A change of name, order
    /// or status needs a migration that updates catalog.module_definitions / sub_module_definitions.
    /// </summary>
    private static readonly Module[] ModuleData =
    [
        // Domain Impersonation scans (migration 20261231000021); the other sub-modules are still Coming soon.
        new("brandguard", "Brand Defense", "Brand impersonation, rogue apps, code exposure and brand mentions.", CatalogStatus.Active,
        [
            new("social-presence", "Social Surveillance", CatalogStatus.ComingSoon),
            new("rogue-app-detection", "Rogue Apps", CatalogStatus.ComingSoon),
            new("domain-impersonation", "Domain Impersonation"),
            new("fake-website-detection", "Web Impersonation", CatalogStatus.ComingSoon),
            new("code-exposure", "Code Exposure", CatalogStatus.ComingSoon),
            new("brandmention-radar", "Brand Mentions", CatalogStatus.ComingSoon),
            new("brand-visibility", "Brand Visibility", CatalogStatus.Hidden),
        ]),
        new("assetscope", "Asset Radar", "Subdomain discovery, domain registration, IP history and technology fingerprints.", CatalogStatus.Active,
        [
            new("subdomain-mapper", "Subdomain Discovery"),
            new("whois-watchguard", "WHOIS Discovery"),
            new("historic-ip", "IP History", Home: "infrasight"),
            new("tech-stack", "Tech Fingerprint", Home: "infrasight"),
        ]),
        new("mailshield", "Mail Defense", "Email spoofing protection, mail transport security and BIMI brand records.", CatalogStatus.Active,
        [
            new("email-spoofing", "Email Spoofing"),
            new("mail-security", "Mail Security"),
            new("bimi-records", "BIMI Records"),
        ]),
        new("surfacewatch", "Surface Intelligence", "Exposed services, dead domains, certificates, WAF and admin exposure.", CatalogStatus.Active,
        [
            new("open-ports", "Port Exposure"),
            new("subdomain-takeover", "Dead Domain"),
            new("header-health", "Security Headers", CatalogStatus.Hidden), // moved into Vulnerability Radar › App Misconfiguration
            new("certpulse", "SSL Certificates"),
            new("waflyzer", "WAF Status"),
            new("admin-portal", "Admin Exposure", Home: "vulnintel"),
        ]),
        new("reputrac", "Threat Reputation", "IP and domain reputation.", CatalogStatus.Active,
        [
            new("ip-reputation", "IP Reputation"),
            new("domain-reputation", "Domain Reputation"),
        ]),
        new("vulnintel", "Vulnerability Radar", "Known vulnerabilities, vulnerable JavaScript libraries and application misconfigurations.", CatalogStatus.Active,
        [
            new("vulnerabilities", "Vulnerabilities"),
            new("library-scanner", "Vulnerable Libraries"),
            new("app-misconfig", "App Misconfiguration"),
        ]),
        new("darkweb", "Dark Web & Leaks", "Leaked credentials, cards and employee data.", CatalogStatus.ComingSoon,
        [
            new("customer-leaks", "Credential Leaks"),
            new("card-leak", "Card Leaks"),
            new("employee-leaks", "Employee Leaks"),
            new("third-party-leaks", "Third-Party Leaks", CatalogStatus.Hidden),
        ]),
        new("infrasight", "InfraSight", "Merged into Asset Radar (Tech Fingerprint and IP History).", CatalogStatus.Hidden, []),
        new("threatintel", "Threat Intelligence", "External threat intelligence feed.", CatalogStatus.Hidden,
        [
            new("threat-feed", "Threat Feed"),
        ]),
        new("supplychain", "Supply Chain", "Third-party and supplier risk.", CatalogStatus.Hidden, []),
    ];

    public static object[] Modules() =>
        ModuleData.Select((m, index) => (object)new
        {
            Id = SeedId.For($"module:{m.Code}"),
            m.Code,
            m.Name,
            m.Description,
            DisplayOrder = (index + 1) * 10,
            IconKey = m.Code,
            RouteKey = m.Code,
            m.Status,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        }).ToArray();

    /// <summary>"module/sub-module" path that a sub-module's seed IDs (row and columns) are derived from.</summary>
    private static string IdPath(Module module, Sub sub) => $"{sub.Home ?? module.Code}/{sub.Code}";

    public static object[] SubModules() =>
        ModuleData.SelectMany(m => m.SubModules.Select((s, index) => (object)new
        {
            Id = SeedId.For($"submodule:{IdPath(m, s).Replace('/', ':')}"),
            ModuleDefinitionId = SeedId.For($"module:{m.Code}"),
            s.Code,
            s.Name,
            DisplayOrder = (index + 1) * 10,
            RouteKey = s.Code,
            s.Status,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        })).ToArray();

    // ── Result table columns per sub-module (SRS FR-DYN-15) ─────────────────────────────
    // Key = row field and API sort/filter key. Same layout as frontend features/modules/view-specs.ts.

    /// <param name="Sortable">Override; by default every kind except <see cref="NotSortable"/> can be sorted.</param>
    /// <param name="Hidden">Kept in the data (search, CSV export, row details) but not shown as a table column.</param>
    private sealed record Col(string Key, string Header, ColumnKind Kind, bool Optional = false, bool? Sortable = null, bool Hidden = false);

    private static Col AlertId => new("id", "Alert ID", ColumnKind.Id);

    private static Col StatusCol => new("status", "Status", ColumnKind.Status);

    private static Col ActionsCol => new("actions", "Actions", ColumnKind.Actions);

    private static Col SeverityCol(string header = "Severity") => new("severity", header, ColumnKind.Severity);

    private static Col Detected(string header = "Date detected") => new("detected", header, ColumnKind.Date, Optional: true);

    private static Col[] Brand(string nameHeader, string platformHeader, params Col[] extra) =>
    [
        AlertId,
        new("name", nameHeader, ColumnKind.Text),
        new("platform", platformHeader, ColumnKind.Muted),
        .. extra,
        SeverityCol("Risk"),
        StatusCol,
        Detected("Detected"),
        ActionsCol,
    ];

    private static Col[] Leak(string subjectHeader) =>
    [
        new("id", "Leak ID", ColumnKind.Id),
        new("subject", subjectHeader, ColumnKind.Masked),
        new("secret", "Password / secret", ColumnKind.Masked),
        new("exposedData", "Exposed data", ColumnKind.Tags),
        Detected(),
        StatusCol,
        SeverityCol("Risk level"),
        ActionsCol,
    ];

    private static readonly Dictionary<string, Col[]> ColumnData = new()
    {
        ["assetscope/subdomain-mapper"] =
        [
            AlertId, new("subdomain", "Subdomain", ColumnKind.Domain), new("ip", "IP", ColumnKind.Mono),
            new("issuedBy", "Issued by", ColumnKind.Text, Optional: true, Hidden: true), // kept for export, not shown in the table
            new("state", "State", ColumnKind.Muted, Optional: true),
            SeverityCol(), StatusCol, Detected(), ActionsCol,
        ],
        ["assetscope/whois-watchguard"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain), new("registrar", "Registrar", ColumnKind.Text, Optional: true),
            new("registeredAt", "Registered date", ColumnKind.Date, Optional: true),
            new("location", "Location", ColumnKind.Muted, Optional: true, Sortable: false),
            new("expiresAt", "Expiry date", ColumnKind.Expiry), new("privacy", "WHOIS privacy", ColumnKind.Privacy, Optional: true),
            SeverityCol() with { Hidden = true }, StatusCol with { Hidden = true }, Detected(), ActionsCol, // no severity or status here
        ],
        ["surfacewatch/open-ports"] =
        [
            AlertId, new("asset", "Asset / IP", ColumnKind.Mono), new("hosts", "Domain", ColumnKind.Tags, Sortable: false),
            new("port", "Port", ColumnKind.MonoStrong, Sortable: false), new("service", "Service", ColumnKind.Text, Sortable: false),
            new("protocol", "Protocol", ColumnKind.Muted, Sortable: false, Hidden: true), // shown with the port (3306 / TCP)
            Detected(), StatusCol, SeverityCol("Risk level"), ActionsCol,
        ],
        ["surfacewatch/subdomain-takeover"] =
        [
            AlertId, new("subdomain", "Subdomain", ColumnKind.Domain), new("cname", "CNAME target", ColumnKind.Mono),
            new("provider", "Provider", ColumnKind.Text), new("state", "State", ColumnKind.Muted, Optional: true),
            StatusCol, SeverityCol(), Detected(), ActionsCol,
        ],
        ["surfacewatch/header-health"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain), new("header", "Header key", ColumnKind.Mono, Sortable: false),
            new("impact", "Impact", ColumnKind.LongText, Sortable: false, Hidden: true), StatusCol, SeverityCol(), Detected("Detected at"), ActionsCol,
        ],
        ["surfacewatch/certpulse"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain), new("ssl", "SSL", ColumnKind.Ssl, Sortable: false),
            new("issuer", "Issuer", ColumnKind.Text, Sortable: false), new("expiration", "Expiration", ColumnKind.Date, Sortable: false),
            new("daysLeft", "Days left", ColumnKind.Days, Sortable: false), StatusCol, ActionsCol,
        ],
        ["surfacewatch/waflyzer"] =
        [
            AlertId, new("asset", "Asset / IP", ColumnKind.Mono), new("waf", "WAF", ColumnKind.Text),
            new("vendor", "Vendor", ColumnKind.Muted), new("issue", "Issue", ColumnKind.LongText),
            StatusCol, SeverityCol(), Detected("Created at"), ActionsCol,
        ],
        ["mailshield/email-spoofing"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain),
            new("spoofStatus", "Spoofing status", ColumnKind.Verdict, Sortable: false),
            new("spf", "SPF", ColumnKind.Check, Sortable: false), new("dmarc", "DMARC", ColumnKind.Check, Sortable: false),
            new("dkim", "DKIM", ColumnKind.Check, Sortable: false),
            SeverityCol(), StatusCol, Detected(), ActionsCol,
        ],
        ["mailshield/mail-security"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain),
            new("mx", "MX", ColumnKind.Check, Sortable: false), new("mtaSts", "MTA-STS", ColumnKind.Check, Sortable: false),
            new("tlsRpt", "TLS-RPT", ColumnKind.Check, Sortable: false), new("starttls", "STARTTLS", ColumnKind.Check, Sortable: false),
            new("issue", "Issue", ColumnKind.Text, Optional: true, Sortable: false, Hidden: true),
            SeverityCol(), StatusCol, Detected(), ActionsCol,
        ],
        ["mailshield/bimi-records"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain),
            new("bimiVersion", "BIMI version", ColumnKind.Check, Sortable: false),
            new("logo", "Logo", ColumnKind.Mono, Optional: true, Sortable: false),
            new("certificate", "Certificate", ColumnKind.Mono, Optional: true, Sortable: false),
            SeverityCol(), StatusCol, Detected(), ActionsCol,
        ],
        ["infrasight/tech-stack"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain),
            new("technology", "Technologies", ColumnKind.Tags, Sortable: false),
            new("category", "Category", ColumnKind.Muted, Sortable: false),
            new("lifecycle", "Lifecycle", ColumnKind.Tags, Sortable: false), // 2 EOL · 3 Outdated · All supported
            new("versionState", "Version status", ColumnKind.Check, Optional: true, Sortable: false, Hidden: true),
            SeverityCol(), StatusCol, Detected(), ActionsCol,
        ],
        ["infrasight/historic-ip"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain),
            new("ip", "IP address", ColumnKind.Mono, Sortable: false),
            new("ipVersion", "IP version", ColumnKind.Text, Sortable: false, Hidden: true), // shown under the IP address
            new("asn", "ASN", ColumnKind.Mono, Sortable: false),
            new("provider", "Network", ColumnKind.Text, Sortable: false),
            new("location", "Location", ColumnKind.Text, Sortable: false), // the hosting country's flag
            new("changes", "Changes", ColumnKind.Text, Sortable: false), // IP and location changes recorded
            SeverityCol() with { Hidden = true }, StatusCol with { Hidden = true }, Detected(), ActionsCol, // no severity or status here
        ],
        ["vulnintel/vulnerabilities"] =
        [
            AlertId, new("ip", "Asset", ColumnKind.Mono), new("cve", "CVE ID", ColumnKind.MonoStrong),
            new("vendor", "Vendor", ColumnKind.Text, Sortable: false),
            new("description", "Description", ColumnKind.LongText, Hidden: true), new("epss", "EPSS", ColumnKind.Mono, Optional: true, Hidden: true),
            new("cvss", "CVSS", ColumnKind.MonoStrong, Hidden: true), SeverityCol(), StatusCol, Detected("Detected at"), ActionsCol,
        ],
        ["vulnintel/library-scanner"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain), new("library", "Library", ColumnKind.Text),
            new("version", "Version", ColumnKind.Mono), SeverityCol(), StatusCol, Detected("Detected at"), ActionsCol,
        ],
        // One row per web site and misconfiguration; the category is shown under the finding, the address in the row details.
        ["vulnintel/app-misconfig"] =
        [
            AlertId, new("domain", "Domain", ColumnKind.Domain), new("finding", "Finding", ColumnKind.Text, Sortable: false),
            new("category", "Category", ColumnKind.Muted, Sortable: false, Hidden: true),
            new("url", "Affected URL", ColumnKind.Mono, Sortable: false, Hidden: true),
            SeverityCol(), Detected("Detected at"), StatusCol, ActionsCol,
        ],
        ["vulnintel/admin-portal"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain), new("path", "Path", ColumnKind.Mono),
            SeverityCol(), StatusCol, Detected("Detected at"), ActionsCol,
        ],
        ["reputrac/ip-reputation"] =
        [
            AlertId, new("ip", "IP address", ColumnKind.Mono), new("score", "Reputation score", ColumnKind.Score),
            StatusCol, SeverityCol("Risk"), new("country", "Country", ColumnKind.Text, Optional: true), ActionsCol,
        ],
        ["reputrac/domain-reputation"] =
        [
            AlertId, new("domain", "Asset", ColumnKind.Domain), new("score", "Trust score", ColumnKind.Score),
            StatusCol, new("blacklists", "Blacklists", ColumnKind.Blacklist), new("ssl", "SSL status", ColumnKind.Ssl), ActionsCol,
        ],
        ["brandguard/social-presence"] = Brand("Profile name", "Platform"),
        ["brandguard/rogue-app-detection"] = Brand("Application", "Platform", new Col("indicators", "Threat indicators", ColumnKind.Tags, Optional: true)),
        // One row per registered look-alike; MX and Site are symbols, Location the hosting country's flag. The hidden
        // columns can be shown from the Columns menu.
        ["brandguard/domain-impersonation"] =
        [
            AlertId, new("domain", "Domain", ColumnKind.Domain, Sortable: false),
            new("ip", "IP address", ColumnKind.Mono, Sortable: false),
            new("similarity", "AI Score", ColumnKind.Score, Sortable: false),
            new("mx", "MX", ColumnKind.Indicator, Sortable: false),
            new("site", "Site", ColumnKind.Indicator, Sortable: false),
            new("location", "Location", ColumnKind.Text, Sortable: false), // the country's flag; its name in the tooltip
            new("registered", "Registered on", ColumnKind.Mono, Optional: true, Sortable: false, Hidden: true),
            new("technique", "Technique", ColumnKind.Muted, Optional: true, Sortable: false, Hidden: true),
            new("nameservers", "Name servers", ColumnKind.Muted, Optional: true, Sortable: false, Hidden: true),
            new("title", "Page title", ColumnKind.LongText, Optional: true, Sortable: false, Hidden: true),
            SeverityCol(), StatusCol, Detected("Detection date"), ActionsCol,
        ],
        ["brandguard/fake-website-detection"] = Brand("Website", "Site type"),
        ["brandguard/code-exposure"] = Brand("Repository", "Leak type"),
        ["brandguard/brand-visibility"] = Brand("Headline", "Source", new Col("sentiment", "Sentiment", ColumnKind.Muted)),
        ["brandguard/brandmention-radar"] = Brand("Source URL", "Channel", new Col("sentiment", "Sentiment", ColumnKind.Muted)),
        ["threatintel/threat-feed"] =
        [
            AlertId, new("indicator", "Indicator", ColumnKind.Mono), new("iocType", "Type", ColumnKind.Muted),
            new("feed", "Feed", ColumnKind.Text), SeverityCol(), StatusCol, Detected("First seen"), ActionsCol,
        ],
        ["darkweb/card-leak"] =
        [
            new("id", "Leak ID", ColumnKind.Id), new("card", "Card number", ColumnKind.Masked), new("cvv", "CVV", ColumnKind.Masked),
            new("details", "Details", ColumnKind.Muted), new("institution", "Financial institution", ColumnKind.Text),
            StatusCol, SeverityCol("Risk level"), ActionsCol,
        ],
        ["darkweb/customer-leaks"] = Leak("Customer identifier"),
        ["darkweb/employee-leaks"] = Leak("Employee account"),
        ["darkweb/third-party-leaks"] = Leak("Vendor / supplier"),
    };

    /// <summary>Kinds that cannot be sorted on (no stable order or not a stored value).</summary>
    private static readonly ColumnKind[] NotSortable =
        [ColumnKind.Actions, ColumnKind.Tags, ColumnKind.Masked, ColumnKind.Record, ColumnKind.LongText];

    /// <summary>
    /// Same ending for every results table in the tool: … | Severity | Status | Date detected | Actions. A table's own
    /// header wording (e.g. "Risk level", "Detected at") is kept; a missing severity or date column is added.
    /// </summary>
    private static Col[] WithStandardEnd(Col[] columns)
    {
        string[] endKeys = ["severity", "status", "detected", "actions"];
        var severity = columns.FirstOrDefault(c => c.Key == "severity") ?? SeverityCol();
        var status = columns.FirstOrDefault(c => c.Key == "status") ?? StatusCol; // a sub-module may hide it
        var detected = columns.FirstOrDefault(c => c.Key == "detected") ?? Detected();
        return [.. columns.Where(c => !endKeys.Contains(c.Key)), severity, status, detected, ActionsCol];
    }

    /// <summary>Every column seed row; sub-modules without an entry get no columns (generic table).</summary>
    public static object[] Columns()
    {
        // Keys are the sub-modules' ID paths (where they were first seeded), so moving a sub-module keeps its columns.
        var subModulePaths = ModuleData
            .SelectMany(m => m.SubModules.Select(s => IdPath(m, s)))
            .ToHashSet(StringComparer.Ordinal);

        var unknown = ColumnData.Keys.Where(k => !subModulePaths.Contains(k)).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException($"Column seed refers to unknown sub-modules: {string.Join(", ", unknown)}");
        }

        return ColumnData.SelectMany(entry =>
        {
            var parts = entry.Key.Split('/');
            var subModuleId = SeedId.For($"submodule:{parts[0]}:{parts[1]}");
            return WithStandardEnd(entry.Value).Select((c, index) => (object)new
            {
                Id = SeedId.For($"column:{entry.Key}:{c.Key}"),
                SubModuleDefinitionId = subModuleId,
                c.Key,
                c.Header,
                c.Kind,
                DisplayOrder = (index + 1) * 10,
                IsOptional = c.Optional,
                IsSortable = c.Sortable ?? !NotSortable.Contains(c.Kind),
                IsVisible = !c.Hidden,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            });
        }).ToArray();
    }

    public static object[] IdentifierTypes() =>
        new (string Code, string Name, string Rule)[]
        {
            ("domain", "Domain", "domain"),
            ("subdomain", "Subdomain", "domain"),
            ("ip-address", "IP Address", "public-ip"),
            ("android-app-url", "Android App URL", "https-url:play.google.com"),
            ("ios-app-url", "iOS App URL", "https-url:apps.apple.com"),
            ("social-media-url", "Social Media URL", "https-url"),
            ("vip-email", "VIP Email ID", "email"),
            ("keyword", "Keyword", "keyword"),
            ("bin-number", "BIN Number", "bin"),
        }
        .Select((t, index) => (object)new
        {
            Id = SeedId.For($"identifier-type:{t.Code}"),
            t.Code,
            t.Name,
            ValidationRule = t.Rule,
            DisplayOrder = (index + 1) * 10,
            IsActive = true,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        }).ToArray();

    /// <summary>Permission catalogue from the SRS 2.2 matrix. Role → permission mapping is seeded in Phase B.</summary>
    public static object[] Permissions() =>
        new (string Code, string Name, string Category)[]
        {
            ("admin.panel.access", "Access the Super Admin Panel", "platform"),
            ("platform.activity.view", "View platform-wide activity, scans and costs", "platform"),
            ("platform.settings.manage", "Manage platform settings and catalogues", "platform"),
            ("organizations.manage", "Create, edit and suspend organisations", "tenancy"),
            ("organizations.switch", "Switch between organisations", "tenancy"),
            ("subscriptions.manage", "Manage plans, subscriptions and module access", "tenancy"),
            ("users.org-admin.create", "Create Org Admins", "users"),
            ("users.analyst.create", "Create Security Analysts", "users"),
            ("users.manage", "Suspend users and change roles", "users"),
            ("watchlist.view", "View the Watch List", "scope"),
            ("watchlist.manage", "Add, pause and remove Watch List identifiers", "scope"),
            ("identifiers.verify", "Approve or reject identifiers", "scope"),
            ("scans.start", "Start scans on verified identifiers", "scanning"),
            ("findings.view", "View dashboard, modules and findings", "findings"),
            ("findings.status.change", "Change finding status", "findings"),
            ("findings.comment", "Comment on findings", "findings"),
            ("findings.assign", "Assign findings", "findings"),
            ("findings.sensitive.reveal", "Reveal masked sensitive values", "findings"),
            ("takedowns.create", "Create takedown requests", "operations"),
            ("poa.upload", "Upload Power of Attorney", "operations"),
            ("reports.generate", "Generate and export reports", "operations"),
            ("audit.view", "View the organisation audit log", "operations"),
            ("settings.organization.manage", "Manage organisation settings", "operations"),
        }
        .Select(p => (object)new
        {
            Id = SeedId.For($"permission:{p.Code}"),
            p.Code,
            p.Name,
            p.Category,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        }).ToArray();

    /// <summary>Role → permission mapping (SRS 2.2 matrix, FR-ROLE-07) from the Application's default matrix.</summary>
    public static object[] RolePermissions() =>
        RoleMatrix.DefaultMatrix
            .SelectMany(entry => entry.Value.Select(code => (Role: entry.Key, Code: code)))
            .Select(p => (object)new
            {
                Id = SeedId.For($"role-permission:{p.Role}:{p.Code}"),
                p.Role,
                PermissionCode = p.Code,
                CreatedAt = SeededAt,
                UpdatedAt = SeededAt,
            }).ToArray();

    public static object[] PlatformSettings() =>
        new (string Key, string Value, SettingValueType Type, string Description)[]
        {
            ("invitation.expiry-hours", "24", SettingValueType.Integer, "Hours before an invitation's temporary password expires (1–72)."),
            ("subscription.trial-days", "15", SettingValueType.Integer, "Length of the free trial in days."),
            ("app.default-time-zone", "Asia/Kolkata", SettingValueType.String, "Time zone used to display dates."),
            ("security.mfa-required-for-super-admin", "true", SettingValueType.Boolean, "Super Admins must use MFA (cannot be disabled in production)."),
            ("scanning.enabled", "true", SettingValueType.Boolean, "Platform kill switch: false stops every scan at once (queued scans are skipped, running scans stop at the next target)."),
            ("scanning.daily-manual-limit", "10", SettingValueType.Integer, "Manual scans allowed per organisation and module per day (1-100)."),
        }
        .Select(s => (object)new
        {
            Id = SeedId.For($"setting:{s.Key}"),
            s.Key,
            s.Value,
            ValueType = s.Type,
            s.Description,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        }).ToArray();

    public static object[] FeatureFlags() =>
        new (string Key, string Description)[]
        {
            ("webhooks", "Outbound webhooks (Phase H)."),
            ("reports.scheduled", "Scheduled email reports (Phase H)."),
            ("support-tickets", "Support Tickets page (Phase J)."),
        }
        .Select(f => (object)new
        {
            Id = SeedId.For($"feature:{f.Key}"),
            f.Key,
            IsEnabled = false,
            f.Description,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        }).ToArray();
}