import { useId, useState } from 'react'
import { cn } from '../../lib/cn'
import { shortDay } from './insight-charts'
import type { ChangeDay } from './insights-api'
import { smoothPath } from './trend-chart'

const W = 700
const H = 150
const PAD = 14
export const FOUND_COLOR = 'var(--chart-1)'
export const FIXED_COLOR = 'var(--chart-4)'

const foundOf = (d: ChangeDay) => d.found.critical + d.found.high + d.found.medium + d.found.low

/**
 * The last 7 days as two smooth lines, found and fixed, with day pills under them. Hover a day (on the chart or
 * its pill) to mark it and show both numbers beside the lines.
 */
export function ChangesChart({ days }: { days: ChangeDay[] }) {
  const id = useId()
  const [hover, setHover] = useState<number | null>(null)
  const n = days.length
  const found = days.map(foundOf)
  const fixed = days.map((d) => d.fixed)
  const max = Math.max(1, ...found, ...fixed)
  const xOf = (i: number) => (n > 1 ? (i / (n - 1)) * W : W / 2)
  const yOf = (v: number) => H - PAD - (v / max) * (H - PAD * 2)
  const line = (values: number[]) => smoothPath(values.map((v, i) => [xOf(i), yOf(v)]))
  const active = hover ?? n - 1

  const onMove = (e: React.MouseEvent<HTMLDivElement>) => {
    const box = e.currentTarget.getBoundingClientRect()
    if (box.width <= 0 || n === 0) return
    setHover(
      Math.min(n - 1, Math.max(0, Math.round(((e.clientX - box.left) / box.width) * (n - 1)))),
    )
  }

  return (
    <div>
      <div
        className="relative h-40"
        role="img"
        aria-label={`Last 7 days: ${found.reduce((s, v) => s + v, 0)} found, ${fixed.reduce((s, v) => s + v, 0)} fixed`}
        onMouseMove={onMove}
        onMouseLeave={() => setHover(null)}
      >
        <svg
          viewBox={`0 0 ${W} ${H}`}
          preserveAspectRatio="none"
          className="absolute inset-0 size-full overflow-visible"
        >
          <defs>
            <linearGradient id={id} x1="0" x2="0" y1="0" y2="1">
              <stop offset="0%" stopColor={FOUND_COLOR} stopOpacity="0.22" />
              <stop offset="100%" stopColor={FOUND_COLOR} stopOpacity="0" />
            </linearGradient>
          </defs>
          {[0.25, 0.5, 0.75, 1].map((f) => (
            <line
              key={f}
              x1="0"
              x2={W}
              y1={PAD + (H - PAD * 2) * (1 - f)}
              y2={PAD + (H - PAD * 2) * (1 - f)}
              stroke="var(--border)"
              strokeDasharray="4 6"
              vectorEffect="non-scaling-stroke"
            />
          ))}
          {n > 1 && <path d={`${line(found)} L${W} ${H} L0 ${H} Z`} fill={`url(#${id})`} />}
          <line
            x1={xOf(active)}
            x2={xOf(active)}
            y1="0"
            y2={H}
            stroke="var(--muted-foreground)"
            strokeOpacity="0.5"
            strokeDasharray="3 4"
            vectorEffect="non-scaling-stroke"
          />
          {n > 1 && (
            <>
              <path
                d={line(fixed)}
                fill="none"
                stroke={FIXED_COLOR}
                strokeWidth="2.5"
                vectorEffect="non-scaling-stroke"
              />
              <path
                d={line(found)}
                fill="none"
                stroke={FOUND_COLOR}
                strokeWidth="2.5"
                vectorEffect="non-scaling-stroke"
              />
            </>
          )}
        </svg>
        {n > 0 && (
          <>
            <Marker
              x={xOf(active) / W}
              y={yOf(found[active]!) / H}
              color={FOUND_COLOR}
              text={`${found[active]} found`}
              up
            />
            <Marker
              x={xOf(active) / W}
              y={yOf(fixed[active]!) / H}
              color={FIXED_COLOR}
              text={`${fixed[active]} fixed`}
            />
          </>
        )}
      </div>
      <div className="mt-2 flex justify-between gap-1">
        {days.map((d, i) => (
          <span
            key={d.day}
            onMouseEnter={() => setHover(i)}
            onMouseLeave={() => setHover(null)}
            className={cn(
              'cursor-default rounded-full border px-2.5 py-0.5 text-[10.5px] transition-colors',
              i === active
                ? 'border-border bg-surface-2 font-semibold text-foreground shadow-sm'
                : 'border-transparent text-muted-foreground hover:text-foreground',
            )}
          >
            {shortDay(d.day)}
          </span>
        ))}
      </div>
    </div>
  )
}

/** A dot on a line and a small pill with its value, above (up) or below the dot. */
function Marker({
  x,
  y,
  color,
  text,
  up = false,
}: {
  x: number
  y: number
  color: string
  text: string
  up?: boolean
}) {
  return (
    <>
      <span
        className="pointer-events-none absolute size-3 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-card shadow"
        style={{ left: `${x * 100}%`, top: `${y * 100}%`, backgroundColor: color }}
        aria-hidden="true"
      />
      <span
        className="pointer-events-none absolute whitespace-nowrap rounded-full px-2 py-0.5 text-[10.5px] font-semibold text-white shadow"
        style={{
          left: `${x * 100}%`,
          top: `${y * 100}%`,
          backgroundColor: color,
          transform: `translate(${x > 0.75 ? 'calc(-100% - 10px)' : '10px'}, ${up ? 'calc(-100% - 6px)' : '6px'})`,
        }}
      >
        {text}
      </span>
    </>
  )
}
