import type { WatchListSummary } from '../api'
import { breakdown, groupTotal, WATCH_LIST_CATEGORIES } from '../groups'
import type { WatchListGroup } from '../groups'
import type { WatchListTrends } from './api'

/** What a card does when it is clicked: open a tab of the table, or jump to the attack surface map. */
export type KpiAction = { kind: 'tab'; group: WatchListGroup } | { kind: 'map' } | { kind: 'none' }

export interface Kpi {
  key: string
  label: string
  value: number
  /** Shown instead of the number (e.g. "92%"). */
  display?: string
  /** Ring fill, 0–100. */
  percent: number
  ringLabel: string
  detail: string
  series: number[]
  /** Theme colour of the ring and sparkline. */
  color: string
  action: KpiAction
}

const pct = (part: number, whole: number) => (whole > 0 ? Math.round((part / whole) * 100) : 0)
const n = (value: number) => value.toLocaleString('en-IN')

function sumSeries(trends: WatchListTrends | undefined, groups: readonly string[]): number[] {
  if (!trends) return []
  return trends.days.map((_, i) => groups.reduce((sum, g) => sum + (trends.groups[g]?.[i] ?? 0), 0))
}

/** "+3 in 30 days", "−1 in 7 days" or "No change in 30 days" for a running series. */
export function deltaText(
  series: number[],
  days: number,
): { text: string; direction: 'up' | 'down' | 'flat' } {
  const first = series[0] ?? 0
  const last = series.at(-1) ?? 0
  const change = last - first
  if (series.length < 2 || change === 0)
    return { text: `No change in ${days} days`, direction: 'flat' }
  return change > 0
    ? { text: `+${n(change)} in ${days} days`, direction: 'up' }
    : { text: `−${n(-change)} in ${days} days`, direction: 'down' }
}

/** The eight AssetScope cards from the summary and the day-by-day trends (pure, unit-tested). */
export function buildKpis(summary: WatchListSummary, trends: WatchListTrends | undefined): Kpi[] {
  const total = summary.identifiers
  const coverage = pct(summary.verified, total)
  const located = summary.countries.reduce((sum, c) => sum + c.count, 0)
  const urgent = summary.openAlerts.critical + summary.openAlerts.high
  const liveAndInactive = summary.subdomains + summary.inactiveSubdomains

  const categories: Kpi[] = WATCH_LIST_CATEGORIES.map((c) => {
    const value = groupTotal(summary.groups, c.groups)
    return {
      key: c.label,
      label: c.label,
      value,
      percent: pct(value, total),
      ringLabel: 'of assets',
      detail: breakdown(summary.groups, c.groups),
      series: sumSeries(trends, c.groups),
      color: `var(--${c.accent})`,
      action: { kind: 'tab', group: c.groups[0]! },
    }
  })

  return [
    {
      key: 'total',
      label: 'Total assets',
      value: total,
      percent: coverage,
      ringLabel: 'verified',
      detail: `${n(summary.verified)} active · ${n(summary.pending)} pending · ${n(summary.rejected)} rejected`,
      series: trends?.assets ?? [],
      color: 'var(--primary)',
      action: { kind: 'tab', group: 'domains' },
    },
    ...categories,
    {
      key: 'subdomains',
      label: 'Subdomains found',
      value: summary.subdomains,
      percent: pct(summary.subdomains, liveAndInactive),
      ringLabel: 'live',
      detail: `${n(summary.newSubdomains)} new · ${n(summary.inactiveSubdomains)} inactive`,
      series: trends?.subdomains ?? [],
      color: 'var(--cyan)',
      action: { kind: 'tab', group: 'subdomains' },
    },
    {
      key: 'addresses',
      label: 'Public IP addresses',
      value: summary.addresses,
      percent: pct(located, summary.addresses),
      ringLabel: 'located',
      detail: `${n(summary.networks.length)} networks · ${n(summary.countries.length)} countries`,
      series: trends?.addresses ?? [],
      color: 'var(--info)',
      action: { kind: 'tab', group: 'ip-addresses' },
    },
    {
      key: 'alerts',
      label: 'Open alerts',
      value: summary.openAlerts.total,
      percent: pct(urgent, summary.openAlerts.total),
      ringLabel: 'urgent',
      detail:
        urgent > 0 ? `${n(urgent)} critical or high need attention` : 'No critical or high alerts',
      series: trends?.openAlerts ?? [],
      color: urgent > 0 ? 'var(--critical)' : 'var(--emerald)',
      action: { kind: 'map' },
    },
    {
      key: 'coverage',
      label: 'Monitoring coverage',
      value: coverage,
      display: `${coverage}%`,
      percent: coverage,
      ringLabel: 'verified',
      detail: `${n(summary.verified)} of ${n(total)} identifiers verified`,
      series: trends ? trends.assets.map((a, i) => pct(trends.verified[i] ?? 0, a)) : [],
      color: coverage === 100 ? 'var(--emerald)' : 'var(--amber)',
      action: { kind: 'none' },
    },
  ]
}
