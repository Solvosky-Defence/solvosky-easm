import type { AlertCounts } from '../api'

export type Risk = 'critical' | 'high' | 'medium' | 'low' | 'none'

/** Highest severity with open alerts ("none" when clean). */
export function riskOf(alerts: AlertCounts | null | undefined): Risk {
  if (!alerts) return 'none'
  if (alerts.critical > 0) return 'critical'
  if (alerts.high > 0) return 'high'
  if (alerts.medium > 0) return 'medium'
  if (alerts.low > 0) return 'low'
  return 'none'
}

/** Status colours (theme tokens); "none" is the calm series colour, so red always means risk. */
export const RISK_COLOR: Record<Risk, string> = {
  critical: 'var(--critical)',
  high: 'var(--high)',
  medium: 'var(--medium)',
  low: 'var(--low)',
  none: 'var(--cyan)',
}

export const RISK_LABEL: Record<Risk, string> = {
  critical: 'Critical',
  high: 'High',
  medium: 'Medium',
  low: 'Low',
  none: 'No open alerts',
}

/** "2 C · 1 H" for the chips on a card; empty when there are no alerts. */
export function alertShort(alerts: AlertCounts): string {
  return [
    [alerts.critical, 'C'],
    [alerts.high, 'H'],
    [alerts.medium, 'M'],
    [alerts.low, 'L'],
  ]
    .filter(([n]) => Number(n) > 0)
    .map(([n, s]) => `${Number(n).toLocaleString('en-IN')} ${s}`)
    .join(' · ')
}

/** Shortens a long host name in the middle, keeping its ending readable. */
export function shorten(text: string, max = 40): string {
  if (text.length <= max) return text
  const keep = max - 1
  const head = Math.ceil(keep / 2)
  return `${text.slice(0, head)}…${text.slice(text.length - (keep - head))}`
}
