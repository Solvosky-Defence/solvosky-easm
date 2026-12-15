import type { Accent } from '../../config/module-icons'

/** Watch List tabs, in order. Keys match the API's `group` parameter. */
export const WATCH_LIST_GROUPS = [
  { key: 'domains', label: 'Domains' },
  { key: 'ip-addresses', label: 'IP Addresses' },
  { key: 'subdomains', label: 'Subdomains' },
  { key: 'app-urls', label: 'App URLs' },
  { key: 'social-media', label: 'Social Media' },
  { key: 'email-ids', label: 'Email IDs' },
  { key: 'keywords', label: 'Keywords' },
  { key: 'bin', label: 'BIN' },
] as const

export type WatchListGroup = (typeof WATCH_LIST_GROUPS)[number]['key']

/** Tabs whose rows can be opened to show the subdomains and IP addresses found. */
export const GROUPS_WITH_FINDINGS: readonly WatchListGroup[] = [
  'domains',
  'ip-addresses',
  'subdomains',
]

/** Summary cards: each adds up some tabs. The bar shows its share of all identifiers. */
export const WATCH_LIST_CATEGORIES: {
  label: string
  icon: 'globe' | 'megaphone' | 'fingerprint'
  groups: readonly WatchListGroup[]
  accent: Accent
  bar: string
}[] = [
  {
    label: 'Domains & IPs',
    icon: 'globe',
    groups: ['domains', 'ip-addresses', 'subdomains'],
    accent: 'emerald',
    bar: 'bg-emerald',
  },
  {
    label: 'Brand & Social',
    icon: 'megaphone',
    groups: ['app-urls', 'social-media', 'keywords'],
    accent: 'violet',
    bar: 'bg-violet',
  },
  {
    label: 'Identity & BIN',
    icon: 'fingerprint',
    groups: ['email-ids', 'bin'],
    accent: 'critical',
    bar: 'bg-critical',
  },
]

export function groupTotal(
  counts: Record<string, number> | undefined,
  groups: readonly string[],
): number {
  return groups.reduce((sum, key) => sum + (counts?.[key] ?? 0), 0)
}

/** Share of the total as a whole percentage (0–100), for the card bars. */
export function share(part: number, total: number): number {
  return total > 0 ? Math.round((part / total) * 100) : 0
}

/** "2 Domains · 3 IP Addresses" for the tabs of a card that have identifiers. */
export function breakdown(
  counts: Record<string, number> | undefined,
  groups: readonly string[],
): string {
  const parts = WATCH_LIST_GROUPS.filter(
    (g) => groups.includes(g.key) && (counts?.[g.key] ?? 0) > 0,
  ).map((g) => `${(counts?.[g.key] ?? 0).toLocaleString('en-IN')} ${g.label}`)
  return parts.length > 0 ? parts.join(' · ') : 'None yet'
}
