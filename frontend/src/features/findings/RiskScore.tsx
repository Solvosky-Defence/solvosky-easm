import { cn } from '../../lib/cn'
import { riskBand } from './queue-options'
import type { RiskBand } from './queue-options'

const BAR: Record<RiskBand, string> = {
  critical: 'bg-critical',
  high: 'bg-high',
  medium: 'bg-medium',
  low: 'bg-low',
  none: 'bg-muted-foreground/40',
}

/** Risk 0–100 as a number with a short bar; "—" for findings that are no longer open. */
export function RiskScore({ risk }: { risk: number }) {
  if (risk <= 0) {
    return (
      <span className="text-muted-foreground" title="Only open findings carry risk">
        —
      </span>
    )
  }
  const band = riskBand(risk)
  return (
    <span className="inline-flex items-center gap-2" title={`Risk ${risk} of 100`}>
      <span className="w-7 text-right font-semibold tabular-nums">{risk}</span>
      <span className="h-1.5 w-12 overflow-hidden rounded-full bg-surface-2" aria-hidden="true">
        <span
          className={cn('block h-full rounded-full', BAR[band])}
          style={{ width: `${risk}%` }}
        />
      </span>
    </span>
  )
}
