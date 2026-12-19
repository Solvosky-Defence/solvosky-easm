import type { ColumnDefinition } from '../catalog/api'
import { CELL_KINDS } from './types'
import type { CellKind, ColumnSpec, KpiSpec, ModuleViewSpec } from './types'

/*
  Page layout for every module sub-page: summary cards, charts and the results table with its columns.
  Layout follows the Threat360 reference; wording follows our SRS.

  Phase F: the API returns column metadata per sub-module (SRS FR-DYN-15). These specs stay as the
  default layout and the API overrides labels / visibility, so pages never break if metadata is missing.
*/

const col = (key: string, header: string, kind: CellKind, optional = false): ColumnSpec => ({
  key,
  header,
  kind,
  optional,
})

const alertId = col('id', 'Alert ID', 'id')
const status = col('status', 'Status', 'status')
const severity = (header = 'Severity') => col('severity', header, 'severity')
const detected = (header = 'Date detected') => col('detected', header, 'date', true)
const actions = col('actions', 'Actions', 'actions')

const total = (label: string, hint?: string): KpiSpec => ({
  label,
  hint,
  accent: 'primary',
  measure: { type: 'count' },
})
const critical = (label: string, hint?: string): KpiSpec => ({
  label,
  hint,
  accent: 'critical',
  measure: { type: 'severity', values: ['critical'] },
})
const criticalHigh = (label: string, hint?: string): KpiSpec => ({
  label,
  hint,
  accent: 'high',
  measure: { type: 'severity', values: ['critical', 'high'] },
})
const fixed = (label = 'Fixed', hint = 'Resolved by your team'): KpiSpec => ({
  label,
  hint,
  accent: 'emerald',
  measure: { type: 'status', values: ['Fixed'] },
})
const distinct = (
  label: string,
  key: string,
  hint?: string,
  accent: KpiSpec['accent'] = 'cyan',
): KpiSpec => ({
  label,
  hint,
  accent,
  measure: { type: 'distinct', key },
})
const where = (
  label: string,
  key: string,
  equals: string,
  accent: KpiSpec['accent'],
  hint?: string,
): KpiSpec => ({ label, hint, accent, measure: { type: 'where', key, equals } })

const timeline = (title: string, subtitle: string) => ({
  title,
  subtitle,
  kind: 'line' as const,
  groupBy: 'detected',
})

const bySeverity = (subtitle: string) => ({
  title: 'Risk Distribution',
  subtitle,
  kind: 'donut' as const,
  groupBy: 'severity',
})

export const moduleViews: Record<string, ModuleViewSpec> = {
  // ─────────────────── Asset Radar (code "assetscope") ───────────────────
  'assetscope/subdomain-mapper': {
    idPrefix: 'AR-SD',
    kpis: [
      total('Total subdomains', 'Discovered for your domains'),
      criticalHigh('Vulnerable', 'High or critical exposure'),
      where('New assets', 'state', 'New', 'cyan', 'Found in the last scan'),
      where('Active', 'state', 'Active', 'emerald', 'Resolving and reachable'),
    ],
    charts: [
      {
        title: 'Status Distribution',
        subtitle: 'Triage state across all findings',
        kind: 'donut',
        groupBy: 'status',
      },
      timeline('Activity Timeline', 'Subdomains discovered per day'),
    ],
    table: {
      title: 'Subdomain Inventory',
      subtitle: 'All running subdomains of your verified domains',
      searchPlaceholder: 'Search subdomains…',
      columns: [
        alertId,
        { ...col('subdomain', 'Subdomain', 'domain'), subKey: 'parentDomain' },
        col('ip', 'IP', 'mono'),
        { ...col('state', 'State', 'muted', true), look: 'liveState' },
        severity(),
        status,
        detected(),
        actions,
      ],
    },
  },
  'assetscope/whois-watchguard': {
    idPrefix: 'AR-WD',
    kpis: [
      total('Monitored domains', 'Registration records tracked'),
      where('Expiring < 30 days', 'expiryBand', 'Critical (<30d)', 'critical', 'Renew now'),
      where('Privacy disabled', 'privacy', 'Disabled', 'high', 'Registrant details public'),
      distinct('Registrars', 'registrar', 'Different registrars in use'),
    ],
    charts: [
      {
        title: 'Expiry Status',
        subtitle: 'Renewal windows across monitored domains',
        kind: 'donut',
        groupBy: 'expiryBand',
      },
      {
        title: 'Registrar Distribution',
        subtitle: 'Domains per registrar',
        kind: 'bar',
        groupBy: 'registrar',
      },
    ],
    table: {
      title: 'Domain Registry Inventory',
      subtitle: 'Ownership changes, expiry dates and WHOIS privacy status',
      searchPlaceholder: 'Search asset…',
      omitEnd: ['severity', 'status'], // no Severity or Status columns here
      columns: [
        alertId,
        col('domain', 'Asset', 'domain'),
        col('registrar', 'Registrar', 'text', true),
        col('registeredAt', 'Registered date', 'date', true),
        { ...col('location', 'Location', 'muted', true), look: 'flag', sortable: false }, // country flag; city in the tooltip
        col('expiresAt', 'Expiry date', 'expiry'),
        col('privacy', 'WHOIS privacy', 'privacy', true),
        detected(),
        actions,
      ],
    },
  },

  // ─────────────── Surface Intelligence (code "surfacewatch") ───────────────
  // Open Ports: one row per IP address and open TCP port; the Domain column lists the host names on that IP.
  'surfacewatch/open-ports': {
    idPrefix: 'SI-PE',
    kpis: [
      total('Open ports', 'Exposed TCP services'),
      criticalHigh('Risky ports', 'Should not be public'),
      where('Common services', 'serviceClass', 'Common', 'emerald', 'Web, mail, SSH, DNS'),
      where('Unknown services', 'identified', 'By port', 'amber', 'Not confirmed by the service'),
    ],
    charts: [
      {
        title: 'Service Distribution',
        subtitle: 'Exposed services on the attack surface',
        kind: 'bar',
        groupBy: 'service',
      },
      bySeverity('Open ports by risk level'),
    ],
    table: {
      title: 'Open Port Inventory',
      subtitle: 'Exposed TCP services on monitored assets',
      searchPlaceholder: 'Search ports…',
      columns: [
        alertId,
        col('asset', 'Asset / IP', 'mono'),
        { ...col('hosts', 'Domain', 'hostList'), look: 'hostList', sortable: false },
        { ...col('port', 'Port', 'monoStrong'), look: 'portProtocol', sortable: false }, // 3306 / TCP
        { ...col('service', 'Service', 'text'), sortable: false },
        detected(),
        status,
        severity('Risk level'),
        actions,
      ],
    },
  },
  'surfacewatch/subdomain-takeover': {
    idPrefix: 'SI-DD',
    kpis: [
      criticalHigh('Vulnerable subdomains', 'Takeover possible'),
      where('Dangling CNAMEs', 'state', 'Dangling', 'high', 'Point to unclaimed resources'),
      fixed('Fixed', 'Records removed or claimed'),
      total('Unsafe subdomains', 'Vulnerable or dangling records'),
    ],
    charts: [
      {
        title: 'Top Providers',
        subtitle: 'Where dangling records point',
        kind: 'bar',
        groupBy: 'provider',
      },
      timeline('Risk Trend', 'Takeover candidates detected per day'),
    ],
    table: {
      title: 'Risk Inventory',
      subtitle: 'Dangling CNAME records and takeover candidates',
      searchPlaceholder: 'Search subdomains…',
      columns: [
        alertId,
        col('subdomain', 'Subdomain', 'domain'),
        col('cname', 'CNAME target', 'mono'),
        col('provider', 'Provider', 'text'),
        col('state', 'State', 'muted', true),
        status,
        severity(),
        detected(),
        actions,
      ],
    },
  },
  // Header Health: one row per site and missing or weak header; a site with nothing to fix has one "all set" row.
  'surfacewatch/header-health': {
    idPrefix: 'SI-SH',
    kpis: [
      distinct('Analyzed sites', 'site', 'Total scanned'),
      where('Missing headers', 'check', 'Missing', 'amber', 'Needs implementation'),
      distinct('A+ grade', 'aplusSite', 'Excellent security', 'emerald'),
      distinct('Vulnerable', 'vulnerableSite', 'Urgent action required', 'critical'),
    ],
    charts: [
      {
        title: 'Header Grade Distribution',
        subtitle: 'Sites grouped by grade band',
        kind: 'bar',
        groupBy: 'gradeBand',
      },
      {
        title: 'Missing Header Analysis',
        subtitle: 'Which headers are missing or weak most often',
        kind: 'bar',
        groupBy: 'header',
      },
    ],
    table: {
      title: 'Detailed Header Analysis',
      subtitle: 'HTTP security headers, impact and the value that should be published',
      searchPlaceholder: 'Search asset…',
      columns: [
        alertId,
        { ...col('domain', 'Asset', 'domain'), subKey: 'summary' },
        { ...col('header', 'Header key', 'mono'), sortable: false },
        status,
        severity(),
        detected('Detected at'),
        actions,
      ],
    },
  },
  'surfacewatch/certpulse': {
    idPrefix: 'SI-SC',
    kpis: [
      total('Active certs', 'TLS certificates found'),
      where('Valid', 'certState', 'Valid', 'emerald', 'More than 30 days left'),
      where('Expiring', 'certState', 'Expiring', 'amber', 'Less than 30 days left'),
      where('Expired', 'certState', 'Expired', 'critical', 'Browsers show warnings'),
    ],
    charts: [
      {
        title: 'SSL Protection',
        subtitle: 'Certificate checks per site',
        kind: 'donut',
        groupBy: 'sslState',
      },
      {
        title: 'Certificates by Issuer',
        subtitle: 'Certificate authority spread',
        kind: 'bar',
        groupBy: 'issuer',
      },
    ],
    table: {
      title: 'Certificate Details',
      subtitle: 'SSL protection, validity and expiry countdown',
      searchPlaceholder: 'Search asset…',
      columns: [
        alertId,
        { ...col('domain', 'Asset', 'domain'), subKey: 'summary' },
        { ...col('ssl', 'SSL', 'ssl'), sortable: false },
        { ...col('issuer', 'Issuer', 'text'), sortable: false },
        { ...col('expiration', 'Expiration', 'date'), sortable: false },
        { ...col('daysLeft', 'Days left', 'days'), sortable: false },
        status,
        actions,
      ],
    },
  },
  'surfacewatch/waflyzer': {
    idPrefix: 'SI-WS',
    kpis: [
      distinct('Total assets', 'asset', 'Web assets checked'),
      where('WAF detected', 'waf', 'Detected', 'emerald', 'Protected at the edge'),
      where('Not configured', 'waf', 'Not detected', 'critical', 'No WAF in front'),
      { label: 'Open issues', accent: 'high', measure: { type: 'status', values: ['Open'] } },
    ],
    charts: [
      bySeverity('WAF findings by severity'),
      {
        title: 'Status Overview',
        subtitle: 'Triage state of WAF findings',
        kind: 'bar',
        groupBy: 'status',
      },
    ],
    table: {
      title: 'WAF Findings',
      subtitle: 'Edge protection status per monitored asset',
      searchPlaceholder: 'Search WAF findings…',
      columns: [
        alertId,
        col('asset', 'Asset / IP', 'mono'),
        col('waf', 'WAF', 'text'),
        col('vendor', 'Vendor', 'muted'),
        col('issue', 'Issue', 'longText'),
        status,
        severity(),
        detected('Created at'),
        actions,
      ],
    },
  },

  // ─────────────────────── Mail Defense (code "mailshield") ───────────────────────
  ...emailSecurityViews(),
  // ──────── Asset Radar: Tech Fingerprint and IP History (formerly InfraSight) ────────
  'assetscope/tech-stack': {
    idPrefix: 'AR-TF',
    kpis: [
      distinct('Technologies detected', 'technology', 'Across all assets'),
      where('Outdated', 'versionState', 'Outdated', 'amber', 'Update recommended'),
      where('Vulnerable stacks', 'versionState', 'End-of-life', 'critical', 'End-of-life versions'),
      total('Assets fingerprinted', 'Public hosts'),
    ],
    charts: [
      {
        title: 'Category Distribution',
        subtitle: 'Detected stacks per category',
        kind: 'donut',
        groupBy: 'category',
      },
      {
        title: 'Stack Version Health',
        subtitle: 'Assets by version status',
        kind: 'bar',
        groupBy: 'versionState',
      },
    ],
    table: {
      title: 'Identified Technologies',
      subtitle:
        'Frameworks and server software powering the digital footprint – click a row for the evidence',
      searchPlaceholder: 'Search asset…',
      columns: [
        alertId,
        col('domain', 'Asset', 'domain'),
        { ...col('technology', 'Technologies', 'tags'), look: 'techTags', sortable: false }, // 2 shown, +N; the row lists all
        { ...col('category', 'Category', 'muted'), sortable: false },
        { ...col('lifecycle', 'Lifecycle', 'tags'), look: 'lifecycle', sortable: false }, // 2 EOL · 3 Outdated · All supported
        severity(),
        status,
        detected(),
        actions,
      ],
    },
  },
  // IP Tracking (code historic-ip): one row per host with its current address; the row opens the IP history.
  'assetscope/historic-ip': {
    idPrefix: 'AR-IH',
    kpis: [
      distinct('Domains tracked', 'host', 'Live hosts monitored'),
      distinct('Previous IPs', 'previousIp', 'Addresses used before'),
      distinct('Hosting countries', 'country', 'Where the hosts run now'),
      where('Origin exposed', 'exposure', 'Exposed', 'critical', 'CDN/WAF can be bypassed'),
    ],
    charts: [
      {
        title: 'Hosting Locations',
        subtitle: 'Hosts per country of their current IP',
        kind: 'bar',
        groupBy: 'country',
      },
      {
        title: 'IP Change Status',
        subtitle: 'Hosts by address changes',
        kind: 'donut',
        groupBy: 'ipChange',
      },
    ],
    table: {
      title: 'Tracked Domains',
      subtitle:
        'Current IP, network and location of each host – click a row for its change history',
      searchPlaceholder: 'Search asset…',
      omitEnd: ['severity', 'status'], // no Severity or Status columns here
      columns: [
        alertId,
        col('domain', 'Asset', 'domain'), // no line under the name
        { ...col('ip', 'IP address', 'mono'), sortable: false, subKey: 'ipVersion' }, // IPv4 / IPv6 under the address
        { ...col('asn', 'ASN', 'mono'), sortable: false },
        { ...col('provider', 'Network', 'text'), sortable: false },
        { ...col('location', 'Location', 'text'), look: 'flag', sortable: false }, // country flag; place in the tooltip
        { ...col('changes', 'Changes', 'text'), look: 'changes', sortable: false }, // IP + location changes recorded
        detected(),
        actions,
      ],
    },
  },

  // ─────────────── Vulnerability Radar (code "vulnintel") ───────────────
  // Vulnerabilities: one row per CVE, software and server; the KPI cards and charts count open ones only.
  'vulnintel/vulnerabilities': {
    idPrefix: 'VR-VU',
    kpis: [
      critical('Critical severity', 'Update these first'),
      {
        label: 'Total active',
        hint: 'Awaiting remediation',
        accent: 'high',
        measure: { type: 'status', values: ['Open'] },
      },
      where('Exploits public', 'exploit', 'Yes', 'violet', 'Attack code or attacks known'),
      where('Patches available', 'patch', 'Yes', 'emerald', 'Fixed by an update'),
    ],
    charts: [
      bySeverity('Detected CVEs by severity'),
      {
        title: 'Vulnerability Age',
        subtitle: 'How long open CVEs have been known here',
        kind: 'bar',
        groupBy: 'age',
      },
    ],
    table: {
      title: 'Detected CVEs',
      subtitle: 'Known vulnerabilities (CVEs) affecting the monitored infrastructure',
      searchPlaceholder: 'Search CVE, IP, asset or component…',
      columns: [
        alertId,
        // Second lines: the site and software version; used in attacks, exploit public and how sure the match is.
        { ...col('ip', 'Asset', 'mono'), subKey: 'where' },
        { ...col('cve', 'CVE ID', 'monoStrong'), subKey: 'flags' },
        { ...col('vendor', 'Vendor', 'text'), sortable: false },
        // No Description, EPSS or CVSS column: the expanded row shows them with more detail.
        severity(),
        status,
        detected('Detected at'),
        actions,
      ],
    },
  },
  // Library Scanner: one row per JavaScript library version on a site with known holes, or a major version behind.
  'vulnintel/library-scanner': {
    idPrefix: 'VR-VL',
    kpis: [
      total('Risky libraries', 'Vulnerable or outdated library versions'),
      where('Vulnerable', 'risk', 'Vulnerable', 'critical', 'With known security holes'),
      criticalHigh('Critical & high', 'Update these first'),
      distinct('Domains affected', 'domain', 'Sites with a risky library'),
    ],
    charts: [
      {
        title: 'Libraries',
        subtitle: 'Which libraries need an update',
        kind: 'bar',
        groupBy: 'library',
      },
      {
        title: 'Risk',
        subtitle: 'Known holes or a major version behind',
        kind: 'donut',
        groupBy: 'risk',
      },
    ],
    table: {
      title: 'Library Scanner',
      subtitle: 'Outdated or vulnerable front-end libraries on monitored domains',
      searchPlaceholder: 'Search asset, library or version…',
      columns: [
        alertId,
        col('domain', 'Asset', 'domain'),
        col('library', 'Library', 'text'),
        col('version', 'Version', 'mono'),
        severity(),
        status,
        detected('Detected at'),
        actions,
      ],
    },
  },
  // App Misconfiguration (took over Security Headers): one row per site and misconfiguration; the row opens the details.
  'vulnintel/app-misconfig': {
    idPrefix: 'VR-AM',
    kpis: [
      total('Misconfigurations', 'Open configuration issues'),
      criticalHigh('Critical & high', 'Fix these first'),
      distinct('Sites affected', 'site', 'Web sites with an issue'),
      fixed('Fixed', 'Resolved by your team'),
    ],
    charts: [
      {
        title: 'Categories',
        subtitle: 'Where the issues are',
        kind: 'bar',
        groupBy: 'category',
      },
      {
        title: 'OWASP Top 10:2025',
        subtitle: 'Issues by OWASP category',
        kind: 'donut',
        groupBy: 'owasp',
      },
    ],
    table: {
      title: 'App Misconfiguration',
      subtitle: 'Headers, cookies, CORS, exposed files, error pages and HTTPS on monitored sites',
      searchPlaceholder: 'Search domain or finding…',
      columns: [
        alertId,
        col('domain', 'Domain', 'domain'),
        {
          ...col('finding', 'Finding', 'text'),
          look: 'strongText',
          subKey: 'category',
          sortable: false,
        },
        severity(),
        detected('Detected at'),
        status,
        actions,
      ],
    },
  },
  // Admin Exposure (Surface Intelligence, formerly VulnIntel Admin Portal): one row per admin page reachable from the internet; read-only checks.
  'surfacewatch/admin-portal': {
    idPrefix: 'SI-AE',
    kpis: [
      total('Exposed portals', 'Admin pages reachable from the internet'),
      where(
        'Open without login',
        'access',
        'Open without login',
        'critical',
        'Anyone can use them',
      ),
      criticalHigh('Critical & high', 'Database tools, server panels, build tools'),
      distinct('Domains affected', 'domain', 'Sites with an admin portal'),
    ],
    charts: [
      {
        title: 'Portals by type',
        subtitle: 'Which admin tools are exposed',
        kind: 'bar',
        groupBy: 'portal',
      },
      {
        title: 'Access',
        subtitle: 'How the portals answered',
        kind: 'donut',
        groupBy: 'access',
      },
    ],
    table: {
      title: 'Admin Portal Exposure',
      subtitle: 'Administrative paths reachable from the internet',
      searchPlaceholder: 'Search asset or path…',
      columns: [
        alertId,
        col('domain', 'Asset', 'domain'),
        { ...col('path', 'Path', 'mono'), look: 'portalPath' },
        severity(),
        status,
        detected('Detected at'),
        actions,
      ],
    },
  },

  // ─────────────── Threat Reputation (code "reputrac") ───────────────
  // IP Reputation: one row per public IP of the organisation; score 100 = clean. The details name a
  // source only where it detected something.
  'reputrac/ip-reputation': {
    idPrefix: 'TR-IP',
    kpis: [
      total('Monitored IPs', 'Public addresses checked'),
      where('Blacklisted', 'reputation', 'Listed', 'critical', 'On one or more blacklists'),
      where('Reported', 'reputation', 'Reported', 'amber', 'Abuse reports, not listed'),
      where('Clean', 'reputation', 'Clean', 'emerald', 'No listing or reports'),
    ],
    charts: [
      {
        title: 'Reputation Status',
        subtitle: 'Addresses by reputation',
        kind: 'donut',
        groupBy: 'reputation',
      },
      {
        title: 'Threats Found',
        subtitle: 'Addresses by type of bad activity',
        kind: 'bar',
        groupBy: 'threats',
      },
    ],
    table: {
      title: 'IP Reputation Status',
      subtitle: 'Reputation score per public IP (100 = clean)',
      searchPlaceholder: 'Search IPs…',
      columns: [
        alertId,
        // Second line: the blacklists the address is on and the host it belongs to.
        { ...col('ip', 'IP address', 'mono'), subKey: 'where' },
        col('score', 'Reputation score', 'score'),
        status,
        severity('Risk'),
        col('country', 'Country', 'text', true),
        actions,
      ],
    },
  },
  // Domain Reputation: one row per verified domain or subdomain, and one per found subdomain that is listed itself
  // (clean ones are only counted); trust score 100 = trusted (domain blocklists plus the CertPulse certificate, WHOIS
  // domain age and Email Spoofing results).
  'reputrac/domain-reputation': {
    idPrefix: 'TR-DR',
    kpis: [
      total('Monitored domains', 'Your domains and listed subdomains'),
      criticalHigh('Low trust', 'Critical or high risk'),
      where('Insecure SSL', 'ssl', 'Insecure', 'high', 'Expired or invalid certificate'),
      where('Clean', 'reputation', 'Clean', 'emerald', 'No listing, subdomains included'),
    ],
    charts: [
      {
        title: 'Reputation Status',
        subtitle: 'Domains by reputation',
        kind: 'donut',
        groupBy: 'reputation',
      },
      {
        title: 'Blacklist Hits',
        subtitle: 'Domains per blocklist',
        kind: 'bar',
        groupBy: 'lists',
      },
    ],
    table: {
      title: 'Domain Reputation Overview',
      subtitle: 'Trust score, blacklist hits and SSL state',
      searchPlaceholder: 'Search assets…',
      columns: [
        alertId,
        // Second line: the blacklists the domain is on and its subdomains (checked or listed).
        { ...col('domain', 'Asset', 'domain'), subKey: 'where' },
        col('score', 'Trust score', 'score'),
        status,
        col('blacklists', 'Blacklists', 'blacklist'),
        col('ssl', 'SSL status', 'ssl'),
        actions,
      ],
    },
  },

  // ─────────────── Brand Defense (code "brandguard") ───────────────
  'brandguard/social-presence': brandView(
    'BD-SS',
    'Detected Profiles',
    'Impersonating or unofficial social media profiles',
    'Profile name',
    'Platform',
    [
      criticalHigh('High risk profiles'),
      total('Monitored profiles'),
      criticalHigh('Takedowns possible', 'Platform abuse requests'),
      fixed('Fixed', 'Profiles removed or resolved'),
    ],
  ),
  'brandguard/rogue-app-detection': brandView(
    'BD-RA',
    'Suspicious Applications',
    'Cloned or fake apps found on app stores and mirrors',
    'Application',
    'Platform',
    [
      total('Detected clones', 'Across app stores & mirrors'),
      critical('High similarity', '≥ 85% match to the official app'),
      criticalHigh('Takedowns possible', 'Requests to stores'),
      distinct('Stores monitored', 'platform'),
    ],
    [col('indicators', 'Threat indicators', 'tags', true)],
  ),
  // Registered look-alikes of each verified domain (typos, look-alike letters, other TLDs, brand + word), from DNS,
  // the registries (RDAP), one visit of the home page and the phishunt.io phishing list. One line per look-alike: no
  // charts and no row details, every result is a column.
  'brandguard/domain-impersonation': {
    idPrefix: 'BD-DI',
    kpis: [
      total('Look-alike domains'),
      criticalHigh('Active threats'),
      where('Can send email', 'mx', 'Yes', 'high', 'MX configured – spoofed mail possible'),
      fixed('Taken down'),
    ],
    charts: [], // the counts are in the KPI cards
    table: {
      takedown: true,
      title: 'Suspicious Domains',
      subtitle: 'Registered look-alike and typo-squatted domains',
      searchPlaceholder: 'Search domains…',
      columns: [
        alertId,
        // Opens the look-alike in a new tab (no referrer). The second line names the domain it imitates.
        {
          ...col('domain', 'Domain', 'domain'),
          look: 'lookalike',
          subKey: 'target',
          sortable: false,
        },
        { ...col('ip', 'IP address', 'mono'), look: 'ipList', sortable: false }, // one address per line
        { ...col('similarity', 'AI Score', 'score'), look: 'similarity', sortable: false },
        { ...col('mx', 'MX', 'indicator'), sortable: false },
        { ...col('site', 'Site', 'indicator'), sortable: false },
        // The flag of the country the look-alike is hosted in; the country's name is the tooltip.
        { ...col('location', 'Location', 'text'), look: 'flag', sortable: false },
        severity(),
        status,
        detected('Detection date'),
        actions,
      ],
    },
  },
  'brandguard/fake-website-detection': brandView(
    'BD-WI',
    'Fraudulent Websites',
    'Phishing and fake websites using your brand',
    'Website',
    'Site type',
    [
      total('Fake sites'),
      critical('Credential harvesting'),
      { label: 'High risk', accent: 'high', measure: { type: 'severity', values: ['high'] } },
      distinct('Hosts involved', 'platform'),
    ],
  ),
  'brandguard/code-exposure': brandView(
    'BD-CE',
    'Detected Repository Leaks',
    'Public code repositories exposing secrets or internal code',
    'Repository',
    'Leak type',
    [
      total('Repositories flagged', 'GitHub / GitLab public search'),
      critical('Critical leaks'),
      criticalHigh('Exposed secrets'),
      fixed('Remediated', 'Update status to track'),
    ],
    [],
    false,
  ),
  'brandguard/brand-visibility': brandView(
    'BD-BV',
    'Recent News Mentions',
    'News coverage of your organisation',
    'Headline',
    'Source',
    [
      total('Total mentions'),
      where('Positive', 'sentiment', 'Positive', 'emerald'),
      where('Negative coverage', 'sentiment', 'Negative', 'critical'),
      distinct('Sources', 'platform'),
    ],
    [col('sentiment', 'Sentiment', 'muted')],
    false,
  ),
  'brandguard/brandmention-radar': brandView(
    'BD-BM',
    'Brand Mentions Log',
    'Mentions of your brand across forums, paste sites and channels',
    'Source URL',
    'Channel',
    [
      total('Total mentions'),
      criticalHigh('High priority'),
      distinct('Sources', 'platform'),
      where('Negative', 'sentiment', 'Negative', 'amber'),
    ],
    [col('sentiment', 'Sentiment', 'muted')],
    false,
  ),

  // ───────────────────────────── Threat Intelligence ─────────────────────────────
  'threatintel/threat-feed': {
    idPrefix: 'TI-FD',
    kpis: [
      total('Indicators'),
      critical('Critical'),
      { label: 'High', accent: 'high', measure: { type: 'severity', values: ['high'] } },
      distinct('Feeds', 'feed'),
    ],
    charts: [
      { title: 'Indicators by type', subtitle: 'IOC categories', kind: 'bar', groupBy: 'iocType' },
      bySeverity('Indicators by severity'),
    ],
    table: {
      title: 'Threat Feed',
      subtitle: 'Indicators of compromise related to your organisation',
      searchPlaceholder: 'Search indicator…',
      columns: [
        alertId,
        col('indicator', 'Indicator', 'mono'),
        col('iocType', 'Type', 'muted'),
        col('feed', 'Feed', 'text'),
        severity(),
        status,
        detected('First seen'),
        actions,
      ],
    },
  },

  // ─────────────── Dark Web & Leaks (code "darkweb") ───────────────
  'darkweb/card-leak': {
    idPrefix: 'DW-CL',
    kpis: [
      total('Leaked cards', 'Masked records'),
      critical('Critical', 'Immediate blocking'),
      distinct('Unique BINs', 'bin', 'Issuing ranges'),
      distinct('Institutions', 'institution', 'Affected banks'),
    ],
    charts: [
      {
        title: 'Leaks by Card Brand',
        subtitle: 'Distribution across card networks',
        kind: 'bar',
        groupBy: 'brand',
      },
      bySeverity('Card leak records by severity'),
    ],
    table: {
      title: 'Card Leak',
      subtitle: 'Masked debit and credit card records found in dark web dumps',
      searchPlaceholder: 'Search BIN, issuer or leak ID…',
      columns: [
        col('id', 'Leak ID', 'id'),
        col('card', 'Card number', 'masked'),
        col('cvv', 'CVV', 'masked'),
        col('details', 'Details', 'muted'),
        col('institution', 'Financial institution', 'text'),
        status,
        severity('Risk level'),
        actions,
      ],
    },
  },
  ...leakViews(),
}

/**
 * Email Security sub-pages (template: Email Spoofing / Mail Security / BIMI Records). The cells come from the
 * scan evidence; a "check" cell is a pill coloured by the row's `<key>Tone` value. Clicking a row opens the
 * DNS evidence cards under it (EmailSecurityDetails).
 */
function emailSecurityViews(): Record<string, ModuleViewSpec> {
  const check = (key: string, header: string): ColumnSpec => ({
    ...col(key, header, 'check'),
    sortable: false,
  })
  const domain: ColumnSpec = { ...col('domain', 'Asset', 'domain'), subKey: 'summary' }
  const statusChart = (title: string, subtitle: string) => ({
    title,
    subtitle,
    kind: 'donut' as const,
    groupBy: 'summary',
  })
  return {
    'mailshield/email-spoofing': {
      idPrefix: 'MD-ES',
      kpis: [
        total('Domains monitored', 'Verified domains checked'),
        where('Spoofable', 'summary', 'Spoofable', 'critical', 'No DMARC enforcement'),
        where('Spoof-protected', 'summary', 'Spoof-protected', 'emerald', 'DMARC and SPF enforce'),
        where(
          'Partial protection',
          'summary',
          'Partial protection',
          'amber',
          'DMARC or SPF needs work',
        ),
      ],
      charts: [
        statusChart('Spoofing Status', 'Protection across monitored domains'),
        timeline('Activity Timeline', 'Domains first checked per day'),
      ],
      table: {
        title: 'Email Spoofing',
        subtitle:
          'SPF, DMARC and DKIM of your verified domains – click a row for SPF, DMARC and DKIM details',
        searchPlaceholder: 'Search asset…',
        columns: [
          alertId,
          col('domain', 'Asset', 'domain'), // the verdict has its own column
          { ...col('spoofStatus', 'Spoofing status', 'verdict'), sortable: false },
          check('spf', 'SPF'),
          check('dmarc', 'DMARC'),
          check('dkim', 'DKIM'),
          severity(),
          status,
          detected(),
          actions,
        ],
      },
    },
    'mailshield/mail-security': {
      idPrefix: 'MD-MS',
      kpis: [
        total('Domains monitored', 'Verified domains checked'),
        where('TLS enforced', 'summary', 'TLS enforced', 'emerald', 'MTA-STS in enforce mode'),
        where(
          'Opportunistic TLS',
          'summary',
          'Opportunistic TLS',
          'amber',
          'Senders may fall back to plain text',
        ),
        where(
          'Unencrypted delivery',
          'summary',
          'Unencrypted delivery',
          'critical',
          'STARTTLS not offered',
        ),
      ],
      charts: [
        statusChart('Transport Security', 'Inbound mail protection across domains'),
        timeline('Activity Timeline', 'Domains first checked per day'),
      ],
      table: {
        title: 'Mail Security',
        subtitle:
          'MX, MTA-STS, TLS-RPT and STARTTLS – click a row for the transport security details',
        searchPlaceholder: 'Search asset…',
        columns: [
          alertId,
          domain,
          check('mx', 'MX'),
          check('mtaSts', 'MTA-STS'),
          check('tlsRpt', 'TLS-RPT'),
          check('starttls', 'STARTTLS'),
          severity(),
          status,
          detected(),
          actions,
        ],
      },
    },
    'mailshield/bimi-records': {
      idPrefix: 'MD-BI',
      kpis: [
        total('Domains monitored', 'Verified domains checked'),
        where(
          'BIMI ready',
          'summary',
          'BIMI ready',
          'emerald',
          'Record, logo and certificate valid',
        ),
        where('Needs fixes', 'summary', 'Needs fixes', 'amber', 'Published with problems'),
        where('Not published', 'summary', 'Not published', 'cyan', 'No BIMI record'),
      ],
      charts: [
        statusChart('BIMI Status', 'Brand indicators across domains'),
        timeline('Activity Timeline', 'Domains first checked per day'),
      ],
      table: {
        title: 'BIMI Records',
        subtitle: 'Brand logo records and mark certificates (information only)',
        searchPlaceholder: 'Search asset…',
        columns: [
          alertId,
          domain,
          check('bimiVersion', 'BIMI version'),
          { ...col('logo', 'Logo', 'mono', true), look: 'bimiLogo', sortable: false }, // the logo image; click opens it
          { ...col('certificate', 'Certificate', 'mono', true), look: 'bimiCert', sortable: false }, // medal; click downloads / opens the .pem
          severity(),
          status,
          detected(),
          actions,
        ],
      },
    },
  }
}

function brandView(
  idPrefix: string,
  title: string,
  subtitle: string,
  nameHeader: string,
  platformHeader: string,
  kpis: KpiSpec[],
  extraColumns: ColumnSpec[] = [],
  takedown = true,
): ModuleViewSpec {
  return {
    idPrefix,
    kpis,
    charts: [
      bySeverity('Brand threats by severity'),
      {
        title: `Threats by ${platformHeader.toLowerCase()}`,
        subtitle: 'Where the abusing assets were found',
        kind: 'bar',
        groupBy: 'platform',
      },
    ],
    table: {
      takedown,
      title,
      subtitle,
      searchPlaceholder: 'Search…',
      columns: [
        alertId,
        { ...col('name', nameHeader, 'text'), subKey: 'url' },
        col('platform', platformHeader, 'muted'),
        ...extraColumns,
        severity('Risk'),
        status,
        detected('Detected'),
        actions,
      ],
    },
  }
}

function leakViews(): Record<string, ModuleViewSpec> {
  const make = (
    key: string,
    title: string,
    subtitle: string,
    subjectHeader: string,
    prefix: string,
  ): [string, ModuleViewSpec] => [
    `darkweb/${key}`,
    {
      idPrefix: prefix,
      kpis: [
        total('Leaked records', 'Masked exposures'),
        critical('Critical', 'Immediate action'),
        distinct('Categories', 'category', 'Exposure types'),
        distinct('Leak sources', 'source', 'Underground sources'),
      ],
      charts: [
        {
          title: 'Leaks by Category',
          subtitle: 'Distribution across exposure types',
          kind: 'bar',
          groupBy: 'category',
        },
        bySeverity('Leak records by severity'),
      ],
      table: {
        title,
        subtitle,
        searchPlaceholder: 'Search identifier, source or leak ID…',
        columns: [
          col('id', 'Leak ID', 'id'),
          col('subject', subjectHeader, 'masked'),
          col('secret', 'Password / secret', 'masked'),
          col('exposedData', 'Exposed data', 'tags'),
          detected(),
          status,
          severity('Risk level'),
          actions,
        ],
      },
    },
  ]
  return Object.fromEntries([
    make(
      'customer-leaks',
      'Customer Leaks',
      'Masked customer identities found in dark web dumps and stealer logs',
      'Customer identifier',
      'DW-CR',
    ),
    make(
      'employee-leaks',
      'Employee Leaks',
      'Corporate accounts and credentials exposed on underground sources',
      'Employee account',
      'DW-EM',
    ),
    make(
      'third-party-leaks',
      'Third-Party Leaks',
      'Supplier and vendor breaches exposing your data',
      'Vendor / supplier',
      'DW-TP',
    ),
  ])
}

/** Fallback for sub-modules without a dedicated layout: generic findings table. */
export const defaultModuleView: ModuleViewSpec = {
  idPrefix: 'FN',
  kpis: [
    total('Alerts'),
    critical('Critical'),
    { label: 'High', accent: 'high', measure: { type: 'severity', values: ['high'] } },
    fixed(),
  ],
  charts: [bySeverity('Findings by severity')],
  table: {
    title: 'Findings',
    subtitle: 'Results for this module',
    searchPlaceholder: 'Search…',
    columns: [
      alertId,
      col('asset', 'Asset', 'mono'),
      col('title', 'Finding', 'longText'),
      severity(),
      status,
      detected(),
      actions,
    ],
  },
}

/**
 * Layout for a sub-page. Table columns come from the API catalogue when present (labels, order and
 * visibility are managed by the Super Admin); the built-in layout is the fallback.
 */
const END_KEYS = ['severity', 'status', 'detected', 'actions'] as const

/**
 * Every results table in the tool ends the same way: … | Severity | Status | Date detected | Actions.
 * A table's own header wording is kept; a missing severity or date column is added.
 */
export function withStandardEnd(columns: ColumnSpec[], omit: readonly string[] = []): ColumnSpec[] {
  const own = (key: string) => columns.find((c) => c.key === key)
  return [
    ...columns.filter((c) => !(END_KEYS as readonly string[]).includes(c.key)),
    own('severity') ?? severity(),
    own('status') ?? status,
    own('detected') ?? detected(),
    own('actions') ?? actions,
  ].filter((c) => !omit.includes(c.key))
}

export function moduleView(
  moduleKey: string,
  subKey: string | undefined,
  apiColumns: ColumnDefinition[] | undefined,
): ModuleViewSpec {
  const layout = (subKey ? moduleViews[`${moduleKey}/${subKey}`] : undefined) ?? defaultModuleView
  const base = {
    ...layout,
    table: {
      ...layout.table,
      columns: withStandardEnd(layout.table.columns, layout.table.omitEnd),
    },
  }
  if (!apiColumns || apiColumns.length === 0) return base

  return {
    ...base,
    table: {
      ...base.table,
      columns: withStandardEnd(
        apiColumns.map((c) => ({
          key: c.key,
          header: c.header,
          // Unknown kinds (newer API than frontend) fall back to plain text – never to raw HTML.
          kind:
            base.table.columns.find((b) => b.key === c.key)?.look ??
            (isCellKind(c.kind) ? c.kind : 'text'),
          optional: c.isOptional,
          sortable: c.isSortable,
          // Presentation-only extras (second line under the value) stay with the built-in layout.
          subKey: base.table.columns.find((b) => b.key === c.key)?.subKey,
          look: base.table.columns.find((b) => b.key === c.key)?.look,
        })),
        base.table.omitEnd,
      ),
    },
  }
}

function isCellKind(kind: string): kind is CellKind {
  return (CELL_KINDS as readonly string[]).includes(kind)
}
