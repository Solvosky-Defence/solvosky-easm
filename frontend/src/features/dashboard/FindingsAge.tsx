import { useState } from 'react'
import { CountUp } from './CountUp'
import { percentOf } from './insight-charts'
import type { AgeBand, OldFinding } from './insights-api'
import { OldestFindings } from './OldestFindings'
import { useReveal } from './use-reveal'

// Each age band by its label (as the API names it): younger is better, so calm colours for fresh findings and warm
// to red for the ones waiting longest. Bands are matched by name, never by position, so a missing band changes nothing.
const BANDS: Record<string, { color: string; older: boolean }> = {
  'Under 7 days': { color: 'var(--chart-4)', older: false },
  '7–30 days': { color: 'var(--chart-3)', older: false },
  '30–90 days': { color: 'var(--sev-medium)', older: true },
  'Over 90 days': { color: 'var(--sev-critical)', older: true },
}
const color = (band: AgeBand) => BANDS[band.label]?.color ?? 'var(--muted-foreground)'

/**
 * How long open findings have waited: the total, one split bar of all findings by age, and a progress row per age
 * band ("40 / 647"). Hover a band to highlight it; the oldest serious findings are listed under it.
 */
export function FindingsAge({ bands, oldest }: { bands: AgeBand[]; oldest: OldFinding[] }) {
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)
  const total = bands.reduce((s, b) => s + b.count, 0)
  const older = bands.filter((b) => BANDS[b.label]?.older).reduce((s, b) => s + b.count, 0)

  return (
    <div className="space-y-4" onMouseLeave={() => setHover(null)}>
      <div className="flex items-end justify-between gap-3">
        <div>
          <p className="font-display text-4xl font-bold leading-none tabular-nums">
            <CountUp value={total} />
          </p>
          <p className="mt-1 text-[11px] text-muted-foreground">open findings</p>
        </div>
        <span
          className="rounded-full px-2.5 py-1 text-[11px] font-semibold"
          style={{
            color: older > 0 ? 'var(--sev-critical)' : 'var(--chart-4)',
            backgroundColor: `color-mix(in oklab, ${older > 0 ? 'var(--sev-critical)' : 'var(--chart-4)'} 14%, transparent)`,
          }}
        >
          {older} over 30 days
        </span>
      </div>

      <div
        className="flex h-3 gap-0.5 overflow-hidden rounded-full bg-surface-2"
        role="img"
        aria-label={`Findings age: ${bands.map((b) => `${b.label} ${b.count}`).join(', ')}`}
      >
        {bands.map((b, i) =>
          b.count > 0 ? (
            <span
              key={b.label}
              onMouseEnter={() => setHover(i)}
              className="h-full transition-[width,opacity] duration-1000 ease-out first:rounded-l-full last:rounded-r-full motion-reduce:transition-none"
              style={{
                width: shown ? `${(b.count / Math.max(1, total)) * 100}%` : '0%',
                backgroundColor: color(b),
                opacity: hover !== null && hover !== i ? 0.35 : 1,
              }}
            />
          ) : null,
        )}
      </div>

      <ul className="space-y-1">
        {bands.map((b, i) => (
          <li
            key={b.label}
            data-band={b.label}
            onMouseEnter={() => setHover(i)}
            className="rounded-lg px-2 py-1.5 transition-colors"
            style={{ backgroundColor: hover === i ? 'var(--accent)' : undefined }}
          >
            <span className="flex items-center gap-2 text-[12px]">
              <span
                className="size-2 rounded-full"
                style={{ backgroundColor: color(b) }}
                aria-hidden="true"
              />
              <span className="flex-1">{b.label}</span>
              <span className="tabular-nums text-muted-foreground">
                <span className="font-semibold text-foreground">{b.count}</span>/{total}
              </span>
              <span className="w-9 text-right font-semibold tabular-nums">
                {percentOf(b.count, total)}%
              </span>
            </span>
            <span className="mt-1.5 block h-1.5 overflow-hidden rounded-full bg-surface-2">
              <span
                className="block h-full rounded-full transition-[width] duration-1000 ease-out motion-reduce:transition-none"
                style={{
                  width: shown ? `${percentOf(b.count, total)}%` : '0%',
                  backgroundColor: color(b),
                }}
              />
            </span>
          </li>
        ))}
      </ul>

      <OldestFindings findings={oldest} />
    </div>
  )
}
