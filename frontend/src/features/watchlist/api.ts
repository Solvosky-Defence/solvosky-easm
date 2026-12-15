import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import type { ListParams } from '../admin/api'
import type { WatchListItem } from '../workspace/api'

/** Customer Watch List (read-only). The API reads only the organisation in the token. */

export type AssetState = 'New' | 'Active' | 'Inactive'

/** Open alerts by severity. */
export interface AlertCounts {
  critical: number
  high: number
  medium: number
  low: number
  total: number
}

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

export interface WatchListSummary {
  identifiers: number
  verified: number
  pending: number
  rejected: number
  subdomains: number
  newSubdomains: number
  inactiveSubdomains: number
  addresses: number
  /** Identifiers per Watch List tab (keys: see WATCH_LIST_GROUPS). */
  groups: Record<string, number>
  /** Rows on the Subdomains tab (every subdomain found, plus added ones not found yet). */
  subdomainsListed: number
  lastScanAt?: string | null
  openAlerts: AlertCounts
  /** New subdomains per India day, last 30 days (date as yyyy-mm-dd). */
  discovery: { date: string; subdomains: number }[]
  networks: { name: string; count: number }[]
  countries: { name: string; count: number }[]
}

export interface WatchListSubdomain {
  id: string
  name: string
  state: AssetState
  addresses: string[]
  wildcard: boolean
  firstSeenAt: string
  lastSeenAt: string
}

/** A row of the Subdomains tab: a subdomain found under a main domain, or added as an identifier. */
export interface WatchListFoundSubdomain {
  name: string
  domain?: string | null
  state?: AssetState | null
  addresses: string[]
  firstSeenAt?: string | null
  lastSeenAt?: string | null
  addedAsIdentifier: boolean
}

export interface WatchListAddress {
  ip: string
  version: 'IPv4' | 'IPv6'
  hostCount: number
  hosts: string[]
  asn?: string | null
  network?: string | null
  country?: string | null
  city?: string | null
  lastSeenAt?: string | null
}

export type WatchListExportView = 'identifiers' | 'subdomains' | 'addresses'

export const WATCH_LIST_EXPORT_URL = '/watchlist/export'

export const watchListKeys = {
  all: ['watchlist'] as const,
  list: (params: ListParams) => [...watchListKeys.all, 'list', params] as const,
  summary: ['watchlist', 'summary'] as const,
  found: (params: ListParams) => [...watchListKeys.all, 'found-subdomains', params] as const,
  subdomains: (id: string, params: ListParams) =>
    [...watchListKeys.all, id, 'subdomains', params] as const,
  addresses: (id: string, params: ListParams) =>
    [...watchListKeys.all, id, 'addresses', params] as const,
}

/** Drops empty values so they are not sent (the API would treat "" as a filter). */
export function clean(params: ListParams): ListParams {
  return Object.fromEntries(
    Object.entries(params).filter(([, v]) => v !== undefined && v !== ''),
  ) as ListParams
}

export const useWatchList = (params: ListParams) =>
  useQuery({
    queryKey: watchListKeys.list(params),
    queryFn: async ({ signal }) =>
      (await apiClient.get<Paged<WatchListItem>>('/watchlist', { params: clean(params), signal }))
        .data,
    placeholderData: keepPreviousData,
  })

export const useWatchListSummary = () =>
  useQuery({
    queryKey: watchListKeys.summary,
    queryFn: async ({ signal }) =>
      (await apiClient.get<WatchListSummary>('/watchlist/summary', { signal })).data,
  })

export const useWatchListSubdomains = (id: string, params: ListParams) =>
  useQuery({
    queryKey: watchListKeys.subdomains(id, params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<Paged<WatchListSubdomain>>(
          `/watchlist/${encodeURIComponent(id)}/subdomains`,
          { params: clean(params), signal },
        )
      ).data,
    placeholderData: keepPreviousData,
  })

export const useWatchListAddresses = (id: string, params: ListParams) =>
  useQuery({
    queryKey: watchListKeys.addresses(id, params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<Paged<WatchListAddress>>(
          `/watchlist/${encodeURIComponent(id)}/addresses`,
          { params: clean(params), signal },
        )
      ).data,
    placeholderData: keepPreviousData,
  })

/** Every subdomain found under the organisation's domains (the Subdomains tab). */
export const useFoundSubdomains = (params: ListParams) =>
  useQuery({
    queryKey: watchListKeys.found(params),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<Paged<WatchListFoundSubdomain>>('/watchlist/subdomains', {
          params: clean(params),
          signal,
        })
      ).data,
    placeholderData: keepPreviousData,
  })
