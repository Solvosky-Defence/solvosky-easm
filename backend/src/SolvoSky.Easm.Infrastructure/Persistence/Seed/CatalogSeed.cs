using System.Security.Cryptography;
using System.Text;
using SolvoSky.Easm.Domain.Catalog;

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
/// Release status follows SRS 10: MVP modules Active, later modules ComingSoon, Dark Web Hidden.
/// </summary>
internal static class CatalogSeed
{
    private static readonly DateTimeOffset SeededAt = new(2026, 11, 28, 0, 0, 0, TimeSpan.Zero);

    private sealed record Sub(string Code, string Name, CatalogStatus Status = CatalogStatus.Active);

    private sealed record Module(string Code, string Name, string Description, CatalogStatus Status, Sub[] SubModules);

    private static readonly Module[] ModuleData =
    [
        new("assetscope", "AssetScope", "Discovery of subdomains and domain registration data.", CatalogStatus.Active,
        [
            new("subdomain-mapper", "Subdomain Mapper"),
            new("whois-watchguard", "WHOIS WatchGuard"),
        ]),
        new("surfacewatch", "SurfaceWatch", "Exposed services, certificates and web security configuration.", CatalogStatus.Active,
        [
            new("open-ports", "Open Ports"),
            new("subdomain-takeover", "Subdomain Takeover"),
            new("header-health", "Header Health"),
            new("certpulse", "CertPulse"),
            new("waflyzer", "WAFlyzer"),
        ]),
        new("mailshield", "MailShield", "Email authentication and mail server health.", CatalogStatus.Active,
        [
            new("spf", "SPF"),
            new("dkim", "DKIM"),
            new("dmarc", "DMARC Validation"),
            new("mail-server-health", "Mail Server Health"),
            new("dmarc-reports", "DMARC Reports", CatalogStatus.ComingSoon),
        ]),
        new("infrasight", "InfraSight", "Technology stack and hosting history.", CatalogStatus.Active,
        [
            new("tech-stack", "Tech Stack"),
            new("historic-ip", "Historic IP", CatalogStatus.ComingSoon),
        ]),
        new("vulnintel", "VulnIntel", "Known vulnerabilities and exposed admin portals.", CatalogStatus.ComingSoon,
        [
            new("vulnerabilities", "Vulnerabilities"),
            new("library-scanner", "Library Scanner"),
            new("admin-portal", "Admin Portal"),
        ]),
        new("reputrac", "RepuTrac", "IP and domain reputation.", CatalogStatus.ComingSoon,
        [
            new("ip-reputation", "IP Reputation"),
            new("domain-reputation", "Domain Reputation"),
        ]),
        new("brandguard", "BrandGuard", "Brand impersonation, rogue apps and code exposure.", CatalogStatus.ComingSoon,
        [
            new("social-presence", "Social Presence"),
            new("rogue-app-detection", "Rogue App Detection"),
            new("domain-impersonation", "Domain Impersonation"),
            new("fake-website-detection", "Fake Website Detection"),
            new("code-exposure", "Code Exposure"),
            new("brand-visibility", "Brand Visibility"),
            new("brandmention-radar", "BrandMention Radar"),
        ]),
        new("threatintel", "Threat Intelligence", "External threat intelligence feed.", CatalogStatus.ComingSoon,
        [
            new("threat-feed", "Threat Feed"),
        ]),
        new("supplychain", "Supply Chain", "Third-party and supplier risk.", CatalogStatus.ComingSoon, []),
        new("darkweb", "Dark Web", "Leaked cards, customer, employee and third-party data.", CatalogStatus.Hidden,
        [
            new("card-leak", "Card Leak"),
            new("customer-leaks", "Customer Leaks"),
            new("employee-leaks", "Employee Leaks"),
            new("third-party-leaks", "Third-Party Leaks"),
        ]),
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

    public static object[] SubModules() =>
        ModuleData.SelectMany(m => m.SubModules.Select((s, index) => (object)new
        {
            Id = SeedId.For($"submodule:{m.Code}:{s.Code}"),
            ModuleDefinitionId = SeedId.For($"module:{m.Code}"),
            s.Code,
            s.Name,
            DisplayOrder = (index + 1) * 10,
            RouteKey = s.Code,
            s.Status,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        })).ToArray();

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

    public static object[] PlatformSettings() =>
        new (string Key, string Value, SettingValueType Type, string Description)[]
        {
            ("invitation.expiry-hours", "72", SettingValueType.Integer, "Hours before an invitation's temporary password expires."),
            ("subscription.trial-days", "15", SettingValueType.Integer, "Length of the free trial in days."),
            ("app.default-time-zone", "Asia/Kolkata", SettingValueType.String, "Time zone used to display dates."),
            ("security.mfa-required-for-super-admin", "true", SettingValueType.Boolean, "Super Admins must use MFA (cannot be disabled in production)."),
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
