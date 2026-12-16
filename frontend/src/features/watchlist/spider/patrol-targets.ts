/** Which assets the spider checks on its round, in what order and for how long (pure, unit-tested). */
import type { AlertCounts } from '../api'
import { RISK_COLOR, riskOf } from '../graph/layout'
import type { SpiderNode } from './api'
import { SPIDER } from './layout'
import type { Point } from './web-geometry'

/** At most this many assets are checked per round. */
export const MAX_CHECKS = 5

export interface PatrolTarget {
  /** Name of the asset, for the status line. */
  label: string
  alerts: AlertCounts
  /** Where the spider stops: just left of the card. */
  at: Point
  /** The card, for the ring that pulses while it is checked. */
  box: { x: number; y: number; width: number; height: number }
  /** Risk colour of the asset. */
  color: string
  /** Seconds the spider spends checking it. */
  dwell: number
}

/** Weight that puts the riskiest first: one critical outranks any number of lower alerts below 1,000. */
export function riskWeight(a: AlertCounts): number {
  return a.critical * 1e9 + a.high * 1e6 + a.medium * 1e3 + a.low
}

/** Longer checks for riskier assets. */
export function dwellFor(alerts: AlertCounts): number {
  const risk = riskOf(alerts)
  if (risk === 'critical') return 3
  if (risk === 'high') return 2.2
  return 1.4
}

/**
 * The assets of a column the spider checks: riskiest first (list order breaks ties), at most <MAX_CHECKS>, each
 * with where to stop, its card and how long to stay.
 */
export function patrolTargets(
  nodes: SpiderNode[],
  tops: number[],
  x: number,
  width: number,
): PatrolTarget[] {
  return nodes
    .map((node, i) => ({ node, top: tops[i]! }))
    .sort((a, b) => riskWeight(b.node.alerts) - riskWeight(a.node.alerts))
    .slice(0, MAX_CHECKS)
    .map(({ node, top }) => ({
      label: node.label,
      alerts: node.alerts,
      at: { x: x - 10, y: top + SPIDER.cardHeight / 2 },
      box: { x, y: top, width, height: SPIDER.cardHeight },
      color: RISK_COLOR[riskOf(node.alerts)],
      dwell: dwellFor(node.alerts),
    }))
}
