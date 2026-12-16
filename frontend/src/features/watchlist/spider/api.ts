import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../../lib/api/client'
import type { AlertCounts } from '../api'

export type SpiderKind = 'identifier' | 'domain' | 'subdomain' | 'ip' | 'asn'

/** One node of the SpiderMap: an identifier, a host found under it, one of its IPs, or that IP's network. */
export interface SpiderNode {
  key: string
  kind: SpiderKind
  label: string
  /** Identifier type for identifiers, "Main domain"/"New" for hosts, country for IPs, network for ASNs. */
  detail: string | null
  alerts: AlertCounts
  childrenTotal: number
  children: SpiderNode[]
  /** A host still new after discovery, or an IP seen only on new hosts. */
  isNew?: boolean
  /** When an identifier was last scanned. */
  lastScannedAt?: string | null
}

export interface SpiderRoot {
  organization: string
  alerts: AlertCounts
  identifiers: SpiderNode[]
}

const spiderKeys = {
  root: ['watchlist', 'spider'] as const,
  branch: (id: string) => ['watchlist', 'spider', id] as const,
}

/** How often the map checks for scan results while it is open (only while the tab is visible). */
export const LIVE_REFRESH_MS = 60_000

/** First level: the organisation and every identifier, riskiest first. Refreshed so finished scans show up. */
export const useSpiderRoot = () =>
  useQuery({
    queryKey: spiderKeys.root,
    queryFn: async ({ signal }) =>
      (await apiClient.get<SpiderRoot>('/watchlist/spider', { signal })).data,
    refetchInterval: LIVE_REFRESH_MS,
  })

/** One identifier's branch (hosts → IPs → networks), loaded when the identifier is opened. */
export const useSpiderBranch = (id: string | undefined) =>
  useQuery({
    queryKey: spiderKeys.branch(id ?? ''),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<SpiderNode>(`/watchlist/${encodeURIComponent(id ?? '')}/spider`, {
          signal,
        })
      ).data,
    enabled: Boolean(id),
    staleTime: 30_000,
    refetchInterval: LIVE_REFRESH_MS,
  })
