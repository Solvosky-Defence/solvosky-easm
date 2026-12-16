import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiClient } from '../../../lib/api/client'

export const TREND_RANGES = [
  { days: 7, label: '7D', name: 'Last 7 days' },
  { days: 30, label: '30D', name: 'Last 30 days' },
  { days: 90, label: '90D', name: 'Last 90 days' },
] as const

export type TrendDays = (typeof TREND_RANGES)[number]['days']

/** Running totals at the end of each India day, oldest first (dates as yyyy-mm-dd). */
export interface WatchListTrends {
  days: string[]
  assets: number[]
  verified: number[]
  groups: Record<string, number[]>
  subdomains: number[]
  addresses: number[]
  openAlerts: number[]
  urgentAlerts: number[]
  /** New subdomains found on each day (not a running total). */
  newSubdomains: number[]
}

export const useWatchListTrends = (days: TrendDays) =>
  useQuery({
    queryKey: ['watchlist', 'trends', days] as const,
    queryFn: async ({ signal }) =>
      (await apiClient.get<WatchListTrends>('/watchlist/trends', { params: { days }, signal }))
        .data,
    placeholderData: keepPreviousData,
  })
