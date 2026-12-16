import { useId, useState } from 'react'
import type { MouseEvent } from 'react'
import { formatDay } from '../format'

const W = 120
const H = 40
const PAD = 3

/** Points of a series scaled into the sparkline box (flat series sit in the middle). Exported for tests. */
export function sparkPoints(series: number[]): { x: number; y: number }[] {
  if (series.length === 0) return []
  const min = Math.min(...series)
  const max = Math.max(...series)
  const span = max - min
  const step = series.length > 1 ? (W - PAD * 2) / (series.length - 1) : 0
  return series.map((v, i) => ({
    x: PAD + i * step,
    y: span === 0 ? H / 2 : PAD + (1 - (v - min) / span) * (H - PAD * 2),
  }))
}

/**
 * Trend line of a card with a soft area under it. Hovering shows the day and its value with a guide line, so the
 * trend can be read exactly, not only seen.
 */
export function Sparkline({
  series,
  days,
  color,
  label,
}: {
  series: number[]
  days: string[]
  color: string
  label: string
}) {
  const [hover, setHover] = useState<number | null>(null)
  const gradient = `spark-${useId().replace(/[^a-zA-Z0-9]/g, '')}`
  const points = sparkPoints(series)
  if (points.length < 2) return <div className="h-10 w-[120px]" aria-hidden="true" />

  const line = points
    .map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`)
    .join(' ')
  const area = `${line} L${points.at(-1)!.x.toFixed(1)},${H} L${points[0]!.x.toFixed(1)},${H} Z`
  const point = hover !== null ? points[hover] : undefined

  function onMove(e: MouseEvent<SVGSVGElement>) {
    const box = e.currentTarget.getBoundingClientRect()
    const x = ((e.clientX - box.left) / box.width) * W
    const index = Math.round(((x - PAD) / (W - PAD * 2)) * (points.length - 1))
    setHover(Math.max(0, Math.min(points.length - 1, index)))
  }

  return (
    <div className="relative">
      <svg
        viewBox={`0 0 ${W} ${H}`}
        className="h-10 w-[120px] overflow-visible"
        role="img"
        aria-label={`${label} trend: ${series[0]} to ${series.at(-1)}`}
        onMouseMove={onMove}
        onMouseLeave={() => setHover(null)}
      >
        <defs>
          <linearGradient id={gradient} x1="0" x2="0" y1="0" y2="1">
            <stop offset="0%" stopColor={color} stopOpacity="0.35" />
            <stop offset="100%" stopColor={color} stopOpacity="0" />
          </linearGradient>
        </defs>
        <path d={area} fill={`url(#${gradient})`} />
        <path
          d={line}
          fill="none"
          stroke={color}
          strokeWidth="2"
          strokeLinejoin="round"
          strokeLinecap="round"
        />
        {point && (
          <>
            <line
              x1={point.x}
              x2={point.x}
              y1={0}
              y2={H}
              stroke="var(--border)"
              strokeDasharray="2 2"
            />
            <circle
              cx={point.x}
              cy={point.y}
              r="3.5"
              fill="var(--card)"
              stroke={color}
              strokeWidth="2"
            />
          </>
        )}
      </svg>
      {hover !== null && (
        <span
          role="status"
          className="pointer-events-none absolute -top-7 right-0 whitespace-nowrap rounded-md border border-border bg-popover px-2 py-0.5 text-[11px] font-medium text-popover-foreground shadow-lg"
        >
          {formatDay(`${days[hover]}T12:00:00+05:30`)}: {series[hover]!.toLocaleString('en-IN')}
        </span>
      )}
    </div>
  )
}
