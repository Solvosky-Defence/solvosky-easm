import { RISK_COLOR, riskOf } from '../graph/layout'
import type { PatrolTarget } from './patrol-targets'
import { statusAt } from './spider-status'
import type { SpiderRound } from './spider-round'

const KIND_DOT = {
  checking: undefined,
  spinning: 'var(--violet)',
  patrolling: 'var(--cyan)',
} as const

/**
 * The live status line in the corner of the map: what the spider is checking right now and that asset's alerts,
 * or what it is doing between checks, plus when the map last refreshed. When the animation is off it says so.
 */
export function SpiderStatusLine({
  round,
  targets,
  fraction,
  organization,
  motion,
  updatedAt,
}: {
  round: SpiderRound
  targets: PatrolTarget[]
  /** Where the spider is in its round, or null when nothing moves. */
  fraction: number | null
  organization: string
  motion: boolean
  /** When the map data was last fetched (ms). */
  updatedAt: number
}) {
  const status = fraction === null ? undefined : statusAt(round, targets, fraction, organization)
  const dot = status?.target
    ? RISK_COLOR[riskOf(status.target.alerts)]
    : status
      ? KIND_DOT[status.kind]
      : 'var(--muted-foreground)'
  const text =
    status?.text ??
    (motion
      ? `Watching ${targets.length.toLocaleString('en-IN')} assets`
      : 'Monitoring animation is off')

  return (
    <div
      className="pointer-events-none flex max-w-[min(560px,90%)] items-center gap-2 rounded-lg border border-border bg-card/90 px-3 py-1.5 text-[12px] shadow-sm backdrop-blur"
      data-testid="spider-status"
    >
      <span
        className="size-2 shrink-0 animate-pulse rounded-full motion-reduce:animate-none"
        style={{ background: dot }}
        aria-hidden="true"
      />
      <span className="truncate font-medium">{text}</span>
      {updatedAt > 0 && (
        <span className="shrink-0 text-muted-foreground">
          · Updated{' '}
          {new Date(updatedAt).toLocaleTimeString('en-IN', {
            hour: '2-digit',
            minute: '2-digit',
            timeZone: 'Asia/Kolkata',
          })}
        </span>
      )}
    </div>
  )
}
