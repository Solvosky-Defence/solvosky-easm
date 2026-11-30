import type { FindingStatus, ModuleViewSpec, ResultRow, Severity } from './types'

/*
  DESIGN PREVIEW ONLY (development builds). Fills module tables with obviously fictional rows so the
  layout and cell formatting can be reviewed before scanners exist. Uses reserved example names and
  documentation IP ranges (RFC 2606 / RFC 5737) – nothing here is a real host, person or card.
  Production builds never show this data (see ModulePage: import.meta.env.DEV).
*/

const SEVERITIES: Severity[] = [
  'critical',
  'high',
  'medium',
  'high',
  'low',
  'medium',
  'info',
  'critical',
  'low',
  'medium',
  'high',
  'low',
]
const STATUSES: FindingStatus[] = [
  'Open',
  'Open',
  'Fixed',
  'Open',
  'Accept Risk',
  'Open',
  'False Positive',
  'Open',
  'Fixed',
  'Open',
  'Open',
  'Open',
]

const values: Record<string, (string | string[])[]> = {
  subdomain: [
    'api.example.com',
    'vpn.example.com',
    'mail.example.com',
    'staging.example.com',
    'dev.example.net',
    'portal.example.com',
    'cdn.example.org',
    'uat.example.com',
  ],
  domain: [
    'example.com',
    'example.net',
    'shop.example.com',
    'login.example.org',
    'example.co.in',
    'pay.example.com',
  ],
  ip: [
    '203.0.113.10',
    '198.51.100.24',
    '192.0.2.45',
    '203.0.113.77',
    '198.51.100.8',
    '192.0.2.130',
  ],
  asset: [
    '203.0.113.10',
    'api.example.com',
    '198.51.100.24',
    'vpn.example.com',
    '192.0.2.45',
    'mail.example.com',
  ],
  port: ['22', '3389', '443', '8080', '21', '3306', '9200', '25'],
  service: ['ssh', 'rdp', 'https', 'http-proxy', 'ftp', 'mysql', 'elasticsearch', 'unknown'],
  protocol: ['TCP', 'TCP', 'TCP', 'UDP'],
  state: ['Active', 'New', 'Dangling', 'Active', 'Inactive', 'New'],
  cname: [
    'example-app.azurewebsites.net',
    'example.github.io',
    'example-bucket.s3.amazonaws.com',
    'example.herokudns.com',
  ],
  provider: ['Azure', 'GitHub Pages', 'AWS S3', 'Heroku', 'Azure', 'Fastly'],
  header: [
    'Content-Security-Policy',
    'Strict-Transport-Security',
    'X-Frame-Options',
    'X-Content-Type-Options',
    'Referrer-Policy',
    'Permissions-Policy',
  ],
  impact: [
    'Without a Content-Security-Policy, injected scripts can load from any origin and run in the page, which turns a small XSS bug into account takeover',
    'Without Strict-Transport-Security, the first visit can be downgraded to plain HTTP and session cookies can be read on shared networks',
    'Page can be framed for clickjacking',
    'MIME sniffing can change content type',
    'Full URLs leak to other sites',
    'Browser features not restricted',
  ],
  issuer: ["Let's Encrypt", 'DigiCert', 'Sectigo', 'GlobalSign', "Let's Encrypt", 'GoDaddy'],
  expiration: ['2027-01-14', '2026-12-09', '2026-11-20', '2027-04-02', '2026-12-28', '2027-02-17'],
  daysLeft: ['47', '11', '-8', '125', '30', '81'],
  certState: ['Valid', 'Expiring', 'Expired', 'Valid', 'Expiring', 'Valid'],
  grade: ['A', 'B', 'F', 'A', 'C', 'B'],
  waf: ['Detected', 'Not detected', 'Detected', 'Not detected', 'Detected'],
  vendor: ['Cloudflare', '—', 'Akamai', '—', 'AWS WAF'],
  issue: [
    'Origin IP reachable directly',
    'No WAF in front of login page',
    'Bypass via alternate host header',
    'Rate limiting not enabled',
    'Default ruleset only',
  ],
  server: ['mx1.example.com', 'mx2.example.net', 'mail.example.org', 'smtp.example.com'],
  issueType: ['Weak TLS', 'Open relay', 'No STARTTLS', 'Banner leaks version', 'Weak TLS'],
  recordState: ['Valid', 'Issues', 'Invalid', 'Valid', 'Issues', 'Invalid'],
  record: [
    'v=spf1 include:_spf.example.com ~all',
    'v=spf1 +all',
    'v=DMARC1; p=none; rua=mailto:dmarc@example.com',
    'v=DMARC1; p=reject; pct=100',
    'v=spf1 ip4:192.0.2.0/24 -all',
    'k=rsa; p=MIIBIjANBgkq…',
  ],
  technology: [
    ['nginx 1.18', 'PHP 7.4'],
    ['React', 'Node.js'],
    ['Apache 2.4.49'],
    ['WordPress 5.8', 'jQuery 1.12'],
    ['IIS 10', 'ASP.NET'],
    ['Cloudflare', 'Next.js'],
  ],
  category: [
    'Web server',
    'JavaScript framework',
    'CMS',
    'Programming language',
    'CDN',
    'Web server',
  ],
  versionState: ['Outdated', 'Up to date', 'Vulnerable', 'Outdated', 'Up to date', 'Vulnerable'],
  location: [
    'Mumbai, IN',
    'Frankfurt, DE',
    'Singapore, SG',
    'Ashburn, US',
    'Bengaluru, IN',
    'London, GB',
  ],
  cve: [
    'CVE-0000-00001',
    'CVE-0000-00002',
    'CVE-0000-00003',
    'CVE-0000-00004',
    'CVE-0000-00005',
    'CVE-0000-00006',
  ],
  description: [
    'Remote code execution in web server module',
    'Path traversal in file handler',
    'Authentication bypass in admin API',
    'Denial of service via crafted request',
    'Information disclosure in error pages',
    'SQL injection in search endpoint',
  ],
  epss: ['0.97', '0.42', '0.88', '0.05', '0.12', '0.63'],
  cvss: ['9.8', '7.5', '9.1', '5.3', '4.3', '8.8'],
  exploit: ['Yes', 'No', 'Yes', 'No', 'No', 'Yes'],
  patch: ['Yes', 'Yes', 'No', 'Yes', 'Yes', 'No'],
  age: ['< 7 days', '7-30 days', '30-90 days', '> 90 days', '7-30 days', '< 7 days'],
  library: ['jQuery', 'Bootstrap', 'Lodash', 'AngularJS', 'Moment.js', 'Handlebars'],
  version: ['1.12.4', '3.3.7', '4.17.15', '1.5.8', '2.19.1', '4.0.11'],
  path: ['/admin', '/wp-admin', '/phpmyadmin', '/manager/html', '/administrator', '/jenkins'],
  score: ['82', '35', '64', '12', '91', '47'],
  country: ['India', 'Germany', 'Singapore', 'United States', 'Netherlands', 'India'],
  blacklists: ['0', '3', '1', '0', '5', '0'],
  ssl: ['Secure', 'Insecure', 'Secure', 'Secure', 'Insecure', 'Secure'],
  name: [
    'Example Bank Official',
    'example-support-help',
    'Example Rewards App',
    'examp1e-secure-login',
    'Example Careers',
    'Example Offers',
  ],
  platform: ['Instagram', 'X', 'Google Play', 'Facebook', 'Telegram', 'Third-party store'],
  indicators: [
    ['Logo match', 'Name match'],
    ['Same package name'],
    ['Logo match'],
    ['Name match', 'Fake reviews'],
  ],
  sentiment: ['Negative', 'Positive', 'Neutral', 'Negative', 'Positive', 'Neutral'],
  favicon: ['Match', 'No match', 'Match', 'Match', 'No match'],
  mx: ['Yes', 'No', 'Yes', 'No', 'Yes'],
  registrar: ['GoDaddy', 'Namecheap', 'Cloudflare', 'GoDaddy', 'Google Domains', 'Namecheap'],
  remainingDays: ['412', '19', '76', '201', '8', '133'],
  expiryBand: [
    'Safe (>90d)',
    'Critical (<30d)',
    'Warning (<90d)',
    'Safe (>90d)',
    'Critical (<30d)',
    'Safe (>90d)',
  ],
  privacy: ['Enabled', 'Disabled', 'Enabled', 'Disabled', 'Enabled'],
  indicator: [
    '198.51.100.200',
    'example-update.net',
    'http://example.org/payload',
    '203.0.113.99',
    'login-example.com',
  ],
  iocType: ['IP address', 'Domain', 'URL', 'IP address', 'Domain'],
  feed: [
    'Community feed',
    'Commercial feed A',
    'CERT advisory',
    'Community feed',
    'Honeypot network',
  ],
  card: ['4111 •••• •••• 1111', '5500 •••• •••• 0004', '4000 •••• •••• 0002', '3400 •••••• •0009'],
  cvv: ['•••', '•••', '•••', '••••'],
  details: ['Exp ••/••, name masked', 'Exp ••/••', 'Exp ••/••, address masked', 'Exp ••/••'],
  institution: ['Example Bank', 'Sample Credit Union', 'Example Bank', 'Demo Card Co.'],
  bin: ['411111', '550000', '400000', '340000'],
  brand: ['Visa', 'Mastercard', 'Visa', 'Amex'],
  subject: ['j•••••@example.com', 'a•••••@example.net', 'r•••••@example.org', 'k•••••@example.com'],
  secret: ['pass hash: ••••••', 'session token: ••••', 'password: ••••••••', 'API key: ••••'],
  exposedData: [
    ['Email', 'Password hash'],
    ['Email', 'Session token'],
    ['Email', 'Phone'],
    ['Name', 'Address', 'Phone'],
  ],
  source: ['Stealer log batch', 'Paste site', 'Forum dump', 'Marketplace listing'],
  note: [
    'Public API gateway · HTTPS + HSTS enforced',
    'Remote access portal · login page exposed',
    'Mail web client · TLS 1.2 only',
    'Pre-production site · basic auth missing',
    'Developer build server',
    'Customer portal · behind CDN',
    'Static assets · CDN edge',
    'User acceptance test environment',
  ],
  url: [
    'https://social.example.com/example_support',
    'https://apps.example.net/details?id=example.clone',
    'https://login-example.com/signin',
    'https://code.example.org/example-team/internal-api',
    'https://news.example.com/example-expands-services',
    'https://forum.example.net/t/example-support-scam',
  ],
  title: [
    'Exposed service on public IP',
    'Weak TLS configuration',
    'Missing security header',
    'Outdated software version',
  ],
}

/** Builds 12 fictional rows for a view (stable across renders). */
export function buildSampleRows(spec: ModuleViewSpec): ResultRow[] {
  const keys = new Set<string>([
    ...spec.table.columns.flatMap((c) => (c.subKey ? [c.key, c.subKey] : [c.key])),
    ...spec.charts.map((c) => c.groupBy),
    ...spec.kpis.flatMap((k) =>
      k.measure.type === 'distinct' || k.measure.type === 'where' ? [k.measure.key] : [],
    ),
  ])

  return Array.from({ length: 12 }, (_, i) => {
    const row: ResultRow = {
      id: `${spec.idPrefix}-${1001 + i}`,
      severity: SEVERITIES[i % SEVERITIES.length] ?? 'medium',
      status: STATUSES[i % STATUSES.length] ?? 'Open',
      detected: `2026-11-${String(28 - i).padStart(2, '0')}`,
    }
    for (const key of keys) {
      if (key in row) continue
      const options = values[key]
      if (options && options.length > 0) {
        row[key] = options[i % options.length] ?? ''
      }
    }
    return row
  })
}
