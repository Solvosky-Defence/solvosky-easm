import { useQuery } from '@tanstack/react-query'
import { apiClient } from '../../../lib/api/client'
import type { WatchListItem } from '../../workspace/api'
import type { AlertCounts, AssetState } from '../api'

export interface GraphChild {
  name: string
  kind: 'subdomain' | 'ip' | 'host'
  state?: AssetState | null
  alerts: AlertCounts
}

export interface GraphNode {
  id: string
  type: string
  value: string
  status: WatchListItem['status']
  alerts: AlertCounts
  subdomains: number
  addresses: number
  children: GraphChild[]
  childrenTotal: number
}

export interface WatchListGraph {
  identifiers: GraphNode[]
  identifiersTotal: number
}

/** Attack-surface map: identifiers with the most open alerts and what was found under each. */
export const useWatchListGraph = () =>
  useQuery({
    queryKey: ['watchlist', 'graph'] as const,
    queryFn: async ({ signal }) =>
      (await apiClient.get<WatchListGraph>('/watchlist/graph', { signal })).data,
  })
