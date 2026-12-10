import type { CatalogStatus } from '../../catalog/api'
import type { PlanTier, UserStatus } from '../api'

// EXAMPLE DATA for the Platform settings template. Nothing here is read from or sent to the API. When the backend is
// added, replace these constants with queries (docs/platform-settings.md); the types match the planned responses.

export interface GeneralSettings {
  trialDays: number
  invitationExpiryHours: number
  timeZone: string
}

export const exampleGeneral: GeneralSettings & { timeZones: string[] } = {
  trialDays: 15,
  invitationExpiryHours: 24,
  timeZone: 'Asia/Kolkata',
  timeZones: [
    'Asia/Kolkata',
    'Asia/Dubai',
    'Asia/Singapore',
    'Europe/London',
    'America/New_York',
    'UTC',
  ],
}

export interface ScanningSettings {
  dailyManualLimit: number
  autoScans: boolean
  autoIntervalHours: number
  parallelScans: number
  dnsPerSecond: number
  httpPerSecond: number
  portScan: boolean
  wafProbe: boolean
  ipLocation: boolean
}

export const exampleScanning: ScanningSettings = {
  dailyManualLimit: 10,
  autoScans: false,
  autoIntervalHours: 24,
  parallelScans: 1,
  dnsPerSecond: 50,
  httpPerSecond: 20,
  portScan: true,
  wafProbe: true,
  ipLocation: true,
}

export interface SubModuleSettings {
  code: string
  name: string
  status: CatalogStatus
  hasScanner: boolean
}

export interface ModuleSettings extends SubModuleSettings {
  iconKey: string
  subModules: SubModuleSettings[]
}

const module = (
  code: string,
  name: string,
  status: CatalogStatus,
  pages: [string, string][],
): ModuleSettings => {
  const hasScanner = status === 'Active'
  return {
    code,
    name,
    iconKey: code,
    status,
    hasScanner,
    subModules: pages.map(([pageCode, pageName]) => ({
      code: pageCode,
      name: pageName,
      status: 'Active',
      hasScanner,
    })),
  }
}

export const exampleModules: ModuleSettings[] = [
  module('brandguard', 'BrandGuard', 'ComingSoon', [
    ['social-presence', 'Social Presence'],
    ['rogue-app-detection', 'Rogue App Detection'],
    ['domain-impersonation', 'Domain Impersonation'],
    ['fake-website-detection', 'Fake Website Detection'],
    ['code-exposure', 'Code Exposure'],
    ['brand-visibility', 'Brand Visibility'],
    ['brandmention-radar', 'BrandMention Radar'],
  ]),
  module('assetscope', 'AssetScope', 'Active', [
    ['subdomain-mapper', 'Subdomain Mapper'],
    ['whois-watchguard', 'WHOIS WatchGuard'],
  ]),
  module('mailshield', 'Email Security', 'Active', [
    ['email-spoofing', 'Email Spoofing'],
    ['mail-security', 'Mail Security'],
    ['bimi-records', 'BIMI Records'],
  ]),
  module('infrasight', 'InfraSight', 'Active', [
    ['tech-stack', 'Tech Stack'],
    ['historic-ip', 'IP Tracking'],
  ]),
  module('surfacewatch', 'SurfaceWatch', 'Active', [
    ['open-ports', 'Open Ports'],
    ['subdomain-takeover', 'Subdomain Takeover'],
    ['header-health', 'Header Health'],
    ['certpulse', 'CertPulse'],
    ['waflyzer', 'WAFlyzer'],
  ]),
  module('reputrac', 'RepuTrac', 'Active', [
    ['ip-reputation', 'IP Reputation'],
    ['domain-reputation', 'Domain Reputation'],
  ]),
  module('vulnintel', 'VulnIntel', 'ComingSoon', [
    ['vulnerabilities', 'Vulnerabilities'],
    ['library-scanner', 'Library Scanner'],
    ['admin-portal', 'Admin Portal'],
  ]),
  module('darkweb', 'Dark Web', 'Hidden', [
    ['card-leak', 'Card Leak'],
    ['customer-leaks', 'Customer Leaks'],
    ['employee-leaks', 'Employee Leaks'],
    ['third-party-leaks', 'Third-Party Leaks'],
  ]),
  module('threatintel', 'Threat Intelligence', 'Hidden', [['threat-feed', 'Threat Feed']]),
  module('supplychain', 'Supply Chain', 'Hidden', []),
]

export interface PlanSettings {
  plan: PlanTier
  orgAdmins: number
  analysts: number
  identifiers: number
  /** Modules selected for a new organization with this plan. */
  modules: string[]
}

export const examplePlans: PlanSettings[] = [
  { plan: 'Starter', orgAdmins: 1, analysts: 4, identifiers: 10, modules: [] },
  { plan: 'Professional', orgAdmins: 1, analysts: 24, identifiers: 100, modules: [] },
  { plan: 'Enterprise', orgAdmins: 5, analysts: 95, identifiers: 1000, modules: [] },
]

export interface IdentifierTypeSettings {
  code: string
  name: string
  validationRule: string
  isActive: boolean
  inUse: number
}

const type = (code: string, name: string, validationRule: string, inUse = 0) => ({
  code,
  name,
  validationRule,
  isActive: true,
  inUse,
})

export const exampleIdentifierTypes: IdentifierTypeSettings[] = [
  type('domain', 'Domain', 'domain', 12),
  type('subdomain', 'Subdomain', 'domain', 4),
  type('ip-address', 'IP Address', 'public-ip', 3),
  type('android-app-url', 'Android App URL', 'https-url:play.google.com'),
  type('ios-app-url', 'iOS App URL', 'https-url:apps.apple.com'),
  type('social-media-url', 'Social Media URL', 'https-url'),
  type('vip-email', 'VIP Email ID', 'email'),
  type('keyword', 'Keyword', 'keyword', 2),
  type('bin-number', 'BIN Number', 'bin'),
]

export interface Provider {
  code: string
  name: string
  usedFor: string
}

export const exampleProviders: Provider[] = [
  {
    code: 'abuseipdb',
    name: 'AbuseIPDB',
    usedFor: 'RepuTrac, IP Reputation: abuse score of an address',
  },
  { code: 'spamhaus', name: 'Spamhaus', usedFor: 'RepuTrac: IP and domain blocklists' },
  {
    code: 'abusech',
    name: 'abuse.ch',
    usedFor: 'RepuTrac, Domain Reputation: malware links (URLhaus)',
  },
  {
    code: 'brevo',
    name: 'Brevo',
    usedFor: 'Sends invitations, password resets and codes by e-mail',
  },
]

export interface SuperAdminSession {
  id: string
  startedAt: string
  lastSeenAt: string
  ipAddress: string
  userAgent: string
  isCurrent: boolean
}

export interface SuperAdmin {
  id: string
  name: string
  email: string
  status: UserStatus
  hasMfa: boolean
  lastSignInAt?: string
  isYou: boolean
  sessions: SuperAdminSession[]
}

const chrome = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/143.0.0.0 Safari/537.36'

/** Made-up people: reserved example.com addresses and a documentation IP range. */
export const exampleSuperAdmins: SuperAdmin[] = [
  {
    id: 'example-1',
    name: 'Example Admin',
    email: 'admin@example.com',
    status: 'Active',
    hasMfa: true,
    lastSignInAt: '2026-12-10T04:00:00Z',
    isYou: true,
    sessions: [
      {
        id: 'example-session-1',
        startedAt: '2026-12-10T04:00:00Z',
        lastSeenAt: '2026-12-10T06:40:00Z',
        ipAddress: '203.0.113.10',
        userAgent: chrome,
        isCurrent: true,
      },
    ],
  },
  {
    id: 'example-2',
    name: 'Second Example',
    email: 'second@example.com',
    status: 'Active',
    hasMfa: true,
    lastSignInAt: '2026-12-09T09:00:00Z',
    isYou: false,
    sessions: [
      {
        id: 'example-session-2',
        startedAt: '2026-12-09T09:00:00Z',
        lastSeenAt: '2026-12-10T06:30:00Z',
        ipAddress: '203.0.113.25',
        userAgent: `${chrome} Edg/143.0.0.0`,
        isCurrent: false,
      },
    ],
  },
  {
    id: 'example-3',
    name: 'Invited Example',
    email: 'invited@example.com',
    status: 'PendingInvitation',
    hasMfa: false,
    isYou: false,
    sessions: [],
  },
]
