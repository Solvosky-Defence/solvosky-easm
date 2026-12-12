import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import type { MapSeverity } from './api'
import type { SeverityCounts } from './overview-api'

export type ExpiryKind = 'Certificate' | 'Domain'
export type ExpiryUrgency = 'Expired' | 'Critical' | 'Warning' | 'Healthy'

export interface ExpiringItem {
  kind: ExpiryKind
  name: string
  expiresOn: string
  daysLeft: number
  urgency: ExpiryUrgency
  moduleCode: string
  subModuleCode: string
}

/** One day of the last week: found that day by severity, and how many were fixed. */
export interface ChangeDay {
  day: string
  found: SeverityCounts
  fixed: number
}

export interface SurfaceChange {
  findingId: string
  reference: string
  title: string
  severity: MapSeverity
  fixed: boolean
  at: string
  moduleCode: string
  subModuleCode: string
  subModuleName: string
  asset: string
}

export interface ExposedAsset {
  asset: string
  open: SeverityCounts
  worstModuleCode: string
  worstSubModuleCode: string
}

export interface AgeBand {
  label: string
  count: number
}

export interface OldFinding {
  findingId: string
  reference: string
  title: string
  severity: MapSeverity
  daysOpen: number
  moduleCode: string
  subModuleCode: string
}

export interface Insights {
  expiring: ExpiringItem[]
  changeDays: ChangeDay[]
  changes: SurfaceChange[]
  exposedAssets: ExposedAsset[]
  age: AgeBand[]
  oldest: OldFinding[]
}

export function useInsights() {
  return useQuery({
    queryKey: ['dashboard', 'insights'] as const,
    queryFn: async ({ signal }) =>
      (await apiClient.get<Insights>('/dashboard/insights', { signal })).data,
    staleTime: 60_000,
    refetchInterval: 2 * 60_000,
  })
}

/** Link to a module page (route keys are the module and page codes). */
export function pageLink(moduleCode: string, subModuleCode: string): string {
  return `/app/m/${encodeURIComponent(moduleCode)}/${encodeURIComponent(subModuleCode)}`
}
