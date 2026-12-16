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

export const MAP = {
  width: 1000,
  hubX: 170,
  cardX: 560,
  cardWidth: 420,
  cardHeight: 28,
  rowGap: 36,
  padY: 34,
  minHeight: 340,
} as const

export interface Placed {
  y: number
  path: string
}

/** Height of the map for a number of rows (one row per child, plus the "more" row). */
export function mapHeight(rows: number): number {
  return Math.max(MAP.minHeight, MAP.padY * 2 + rows * MAP.rowGap)
}

/**
 * Positions of the child cards (stacked on the right, centred on the hub) and the curved link from the hub to each:
 * a cubic Bézier that leaves the hub horizontally and arrives flat at the card, like a fanned cable bundle.
 */
export function placeChildren(count: number, height: number): Placed[] {
  const hubY = height / 2
  const block = count * MAP.rowGap
  const top = hubY - block / 2
  const startX = MAP.hubX + 38
  const endX = MAP.cardX
  return Array.from({ length: count }, (_, i) => {
    const y = top + i * MAP.rowGap + (MAP.rowGap - MAP.cardHeight) / 2
    const cy = y + MAP.cardHeight / 2
    const bend = (endX - startX) * 0.55
    return {
      y,
      path: `M${startX},${hubY.toFixed(1)} C${(startX + bend).toFixed(1)},${hubY.toFixed(1)} ${(endX - bend).toFixed(1)},${cy.toFixed(1)} ${endX},${cy.toFixed(1)}`,
    }
  })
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
