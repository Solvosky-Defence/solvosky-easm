import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../lib/api/client'

export type MapSeverity = 'Info' | 'Low' | 'Medium' | 'High' | 'Critical'

/** One place on the Global Threat Map (the organisation's assets whose IPs are located there). */
export interface ThreatMapPoint {
  latitude: number
  longitude: number
  city?: string | null
  region?: string | null
  country?: string | null
  countryCode?: string | null
  assets: number
  addresses: number
  openFindings: number
  maxSeverity?: MapSeverity | null
  hosts: string[]
  ips: string[]
  networks: string[]
}

export interface ThreatMap {
  points: ThreatMapPoint[]
  locatedAddresses: number
  pendingAddresses: number
  countries: number
  updatedAt?: string | null
}

export function useThreatMap() {
  return useQuery({
    queryKey: ['dashboard', 'threat-map'] as const,
    queryFn: async ({ signal }) =>
      (await apiClient.get<ThreatMap>('/dashboard/threat-map', { signal })).data,
    staleTime: 60_000,
    refetchInterval: 5 * 60_000, // new IP locations arrive from the Worker every 15 minutes
  })
}
