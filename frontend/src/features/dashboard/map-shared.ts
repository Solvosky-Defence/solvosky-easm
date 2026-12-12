import { useQuery } from '@tanstack/react-query'
import type { GeometryCollection, Topology } from 'topojson-specification'
import worldUrl from 'world-atlas/countries-110m.json?url'
import type { MapSeverity, ThreatMapPoint } from './api'

// Natural Earth 1:110m country shapes (world-atlas, public domain), served from our own origin and cached.
export type WorldTopology = Topology<{ countries: GeometryCollection<{ name: string }> }>

export function useWorld() {
  return useQuery({
    queryKey: ['world-atlas', 'countries-110m'] as const,
    queryFn: async ({ signal }) =>
      (await (await fetch(worldUrl, { signal })).json()) as WorldTopology,
    staleTime: Infinity,
    gcTime: Infinity,
  })
}

export const severityColor: Record<MapSeverity | 'none', string> = {
  Critical: '#f43f5e',
  High: '#f97316',
  Medium: '#f59e0b',
  Low: '#38bdf8',
  none: '#2dd4bf',
}

export const severityRank: Record<MapSeverity, number> = { Low: 1, Medium: 2, High: 3, Critical: 4 }

export const legend: { label: string; key: MapSeverity | 'none' }[] = [
  { label: 'Critical', key: 'Critical' },
  { label: 'High', key: 'High' },
  { label: 'Medium', key: 'Medium' },
  { label: 'Low', key: 'Low' },
  { label: 'No open issues', key: 'none' },
]

/** Rank of a place's worst open finding (−1 = none), for sorting and highlighting. */
export function rankOf(severity: MapSeverity | 'none' | null | undefined): number {
  return severity && severity !== 'none' ? severityRank[severity] : -1
}

export function placeName(p: ThreatMapPoint): string {
  return [p.city, p.region, p.country].filter(Boolean).join(', ') || 'Unknown location'
}

/** Country flag from an ISO 3166 alpha-2 code (regional indicator letters); empty when unknown. */
export function flag(code?: string | null): string {
  if (!code || !/^[A-Za-z]{2}$/.test(code)) return ''
  return String.fromCodePoint(...[...code.toUpperCase()].map((c) => 0x1f1e6 + c.charCodeAt(0) - 65))
}
