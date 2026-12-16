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
