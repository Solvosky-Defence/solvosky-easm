import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'
import type { MapSeverity } from './api'

export interface SeverityCounts {
  critical: number
  high: number
  medium: number
  low: number
  total: number
}

/** Security rating out of 100 with its letter grade (A–F) and word (Excellent … Poor). */
export interface PostureRating {
  score: number
  grade: 'A' | 'B' | 'C' | 'D' | 'F'
  label: string
}

export interface ModulePosture {
  code: string
  name: string
  description?: string | null
  iconKey: string
  routeKey: string
  status: string
  firstPage?: string | null
  /** Null until the module's first finished scan. */
  rating?: PostureRating | null
  open: SeverityCounts
  lastScanAt?: string | null
}

/** One day: found and fixed that day, and open at its end by severity. */
export interface TrendPoint {
  day: string
  opened: number
  resolved: number
  open: SeverityCounts
}

export interface TopRisk {
  id: string
  reference: string
  title: string
  severity: MapSeverity
  moduleCode: string
  subModuleCode: string
  firstSeenAt: string
}

export interface Overview {
  /** Null until the organisation's first finished scan. */
  rating?: PostureRating | null
  open: SeverityCounts
  assets: number
  newLast7Days: number
  resolvedLast30Days: number
  lastScanAt?: string | null
  modules: ModulePosture[]
  trend: TrendPoint[]
  topRisks: TopRisk[]
}

export function useOverview() {
  return useQuery({
    queryKey: ['dashboard', 'overview'] as const,
    queryFn: async ({ signal }) =>
      (await apiClient.get<Overview>('/dashboard/overview', { signal })).data,
    staleTime: 60_000,
    refetchInterval: 2 * 60_000, // scans finish in the background
  })
}
