import { cn } from '../../lib/cn'
import type { SeverityCounts } from './overview-api'
import { SEVERITIES, shares } from './severity'
import { useReveal } from './use-reveal'

/** One bar split by severity; it grows in from the left when it first appears. */
export function SeverityBar({ counts, className }: { counts: SeverityCounts; className?: string }) {
  const share = shares(counts)
  const shown = useReveal()
  return (
    <div
      className={cn('flex overflow-hidden rounded-full bg-surface-2', className)}
      role="img"
      aria-label={SEVERITIES.map((s) => `${s.label} ${counts[s.key]}`).join(', ')}
    >
      {SEVERITIES.map((s) =>
        share[s.key] > 0 ? (
          <span
            key={s.key}
            className="transition-[width] duration-1000 ease-out motion-reduce:transition-none"
            style={{ width: shown ? `${share[s.key]}%` : '0%', backgroundColor: s.color }}
          />
        ) : null,
      )}
    </div>
  )
}
