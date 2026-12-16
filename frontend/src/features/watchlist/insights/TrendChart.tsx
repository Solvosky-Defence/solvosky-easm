import { useId, useState } from 'react'
import type { MouseEvent } from 'react'
import { formatDay } from '../format'
import { useReveal } from '../../dashboard/use-reveal'
import { niceMax, shortDay, smoothLine, xLabelIndexes, yTicks } from './scale'

export interface TrendSeries {
  name: string
  values: number[]
  color: string
}

const W = 520
const H = 200
const PAD = { left: 36, right: 12, top: 14, bottom: 26 }

/**
 * Area trend for one unit (e.g. subdomains, or alerts total and urgent): gridlines from zero, a smooth line per
 * series with a soft gradient under the first, the line drawing in on load, and a crosshair with every series'
 * value for the hovered day. One y axis only.
 */
export function TrendChart({
  days,
  series,
  label,
}: {
  days: string[]
  series: TrendSeries[]
  label: string
}) {
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)
  const gradient = `trend-${useId().replace(/[^a-zA-Z0-9]/g, '')}`
  const length = days.length
  if (length < 2) {
    return (
      <div className="grid h-[200px] place-items-center rounded-lg border border-dashed border-border text-xs text-muted-foreground">
        Trend appears after the next scans
      </div>
    )
  }

  const max = niceMax(Math.max(0, ...series.flatMap((s) => s.values)))
  const plotW = W - PAD.left - PAD.right
  const plotH = H - PAD.top - PAD.bottom
  const floor = PAD.top + plotH
  const x = (i: number) => PAD.left + (i / (length - 1)) * plotW
  const y = (v: number) => PAD.top + (1 - v / max) * plotH
  const paths = series.map((s) => {
    const points = s.values.map((v, i) => ({ x: x(i), y: y(v) }))
    const line = smoothLine(points, floor)
    return {
      ...s,
      line,
      area: `${line} L${x(length - 1).toFixed(1)},${floor} L${x(0).toFixed(1)},${floor} Z`,
    }
  })

  function onMove(e: MouseEvent<SVGSVGElement>) {
    const box = e.currentTarget.getBoundingClientRect()
    const px = ((e.clientX - box.left) / box.width) * W
    const index = Math.round(((px - PAD.left) / plotW) * (length - 1))
    setHover(Math.max(0, Math.min(length - 1, index)))
  }

  return (
    <div className="relative">
      <svg
        viewBox={`0 0 ${W} ${H}`}
        className="w-full"
        role="img"
        aria-label={`${label}: ${series.map((s) => `${s.name} ${s.values[0]} to ${s.values.at(-1)}`).join(', ')}`}
        onMouseMove={onMove}
        onMouseLeave={() => setHover(null)}
      >
        <defs>
          <linearGradient id={gradient} x1="0" x2="0" y1="0" y2="1">
            <stop offset="0%" stopColor={series[0]?.color} stopOpacity="0.32" />
            <stop offset="100%" stopColor={series[0]?.color} stopOpacity="0" />
          </linearGradient>
        </defs>
        {yTicks(max).map((t) => (
          <g key={t}>
            <line
              x1={PAD.left}
              x2={W - PAD.right}
              y1={y(t)}
              y2={y(t)}
              stroke="var(--border)"
              strokeDasharray={t === 0 ? undefined : '3 4'}
            />
            <text
              x={PAD.left - 6}
              y={y(t) + 3}
              textAnchor="end"
              className="fill-muted-foreground text-[10px] tabular-nums"
            >
              {t.toLocaleString('en-IN')}
            </text>
          </g>
        ))}
        {xLabelIndexes(length).map((i) => (
          <text
            key={i}
            x={x(i)}
            y={H - 8}
            textAnchor={i === 0 ? 'start' : i === length - 1 ? 'end' : 'middle'}
            className="fill-muted-foreground text-[10px]"
          >
            {shortDay(days[i]!)}
          </text>
        ))}
        {paths[0] && (
          <path
            d={paths[0].area}
            fill={`url(#${gradient})`}
            className="transition-opacity duration-700"
            opacity={shown ? 1 : 0}
          />
        )}
        {paths.map((p) => (
          <path
            key={p.name}
            d={p.line}
            fill="none"
            stroke={p.color}
            strokeWidth="2.2"
            strokeLinecap="round"
            pathLength={100}
            strokeDasharray="100"
            strokeDashoffset={shown ? 0 : 100}
            className="transition-[stroke-dashoffset] duration-1000 ease-out motion-reduce:transition-none"
            style={{ filter: `drop-shadow(0 0 4px ${p.color})` }}
          />
        ))}
        {paths.map((p) => {
          const last = p.values.at(-1) ?? 0
          return (
            <g
              key={`end-${p.name}`}
              opacity={shown ? 1 : 0}
              className="transition-opacity delay-700 duration-500"
            >
              <circle
                cx={x(length - 1)}
                cy={y(last)}
                r="7"
                fill={p.color}
                opacity="0.25"
                className="threat-pulse"
              />
              <circle
                cx={x(length - 1)}
                cy={y(last)}
                r="3.5"
                fill="#fff"
                style={{ filter: `drop-shadow(0 0 4px ${p.color})` }}
              />
            </g>
          )
        })}
        {hover !== null && (
          <g>
            <line
              x1={x(hover)}
              x2={x(hover)}
              y1={PAD.top}
              y2={floor}
              stroke="var(--muted-foreground)"
              strokeDasharray="3 3"
            />
            {series.map((s) => (
              <circle
                key={s.name}
                cx={x(hover)}
                cy={y(s.values[hover] ?? 0)}
                r="4"
                fill="var(--card)"
                stroke={s.color}
                strokeWidth="2"
              />
            ))}
          </g>
        )}
      </svg>
      {hover !== null && (
        <div
          role="status"
          className="pointer-events-none absolute top-1 rounded-lg border border-border bg-popover px-2.5 py-1.5 text-[11.5px] text-popover-foreground shadow-xl"
          style={hover > length / 2 ? { left: 44 } : { right: 14 }}
        >
          <p className="mb-0.5 font-semibold">{formatDay(`${days[hover]}T12:00:00+05:30`)}</p>
          {series.map((s) => (
            <p key={s.name} className="flex items-center gap-1.5">
              <span
                className="size-2 rounded-full"
                style={{ background: s.color }}
                aria-hidden="true"
              />
              {s.name}:{' '}
              <b className="tabular-nums">{(s.values[hover] ?? 0).toLocaleString('en-IN')}</b>
            </p>
          ))}
        </div>
      )}
    </div>
  )
}
