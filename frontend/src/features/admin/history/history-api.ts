import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../../lib/api/client'
import { adminKeys } from '../api'
import type { ScanStatus, SubscriptionEvent } from '../api'

/** One module's scans of an organisation. Mirrors ModuleScanSummaryDto (Application/Scanning/ScanSummary.cs). */
export interface ModuleScanSummary {
  moduleCode: string
  scans: number
  succeeded: number
  failed: number
  lastScanAt?: string | null
  lastStatus?: ScanStatus | null
  averageSeconds?: number | null
  findingsOpened: number
  findingsResolved: number
}

/** Scan history summary of one organisation (counts only). Mirrors ScanSummaryDto. */
export interface ScanSummary {
  total: number
  succeeded: number
  partial: number
  failed: number
  cancelled: number
  skipped: number
  active: number
  thisMonth: number
  lastScanAt?: string | null
  modules: ModuleScanSummary[]
}

const base = '/admin/organizations'

export const historyKeys = {
  scanSummary: (id: string) => [...adminKeys.organization(id), 'scan-summary'] as const,
  subscriptionOn: (id: string, date: string) =>
    [...adminKeys.organization(id), 'subscription-on', date] as const,
}

export const useScanSummary = (id: string) =>
  useQuery({
    queryKey: historyKeys.scanSummary(id),
    queryFn: async ({ signal }) =>
      (await apiClient.get<ScanSummary>(`${base}/${id}/scan-summary`, { signal })).data,
    staleTime: 15_000,
  })

/** The subscription at the end of an India day (yyyy-mm-dd); disabled until a date is chosen. */
export const useSubscriptionOn = (id: string, date: string | undefined) =>
  useQuery({
    queryKey: historyKeys.subscriptionOn(id, date ?? ''),
    queryFn: async ({ signal }) =>
      (
        await apiClient.get<SubscriptionEvent>(`${base}/${id}/subscription-on`, {
          params: { date },
          signal,
        })
      ).data,
    enabled: Boolean(date),
    retry: false,
  })
