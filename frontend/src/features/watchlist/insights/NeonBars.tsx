import { useState } from 'react'
import { useReveal } from '../../dashboard/use-reveal'

export interface NeonBar {
  name: string
  value: number
}

/**
 * Neon lollipop bars: a thin track per row, a glowing line growing to the value and a bright dot at its end.
 * Hover or focus a row to highlight it (the others fade) and see its count and share.
 */
export function NeonBars({
  rows,
  color = 'var(--cyan)',
  unit,
}: {
  rows: NeonBar[]
  color?: string
  unit: string
}) {
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)
  const max = Math.max(1, ...rows.map((r) => r.value))
  const total = rows.reduce((sum, r) => sum + r.value, 0)

  if (rows.length === 0) {
    return (
      <div className="grid h-44 place-items-center rounded-lg border border-dashed border-border text-xs text-muted-foreground">
        No data yet
      </div>
    )
  }

  return (
    <ul className="space-y-3 py-1" onMouseLeave={() => setHover(null)}>
      {rows.map((row, i) => {
        const width = (row.value / max) * 100
        const dim = hover !== null && hover !== i
        return (
          <li
            key={row.name}
            tabIndex={0}
            onMouseEnter={() => setHover(i)}
            onFocus={() => setHover(i)}
            onBlur={() => setHover(null)}
            className="grid grid-cols-[minmax(0,8.5rem)_minmax(0,1fr)_auto] items-center gap-3 rounded-md px-1 text-[12px] outline-none transition-opacity focus-visible:ring-2 focus-visible:ring-ring"
            style={{ opacity: dim ? 0.35 : 1 }}
          >
            <span className="truncate text-muted-foreground" title={row.name}>
              {row.name}
            </span>
            <span className="relative h-3">
              <span className="absolute inset-x-0 top-1/2 h-px -translate-y-1/2 bg-border" />
              <span
                className="absolute left-0 top-1/2 h-[3px] -translate-y-1/2 rounded-full transition-[width] duration-1000 ease-out motion-reduce:transition-none"
                style={{
                  width: shown ? `${width}%` : '0%',
                  background: `linear-gradient(90deg, transparent, ${color})`,
                  boxShadow: `0 0 8px ${color}`,
                }}
              />
              <span
                className="absolute top-1/2 size-2.5 -translate-x-1/2 -translate-y-1/2 rounded-full bg-white transition-[left] duration-1000 ease-out motion-reduce:transition-none"
                style={{ left: shown ? `${width}%` : '0%', boxShadow: `0 0 6px 2px ${color}` }}
              />
            </span>
            <span className="w-16 text-right tabular-nums">
              {hover === i ? (
                <span role="status" className="font-semibold">
                  {Math.round((row.value / Math.max(total, 1)) * 100)}%
                </span>
              ) : (
                <>
                  <b>{row.value.toLocaleString('en-IN')}</b>{' '}
                  <span className="text-[10.5px] text-muted-foreground">{unit}</span>
                </>
              )}
            </span>
          </li>
        )
      })}
    </ul>
  )
}
