using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SolvoSky.Easm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Modules regrouped and renamed (codes unchanged, CatalogSeed): Brand Defense, Asset Radar, Mail Defense, Surface
    /// Intelligence, Threat Reputation, Vulnerability Radar, Dark Web &amp; Leaks (Coming soon, last). InfraSight is merged
    /// into Asset Radar (Tech Fingerprint, IP History) and kept Hidden with no sub-modules; Admin Portal moves from
    /// VulnIntel to Surface Intelligence (Admin Exposure). Existing findings, scans and Alert IDs follow, and plans that
    /// had InfraSight / VulnIntel get Asset Radar / Surface Intelligence. Nothing is deleted. Hand-written data migration
    /// (the model snapshot holds the same catalogue values), therefore no Designer file. Down restores the catalogue,
    /// the Alert IDs and the moved rows; full Asset Radar scans run after Up stay under Asset Radar.
    /// </summary>
    [DbContext(typeof(EasmDbContext))]
    [Migration("20261231000014_ModuleRegrouping")]
    public partial class ModuleRegrouping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Shown names, order and status of the modules and sub-modules (codes unchanged); move the three sub-modules.
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions AS m
                   SET name = v.name, description = v.description, display_order = v.display_order, status = v.status
                  FROM (VALUES
                        ('brandguard', 'Brand Defense', 'Brand impersonation, rogue apps, code exposure and brand mentions.', 10, 'ComingSoon'),
                        ('assetscope', 'Asset Radar', 'Subdomain discovery, domain registration, IP history and technology fingerprints.', 20, 'Active'),
                        ('mailshield', 'Mail Defense', 'Email spoofing protection, mail transport security and BIMI brand records.', 30, 'Active'),
                        ('surfacewatch', 'Surface Intelligence', 'Exposed services, dead domains, security headers, certificates, WAF and admin exposure.', 40, 'Active'),
                        ('reputrac', 'Threat Reputation', 'IP and domain reputation.', 50, 'Active'),
                        ('vulnintel', 'Vulnerability Radar', 'Known vulnerabilities and vulnerable JavaScript libraries.', 60, 'Active'),
                        ('darkweb', 'Dark Web & Leaks', 'Leaked credentials, cards and employee data.', 70, 'ComingSoon'),
                        ('infrasight', 'InfraSight', 'Merged into Asset Radar (Tech Fingerprint and IP History).', 80, 'Hidden'),
                        ('threatintel', 'Threat Intelligence', 'External threat intelligence feed.', 90, 'Hidden'),
                        ('supplychain', 'Supply Chain', 'Third-party and supplier risk.', 100, 'Hidden')
                       ) AS v(code, name, description, display_order, status)
                 WHERE m.code = v.code;

                UPDATE catalog.sub_module_definitions AS s
                   SET module_definition_id = m.id, name = v.name, display_order = v.display_order, status = v.status
                  FROM (VALUES
                        ('social-presence', 'brandguard', 'Social Surveillance', 10, 'Active'),
                        ('rogue-app-detection', 'brandguard', 'Rogue Apps', 20, 'Active'),
                        ('domain-impersonation', 'brandguard', 'Domain Impersonation', 30, 'Active'),
                        ('fake-website-detection', 'brandguard', 'Web Impersonation', 40, 'Active'),
                        ('code-exposure', 'brandguard', 'Code Exposure', 50, 'Active'),
                        ('brandmention-radar', 'brandguard', 'Brand Mentions', 60, 'Active'),
                        ('brand-visibility', 'brandguard', 'Brand Visibility', 70, 'Hidden'),
                        ('subdomain-mapper', 'assetscope', 'Subdomain Discovery', 10, 'Active'),
                        ('whois-watchguard', 'assetscope', 'WHOIS Discovery', 20, 'Active'),
                        ('historic-ip', 'assetscope', 'IP History', 30, 'Active'),
                        ('tech-stack', 'assetscope', 'Tech Fingerprint', 40, 'Active'),
                        ('email-spoofing', 'mailshield', 'Email Spoofing', 10, 'Active'),
                        ('mail-security', 'mailshield', 'Mail Security', 20, 'Active'),
                        ('bimi-records', 'mailshield', 'BIMI Records', 30, 'Active'),
                        ('open-ports', 'surfacewatch', 'Port Exposure', 10, 'Active'),
                        ('subdomain-takeover', 'surfacewatch', 'Dead Domain', 20, 'Active'),
                        ('header-health', 'surfacewatch', 'Security Headers', 30, 'Active'),
                        ('certpulse', 'surfacewatch', 'SSL Certificates', 40, 'Active'),
                        ('waflyzer', 'surfacewatch', 'WAF Status', 50, 'Active'),
                        ('admin-portal', 'surfacewatch', 'Admin Exposure', 60, 'Active'),
                        ('ip-reputation', 'reputrac', 'IP Reputation', 10, 'Active'),
                        ('domain-reputation', 'reputrac', 'Domain Reputation', 20, 'Active'),
                        ('vulnerabilities', 'vulnintel', 'Vulnerabilities', 10, 'Active'),
                        ('library-scanner', 'vulnintel', 'Vulnerable Libraries', 20, 'Active'),
                        ('customer-leaks', 'darkweb', 'Credential Leaks', 10, 'Active'),
                        ('card-leak', 'darkweb', 'Card Leaks', 20, 'Active'),
                        ('employee-leaks', 'darkweb', 'Employee Leaks', 30, 'Active'),
                        ('third-party-leaks', 'darkweb', 'Third-Party Leaks', 40, 'Hidden'),
                        ('threat-feed', 'threatintel', 'Threat Feed', 10, 'Active')
                       ) AS v(code, module_code, name, display_order, status)
                  JOIN catalog.module_definitions AS m ON m.code = v.module_code
                 WHERE s.code = v.code;
                """);

            // 2. Findings and scans of the moved sub-modules follow them (InfraSight → Asset Radar, Admin Portal →
            //    Surface Intelligence). The fingerprints keep the former module (ScanModules.FingerprintModule).
            migrationBuilder.Sql("""
                UPDATE results.findings SET module_code = 'assetscope' WHERE module_code = 'infrasight';
                UPDATE results.findings SET module_code = 'surfacewatch'
                 WHERE module_code = 'vulnintel' AND sub_module_code = 'admin-portal';

                -- One queued scan per organisation and module (ux_scans_one_queued_per_module): a queued scan that would
                -- clash with one already queued in its new module is cancelled (that one covers it).
                UPDATE scanning.scans AS s SET status = 'Cancelled', finished_at = now(), updated_at = now()
                 WHERE s.status = 'Queued' AND s.module_code = 'infrasight'
                   AND EXISTS (SELECT 1 FROM scanning.scans AS q
                                WHERE q.organization_id = s.organization_id AND q.module_code = 'assetscope' AND q.status = 'Queued');
                -- One queued scan per organisation and module (ux_scans_one_queued_per_module): a queued scan that would
                -- clash with one already queued in its new module is cancelled (that one covers it).
                UPDATE scanning.scans AS s SET status = 'Cancelled', finished_at = now(), updated_at = now()
                 WHERE s.status = 'Queued' AND s.module_code = 'vulnintel' AND s.sub_module_code = 'admin-portal'
                   AND EXISTS (SELECT 1 FROM scanning.scans AS q
                                WHERE q.organization_id = s.organization_id AND q.module_code = 'surfacewatch' AND q.status = 'Queued');

                UPDATE scanning.scans SET module_code = 'assetscope' WHERE module_code = 'infrasight';
                UPDATE scanning.scans SET module_code = 'surfacewatch'
                 WHERE module_code = 'vulnintel' AND sub_module_code = 'admin-portal';

                -- The InfraSight scan mode becomes the Asset Radar one where Asset Radar has none yet.
                UPDATE scanning.module_scan_settings AS s SET module_code = 'assetscope'
                 WHERE s.module_code = 'infrasight'
                   AND NOT EXISTS (SELECT 1 FROM scanning.module_scan_settings AS a
                                    WHERE a.organization_id = s.organization_id AND a.module_code = 'assetscope');
                """);

            // 3. New Alert ID prefixes (date and number kept): AS-SD-2612-0001 → AR-SD-2612-0001. Old and new prefixes
            //    never overlap, so the unique (organisation, reference) index cannot clash.
            migrationBuilder.Sql("""
                UPDATE results.findings AS f
                   SET reference = v.new_prefix || substr(f.reference, length(v.old_prefix) + 1)
                  FROM (VALUES
                        ('subdomain-mapper', 'AS-SD', 'AR-SD'),
                        ('whois-watchguard', 'AS-WH', 'AR-WD'),
                        ('historic-ip', 'IS-HI', 'AR-IH'),
                        ('tech-stack', 'IS-TS', 'AR-TF'),
                        ('email-spoofing', 'ES-SP', 'MD-ES'),
                        ('mail-security', 'ES-MS', 'MD-MS'),
                        ('bimi-records', 'ES-BI', 'MD-BI'),
                        ('open-ports', 'SW-OP', 'SI-PE'),
                        ('subdomain-takeover', 'SW-TK', 'SI-DD'),
                        ('header-health', 'SW-HH', 'SI-SH'),
                        ('certpulse', 'SW-CP', 'SI-SC'),
                        ('waflyzer', 'SW-WF', 'SI-WS'),
                        ('admin-portal', 'VI-AP', 'SI-AE'),
                        ('ip-reputation', 'RT-IP', 'TR-IP'),
                        ('domain-reputation', 'RT-DM', 'TR-DR'),
                        ('vulnerabilities', 'VI-CV', 'VR-VU'),
                        ('library-scanner', 'VI-LB', 'VR-VL')
                       ) AS v(sub_module_code, old_prefix, new_prefix)
                 WHERE f.sub_module_code = v.sub_module_code
                   AND f.reference LIKE v.old_prefix || '-%';
                """);

            // 4. Plans: InfraSight is part of Asset Radar, Admin Portal part of Surface Intelligence.
            migrationBuilder.Sql("""
                UPDATE tenancy.organizations SET modules = array_append(modules, 'assetscope')
                 WHERE 'infrasight' = ANY (modules) AND NOT ('assetscope' = ANY (modules));
                UPDATE tenancy.organizations SET modules = array_append(modules, 'surfacewatch')
                 WHERE 'vulnintel' = ANY (modules) AND NOT ('surfacewatch' = ANY (modules));
                UPDATE tenancy.organizations SET modules = array_remove(modules, 'infrasight')
                 WHERE 'infrasight' = ANY (modules);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE catalog.module_definitions AS m
                   SET name = v.name, description = v.description, display_order = v.display_order, status = v.status
                  FROM (VALUES
                        ('assetscope', 'AssetScope', 'Discovery of subdomains and domain registration data.', 20, 'Active'),
                        ('surfacewatch', 'SurfaceWatch', 'Exposed services, certificates and web security configuration.', 50, 'Active'),
                        ('mailshield', 'Email Security', 'Email spoofing protection, mail transport security and BIMI brand records.', 30, 'Active'),
                        ('infrasight', 'InfraSight', 'Technology stack and hosting history.', 40, 'Active'),
                        ('vulnintel', 'VulnIntel', 'Known vulnerabilities and exposed admin portals.', 70, 'Active'),
                        ('reputrac', 'RepuTrac', 'IP and domain reputation.', 60, 'Active'),
                        ('brandguard', 'BrandGuard', 'Brand impersonation, rogue apps and code exposure.', 10, 'ComingSoon'),
                        ('threatintel', 'Threat Intelligence', 'External threat intelligence feed.', 90, 'Hidden'),
                        ('supplychain', 'Supply Chain', 'Third-party and supplier risk.', 100, 'Hidden'),
                        ('darkweb', 'Dark Web', 'Leaked cards, customer, employee and third-party data.', 80, 'Hidden')
                       ) AS v(code, name, description, display_order, status)
                 WHERE m.code = v.code;

                UPDATE catalog.sub_module_definitions AS s
                   SET module_definition_id = m.id, name = v.name, display_order = v.display_order, status = v.status
                  FROM (VALUES
                        ('subdomain-mapper', 'assetscope', 'Subdomain Mapper', 10, 'Active'),
                        ('whois-watchguard', 'assetscope', 'WHOIS WatchGuard', 20, 'Active'),
                        ('open-ports', 'surfacewatch', 'Open Ports', 10, 'Active'),
                        ('subdomain-takeover', 'surfacewatch', 'Subdomain Takeover', 20, 'Active'),
                        ('header-health', 'surfacewatch', 'Header Health', 30, 'Active'),
                        ('certpulse', 'surfacewatch', 'CertPulse', 40, 'Active'),
                        ('waflyzer', 'surfacewatch', 'WAFlyzer', 50, 'Active'),
                        ('email-spoofing', 'mailshield', 'Email Spoofing', 10, 'Active'),
                        ('mail-security', 'mailshield', 'Mail Security', 20, 'Active'),
                        ('bimi-records', 'mailshield', 'BIMI Records', 30, 'Active'),
                        ('tech-stack', 'infrasight', 'Tech Stack', 10, 'Active'),
                        ('historic-ip', 'infrasight', 'IP Tracking', 20, 'Active'),
                        ('vulnerabilities', 'vulnintel', 'Vulnerabilities', 10, 'Active'),
                        ('library-scanner', 'vulnintel', 'Library Scanner', 20, 'Active'),
                        ('admin-portal', 'vulnintel', 'Admin Portal', 30, 'Active'),
                        ('ip-reputation', 'reputrac', 'IP Reputation', 10, 'Active'),
                        ('domain-reputation', 'reputrac', 'Domain Reputation', 20, 'Active'),
                        ('social-presence', 'brandguard', 'Social Presence', 10, 'Active'),
                        ('rogue-app-detection', 'brandguard', 'Rogue App Detection', 20, 'Active'),
                        ('domain-impersonation', 'brandguard', 'Domain Impersonation', 30, 'Active'),
                        ('fake-website-detection', 'brandguard', 'Fake Website Detection', 40, 'Active'),
                        ('code-exposure', 'brandguard', 'Code Exposure', 50, 'Active'),
                        ('brand-visibility', 'brandguard', 'Brand Visibility', 60, 'Active'),
                        ('brandmention-radar', 'brandguard', 'BrandMention Radar', 70, 'Active'),
                        ('threat-feed', 'threatintel', 'Threat Feed', 10, 'Active'),
                        ('card-leak', 'darkweb', 'Card Leak', 10, 'Active'),
                        ('customer-leaks', 'darkweb', 'Customer Leaks', 20, 'Active'),
                        ('employee-leaks', 'darkweb', 'Employee Leaks', 30, 'Active'),
                        ('third-party-leaks', 'darkweb', 'Third-Party Leaks', 40, 'Active')
                       ) AS v(code, module_code, name, display_order, status)
                  JOIN catalog.module_definitions AS m ON m.code = v.module_code
                 WHERE s.code = v.code;
                """);

            migrationBuilder.Sql("""
                UPDATE results.findings AS f
                   SET reference = v.new_prefix || substr(f.reference, length(v.old_prefix) + 1)
                  FROM (VALUES
                        ('subdomain-mapper', 'AR-SD', 'AS-SD'),
                        ('whois-watchguard', 'AR-WD', 'AS-WH'),
                        ('historic-ip', 'AR-IH', 'IS-HI'),
                        ('tech-stack', 'AR-TF', 'IS-TS'),
                        ('email-spoofing', 'MD-ES', 'ES-SP'),
                        ('mail-security', 'MD-MS', 'ES-MS'),
                        ('bimi-records', 'MD-BI', 'ES-BI'),
                        ('open-ports', 'SI-PE', 'SW-OP'),
                        ('subdomain-takeover', 'SI-DD', 'SW-TK'),
                        ('header-health', 'SI-SH', 'SW-HH'),
                        ('certpulse', 'SI-SC', 'SW-CP'),
                        ('waflyzer', 'SI-WS', 'SW-WF'),
                        ('admin-portal', 'SI-AE', 'VI-AP'),
                        ('ip-reputation', 'TR-IP', 'RT-IP'),
                        ('domain-reputation', 'TR-DR', 'RT-DM'),
                        ('vulnerabilities', 'VR-VU', 'VI-CV'),
                        ('library-scanner', 'VR-VL', 'VI-LB')
                       ) AS v(sub_module_code, old_prefix, new_prefix)
                 WHERE f.sub_module_code = v.sub_module_code
                   AND f.reference LIKE v.old_prefix || '-%';
                """);

            // Plans that have Asset Radar get InfraSight back (the modules granted in Up are kept: no access is removed).
            migrationBuilder.Sql("""
                UPDATE tenancy.organizations SET modules = array_append(modules, 'infrasight')
                 WHERE 'assetscope' = ANY (modules) AND NOT ('infrasight' = ANY (modules));

                UPDATE results.findings SET module_code = 'infrasight'
                 WHERE module_code = 'assetscope' AND sub_module_code IN ('tech-stack', 'historic-ip');
                UPDATE results.findings SET module_code = 'vulnintel'
                 WHERE module_code = 'surfacewatch' AND sub_module_code = 'admin-portal';

                -- One queued scan per organisation and module (ux_scans_one_queued_per_module): a queued scan that would
                -- clash with one already queued in its new module is cancelled (that one covers it).
                UPDATE scanning.scans AS s SET status = 'Cancelled', finished_at = now(), updated_at = now()
                 WHERE s.status = 'Queued' AND s.module_code = 'assetscope' AND s.sub_module_code IN ('tech-stack', 'historic-ip')
                   AND EXISTS (SELECT 1 FROM scanning.scans AS q
                                WHERE q.organization_id = s.organization_id AND q.module_code = 'infrasight' AND q.status = 'Queued');
                -- One queued scan per organisation and module (ux_scans_one_queued_per_module): a queued scan that would
                -- clash with one already queued in its new module is cancelled (that one covers it).
                UPDATE scanning.scans AS s SET status = 'Cancelled', finished_at = now(), updated_at = now()
                 WHERE s.status = 'Queued' AND s.module_code = 'surfacewatch' AND s.sub_module_code = 'admin-portal'
                   AND EXISTS (SELECT 1 FROM scanning.scans AS q
                                WHERE q.organization_id = s.organization_id AND q.module_code = 'vulnintel' AND q.status = 'Queued');

                UPDATE scanning.scans SET module_code = 'infrasight'
                 WHERE module_code = 'assetscope' AND sub_module_code IN ('tech-stack', 'historic-ip');
                UPDATE scanning.scans SET module_code = 'vulnintel'
                 WHERE module_code = 'surfacewatch' AND sub_module_code = 'admin-portal';
                """);
        }
    }
}