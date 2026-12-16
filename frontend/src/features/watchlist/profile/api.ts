import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient } from '../../../lib/api/client'
import type { ListParams } from '../../admin/api'
import type { WatchListItem } from '../../workspace/api'
import type { AlertCounts, AssetState, Paged } from '../api'
import { clean } from '../api'
import type { TrendDays, WatchListTrends } from '../kpi/api'

export type Severity = 'Critical' | 'High' | 'Medium' | 'Low'
export type ScanStatus =
  'Queued' | 'Running' | 'Succeeded' | 'Partial' | 'Failed' | 'Cancelled' | 'Skipped'

export interface AssetHost {
  state: AssetState
  addresses: string[]
  cnameChain: string[]
  wildcard: boolean
  httpStatus?: number | null
  httpsStatus?: number | null
  httpsRedirect?: boolean | null
  title?: string | null
  server?: string | null
  tlsIssuer?: string | null
  tlsExpiresAt?: string | null
  probedAt?: string | null
}

export interface AssetWhois {
  registrar?: string | null
  registeredAt?: string | null
  expiresAt?: string | null
  dnssecSigned?: boolean | null
  privacyEnabled?: boolean | null
  nameServers: string[]
}

export interface AssetProfile {
  identifier: WatchListItem
  host?: AssetHost | null
  whois?: AssetWhois | null
  dns: { a: string[]; aaaa: string[]; cname: string[]; ns: string[] }
  webHosts: number
  scanHealth: {
    lastStatus?: ScanStatus | null
    lastFinishedAt?: string | null
    scansLast30Days: number
  }
  alertsByCheck: { moduleCode: string; subModuleCode: string; count: number }[]
  /** Network and place of an IP address identifier. */
  location?: {
    asn?: string | null
    network?: string | null
    country?: string | null
    city?: string | null
  } | null
  /** Every DNS record of a domain as collected by the last scan (absent until collected). */
  dnsRecords?: { records: DnsRecord[]; checkedAt: string } | null
}

/** One DNS record: "@" is the host itself, TTL in seconds. */
export interface DnsRecord {
  type: string
  name: string
  value: string
  ttl: number | null
}

/** A domain or subdomain that points at an IP address identifier. */
export interface LinkedDomain {
  name: string
  rootDomain: string
  state: AssetState
  firstSeenAt: string
  lastSeenAt: string
}

export interface AssetFinding {
  id: string
  reference: string
  moduleCode: string
  subModuleCode: string
  title: string
  note?: string | null
  severity: Severity
  firstSeenAt: string
  lastSeenAt: string
}

export interface AssetEvent {
  at: string
  kind: 'added' | 'verified' | 'scan' | 'discovered'
  text: string
  status?: ScanStatus | null
}

const base = (id: string) => `/watchlist/${encodeURIComponent(id)}`

/** Findings of one module on the asset: open ones by severity and how many were resolved. */
export interface ModuleFindings {
  code: string
  name: string
  routeKey: string | null
  iconKey: string | null
  open: AlertCounts
  resolved: number
}

/** Findings tab summary of one asset. */
export interface FindingSummary {
  open: AlertCounts
  resolved: number
  modules: ModuleFindings[]
}

/** Web Security tab: what the scans saw on the asset's site and admin pages on hosts under it. */
export interface WebSecurity {
  certificate: {
    state: string
    issuer: string | null
    expiresAt: string | null
    daysRemaining: number | null
    protection: string | null
  }
  firewall: { state: string; vendor: string | null; blocking: string | null }
  headers: { checked: boolean; grade: string | null; missing: string[]; weak: string[] }
  https: { state: string; httpsStatus: number | null; redirect: boolean | null }
  availability: {
    state: string
    httpStatus: number | null
    httpsStatus: number | null
    checkedAt: string | null
  }
  admin: { total: number; open: number; portals: string[] }
}

export const assetKeys = {
  profile: (id: string) => ['watchlist', id, 'profile'] as const,
  findings: (id: string, params: ListParams) => ['watchlist', id, 'findings', params] as const,
  findingSummary: (id: string) => ['watchlist', id, 'findings', 'summary'] as const,
  webSecurity: (id: string) => ['watchlist', id, 'web-security'] as const,
  history: (id: string) => ['watchlist', id, 'history'] as const,
  linked: (id: string, params: ListParams) => ['watchlist', id, 'linked', params] as const,
  trends: (id: string, days: number) => ['watchlist', id, 'trends', days] as const,
}

export const useAssetProfile = (id: string, enabled = true) =>
  useQuery({
    enabled,
    queryKey: assetKeys.profile(id),
    queryFn: async ({ signal }) =>
      (await apiClient.get<AssetProfile>(`${base(id)}/profile`, { signal })).data,
  })

/** Certificate, firewall, headers, HTTPS, availability and admin pages of the asset's site. */
export const useAssetWebSecurity = (id: string) =>
  useQuery({
    queryKey: assetKeys.webSecurity(id),
    queryFn: async ({ signal }) =>
      (await apiClient.get<WebSecurity>(`${base(id)}/web-security`, { signal })).data,
  })

/** Open findings by severity and by module (open and resolved). */
export const useAssetFindingSummary = (id: string) =>
  useQuery({
    queryKey: assetKeys.findingSummary(id),
    queryFn: async ({ signal }) =>
      (await apiClient.get<FindingSummary>(`${base(id)}/findings/summary`, { signal })).data,
  })

export const useAssetFindings = (id: string, params: ListParams) =>
  useQuery({
    queryKey: assetKeys.findings(id, params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<Paged<AssetFinding>>(`${base(id)}/findings`, {
          params: clean(params),
          signal,
        })
      ).data,
    placeholderData: keepPreviousData,
  })

export const useAssetHistory = (id: string) =>
  useQuery({
    queryKey: assetKeys.history(id),
    queryFn: async ({ signal }) =>
      (await apiClient.get<AssetEvent[]>(`${base(id)}/history`, { signal })).data,
  })

export const useLinkedDomains = (id: string, params: ListParams) =>
  useQuery({
    queryKey: assetKeys.linked(id, params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<Paged<LinkedDomain>>(`${base(id)}/linked-domains`, {
          params: clean(params),
          signal,
        })
      ).data,
    placeholderData: keepPreviousData,
  })

/** Day-by-day totals of one asset (same shape as the AssetScope trends). */
export const useAssetTrends = (id: string, days: TrendDays) =>
  useQuery({
    queryKey: assetKeys.trends(id, days),
    queryFn: async ({ signal }) =>
      (await apiClient.get<WatchListTrends>(`${base(id)}/trends`, { params: { days }, signal }))
        .data,
    placeholderData: keepPreviousData,
  })
