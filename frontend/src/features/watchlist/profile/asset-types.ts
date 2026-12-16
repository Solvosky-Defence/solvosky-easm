/**
 * Detail page layout per identifier type: subtitle, icon and tabs. A "check" tab lists the open alerts of the
 * named module checks (module/sub-module codes, as the API filters them); a check whose module is not live yet
 * shows "coming soon" from the module registry instead of an empty table.
 */

export type TabKind =
  | 'overview'
  | 'details'
  | 'subdomains'
  | 'addresses'
  | 'linked'
  | 'dns'
  | 'web'
  | 'check'
  | 'findings'
  | 'history'

export interface TabSpec {
  key: string
  label: string
  kind: TabKind
  /** For "check" tabs: module/sub-module codes whose open alerts are listed. */
  checks?: string[]
  /** One line under the tab title explaining what it shows. */
  intro?: string
}

export type AssetIcon = 'globe' | 'server' | 'card' | 'users' | 'phone' | 'mail' | 'tag'

export interface AssetTypeSpec {
  icon: AssetIcon
  subtitle: string
  tabs: TabSpec[]
}

const OVERVIEW: TabSpec = { key: 'overview', label: 'Overview', kind: 'overview' }
const FINDINGS: TabSpec = { key: 'findings', label: 'Findings', kind: 'findings' }
const HISTORY: TabSpec = { key: 'history', label: 'History', kind: 'history' }

const NAME: AssetTypeSpec = {
  icon: 'globe',
  subtitle: 'Domain and web exposure',
  tabs: [
    OVERVIEW,
    { key: 'subdomains', label: 'Subdomains', kind: 'subdomains' },
    { key: 'addresses', label: 'IP Addresses', kind: 'addresses' },
    { key: 'dns', label: 'DNS Records', kind: 'dns' },
    { key: 'web', label: 'Web Security', kind: 'web' },
    FINDINGS,
    HISTORY,
  ],
}

const APP: AssetTypeSpec = {
  icon: 'phone',
  subtitle: 'Official app and rogue app protection',
  tabs: [
    OVERVIEW,
    { key: 'details', label: 'App Details', kind: 'details' },
    {
      key: 'rogue',
      label: 'Rogue Apps',
      kind: 'check',
      checks: ['brandguard/rogue-app-detection'],
      intro: 'Fake or cloned apps that copy this app in app stores.',
    },
    FINDINGS,
    HISTORY,
  ],
}

export const ASSET_TYPES: Record<string, AssetTypeSpec> = {
  domain: NAME,
  subdomain: NAME,
  'ip-address': {
    icon: 'server',
    subtitle: 'Infrastructure and network exposure',
    tabs: [
      OVERVIEW,
      { key: 'linked', label: 'Linked Domains', kind: 'linked' },
      {
        key: 'ports',
        label: 'Open Ports',
        kind: 'check',
        checks: ['surfacewatch/open-ports'],
        intro: 'Ports and protocols reachable from the internet.',
      },
      {
        key: 'services',
        label: 'Services',
        kind: 'check',
        checks: ['assetscope/tech-stack', 'vulnintel/vulnerabilities'],
        intro: 'Detected services, software versions and their known vulnerabilities.',
      },
      {
        key: 'reputation',
        label: 'Reputation',
        kind: 'check',
        checks: ['reputrac/ip-reputation'],
        intro: 'Blocklist listings and threat intelligence matches.',
      },
      FINDINGS,
      HISTORY,
    ],
  },
  'bin-number': {
    icon: 'card',
    subtitle: 'Payment card exposure monitoring',
    tabs: [
      OVERVIEW,
      {
        key: 'exposure',
        label: 'Exposure Monitoring',
        kind: 'check',
        checks: ['darkweb/card-leak'],
        intro:
          'Cards with this BIN seen in leaks. Evidence is masked – full card numbers and CVV are never shown.',
      },
      FINDINGS,
      HISTORY,
    ],
  },
  'social-media-url': {
    icon: 'users',
    subtitle: 'Official profiles and brand protection',
    tabs: [
      OVERVIEW,
      { key: 'details', label: 'Profile Details', kind: 'details' },
      {
        key: 'impersonation',
        label: 'Impersonating Profiles',
        kind: 'check',
        checks: ['brandguard/social-presence'],
        intro: 'Fake accounts that copy this profile.',
      },
      {
        key: 'mentions',
        label: 'Brand Mentions',
        kind: 'check',
        checks: ['brandguard/brandmention-radar'],
        intro: 'Relevant mentions of your brand.',
      },
      FINDINGS,
      HISTORY,
    ],
  },
  'android-app-url': APP,
  'ios-app-url': APP,
  'vip-email': {
    icon: 'mail',
    subtitle: 'VIP identity and credential exposure',
    tabs: [
      OVERVIEW,
      {
        key: 'leaks',
        label: 'Credential Leaks',
        kind: 'check',
        checks: ['darkweb/customer-leaks', 'darkweb/employee-leaks'],
        intro: 'Leaks and breaches where this email address appears. Passwords are never shown.',
      },
      FINDINGS,
      HISTORY,
    ],
  },
  keyword: {
    icon: 'tag',
    subtitle: 'Brand keyword monitoring',
    tabs: [
      OVERVIEW,
      {
        key: 'mentions',
        label: 'Brand Mentions',
        kind: 'check',
        checks: ['brandguard/brandmention-radar'],
        intro: 'Where this keyword is mentioned.',
      },
      {
        key: 'impersonation',
        label: 'Impersonation',
        kind: 'check',
        checks: ['brandguard/domain-impersonation', 'brandguard/fake-website-detection'],
        intro: 'Look-alike domains and fake websites using this keyword.',
      },
      {
        key: 'code',
        label: 'Code Exposure',
        kind: 'check',
        checks: ['brandguard/code-exposure'],
        intro: 'Public code that mentions this keyword.',
      },
      FINDINGS,
      HISTORY,
    ],
  },
}

const OTHER: AssetTypeSpec = {
  icon: 'tag',
  subtitle: 'Monitored identifier',
  tabs: [OVERVIEW, FINDINGS, HISTORY],
}

export function assetType(type: string): AssetTypeSpec {
  return ASSET_TYPES[type] ?? OTHER
}
