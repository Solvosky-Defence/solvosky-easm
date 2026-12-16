/** What the spider is doing at a moment of its round, for the live status line (pure, unit-tested). */
import type { AlertCounts } from '../api'
import type { PatrolTarget } from './patrol-targets'
import type { SpiderRound } from './spider-round'

export type StatusKind = 'checking' | 'spinning' | 'patrolling'

export interface SpiderStatus {
  kind: StatusKind
  text: string
  /** The asset being checked, when checking. */
  target?: PatrolTarget
}

/** "3 critical alerts", "1 high alert", or "no open alerts": the most severe level only, so the line stays short. */
export function alertPhrase(alerts: AlertCounts): string {
  const levels: [number, string][] = [
    [alerts.critical, 'critical'],
    [alerts.high, 'high'],
    [alerts.medium, 'medium'],
    [alerts.low, 'low'],
  ]
  const top = levels.find(([n]) => n > 0)
  if (!top) return 'no open alerts'
  const [n, level] = top
  return `${n.toLocaleString('en-IN')} ${level} alert${n === 1 ? '' : 's'}`
}

/**
 * The status at <fraction> (0–1) of the round: checking an asset (with its alerts), spinning a web, or walking
 * between them.
 */
export function statusAt(
  round: SpiderRound,
  targets: PatrolTarget[],
  fraction: number,
  organization: string,
): SpiderStatus {
  const checking = round.checks.findIndex((w) => fraction >= w.start && fraction < w.end)
  const target = targets[checking]
  if (target) {
    return {
      kind: 'checking',
      text: `Checking ${target.label} · ${alertPhrase(target.alerts)}`,
      target,
    }
  }

  const spinning = round.spinning.findIndex((w) => fraction >= w.start && fraction < w.end)
  if (spinning === 0) return { kind: 'spinning', text: `Spinning the web around ${organization}` }
  if (spinning > 0) return { kind: 'spinning', text: 'Strengthening the outer webs' }

  const next = round.checks.findIndex((w) => fraction < w.start)
  return {
    kind: 'patrolling',
    text:
      next >= 0 && targets[next] ? `On the way to ${targets[next].label}` : 'Patrolling the web',
  }
}
