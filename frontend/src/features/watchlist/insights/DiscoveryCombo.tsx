import { useId, useState } from 'react'
import type { MouseEvent } from 'react'
import { useReveal } from '../../dashboard/use-reveal'
import { formatDay } from '../format'
import { niceMax, shortDay, smoothLine, xLabelIndexes, yTicks } from './scale'

const W = 560
const H = 250
const PAD = { left: 36, right: 14, top: 18, bottom: 30 }

/**
 * Discovery as one neon combo chart on a single axis: glowing gradient columns for the subdomains found each day and a
 * glowing line with a soft area for the running total, with lit points on evenly spaced days and a pulsing point on
 * the latest day. Hovering any day shows a guide line, lifts that column and lists both numbers.
 */
export function DiscoveryCombo({
  days,
  totals,
  found,
}: {
  days: string[]
  totals: number[]
  found: number[]
}) {
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)
  const id = useId().replace(/[^a-zA-Z0-9]/g, '')
  const length = totals.length
  if (length < 2) {
    return (
      <div className="grid h-[250px] place-items-center rounded-lg border border-dashed border-border text-xs text-muted-foreground">
        Trend appears after the next scans
      </div>
    )
  }

  const top = niceMax(Math.max(...totals, ...found))
  const floor = H - PAD.bottom
  const plotW = W - PAD.left - PAD.right
  const slot = plotW / length
  const x = (i: number) => PAD.left + slot * (i + 0.5)
  const y = (v: number) => PAD.top + (1 - v / top) * (floor - PAD.top)
  const line = smoothLine(
    totals.map((v, i) => ({ x: x(i), y: y(v) })),
    floor,
  )
  const area = `${line} L${x(length - 1).toFixed(1)},${floor} L${x(0).toFixed(1)},${floor} Z`
  const barW = Math.max(2, Math.min(14, slot * 0.55))
  const lit = xLabelIndexes(length, 6)
  const last = length - 1

  function onMove(e: MouseEvent<SVGSVGElement>) {
    const box = e.currentTarget.getBoundingClientRect()
    const px = ((e.clientX - box.left) / box.width) * W
    setHover(Math.max(0, Math.min(last, Math.floor((px - PAD.left) / slot))))
  }

  return (
    <div className="relative">
      <div className="mb-2 flex flex-wrap items-center gap-4 text-[11px] text-muted-foreground">
        <span className="flex items-center gap-1.5">
          <span className="h-[3px] w-4 rounded-full bg-[var(--cyan)] shadow-[0_0_6px_var(--cyan)]" />
          Live subdomains
        </span>
        <span className="flex items-center gap-1.5">
          <span className="h-3 w-2 rounded-t-[2px] bg-gradient-to-t from-[var(--violet)] to-[var(--critical)]" />
          Found per day
        </span>
      </div>
      <svg
        viewBox={`0 0 ${W} ${H}`}
        className="w-full"
        role="img"
        aria-label={`Live subdomains ${totals[0]} to ${totals[last]}, ${found.reduce((a, b) => a + b, 0)} found in the range`}
        onMouseMove={onMove}
        onMouseLeave={() => setHover(null)}
      >
        <defs>
          <linearGradient id={`bar-${id}`} x1="0" x2="0" y1="1" y2="0">
            <stop offset="0%" stopColor="var(--violet)" stopOpacity="0.25" />
            <stop offset="60%" stopColor="var(--violet)" stopOpacity="0.75" />
            <stop offset="100%" stopColor="var(--critical)" stopOpacity="0.95" />
          </linearGradient>
          <linearGradient id={`line-${id}`} x1="0" x2="1" y1="0" y2="0">
            <stop offset="0%" stopColor="var(--violet)" />
            <stop offset="100%" stopColor="var(--cyan)" />
          </linearGradient>
          <linearGradient id={`area-${id}`} x1="0" x2="0" y1="0" y2="1">
            <stop offset="0%" stopColor="var(--cyan)" stopOpacity="0.28" />
            <stop offset="100%" stopColor="var(--cyan)" stopOpacity="0" />
          </linearGradient>
          <filter id={`glow-${id}`} x="-10%" y="-40%" width="120%" height="180%">
            <feGaussianBlur stdDeviation="3.5" result="blur" />
            <feMerge>
              <feMergeNode in="blur" />
              <feMergeNode in="SourceGraphic" />
            </feMerge>
          </filter>
        </defs>

        {yTicks(top).map((t) => (
          <g key={t}>
            <line
              x1={PAD.left}
              x2={W - PAD.right}
              y1={y(t)}
              y2={y(t)}
              stroke="var(--border)"
              strokeOpacity={t === 0 ? 0.9 : 0.45}
              strokeDasharray={t === 0 ? undefined : '3 5'}
            />
            <text
              x={PAD.left - 6}
              y={y(t) + 3}
              textAnchor="end"
              className="fill-muted-foreground text-[9.5px] tabular-nums"
            >
              {t.toLocaleString('en-IN')}
            </text>
          </g>
        ))}

        {hover !== null && (
          <rect
            x={x(hover) - slot / 2}
            y={PAD.top}
            width={slot}
            height={floor - PAD.top}
            fill="var(--foreground)"
            fillOpacity="0.05"
          />
        )}

        {found.map((v, i) => {
          const h = v > 0 ? Math.max(3, floor - y(v)) : 0
          return (
            <rect
              key={days[i] ?? i}
              x={x(i) - barW / 2}
              y={shown ? floor - h : floor}
              width={barW}
              height={shown ? h : 0}
              rx={Math.min(3, barW / 2)}
              fill={`url(#bar-${id})`}
              opacity={hover === null || hover === i ? 1 : 0.45}
              filter={hover === i ? `url(#glow-${id})` : undefined}
              className="transition-all duration-700 ease-out motion-reduce:transition-none"
              style={{ transitionDelay: hover === null ? `${i * 12}ms` : '0ms' }}
            />
          )
        })}

        <path
          d={area}
          fill={`url(#area-${id})`}
          opacity={shown ? 1 : 0}
          className="transition-opacity duration-700"
        />
        <path
          d={line}
          fill="none"
          stroke={`url(#line-${id})`}
          strokeWidth="2.5"
          strokeLinecap="round"
          filter={`url(#glow-${id})`}
          pathLength={100}
          strokeDasharray="100"
          strokeDashoffset={shown ? 0 : 100}
          className="transition-[stroke-dashoffset] duration-[1400ms] ease-out motion-reduce:transition-none"
        />

        {lit
          .filter((i) => i !== last)
          .map((i) => (
            <g key={`p-${i}`}>
              <circle cx={x(i)} cy={y(totals[i]!)} r="6" fill="var(--cyan)" opacity="0.25" />
              <circle cx={x(i)} cy={y(totals[i]!)} r="2.8" fill="#fff" />
            </g>
          ))}
        <circle
          cx={x(last)}
          cy={y(totals[last]!)}
          r="9"
          fill="var(--cyan)"
          opacity="0.35"
          className="animate-ping motion-reduce:animate-none"
          style={{ transformOrigin: `${x(last)}px ${y(totals[last]!)}px` }}
        />
        <circle cx={x(last)} cy={y(totals[last]!)} r="3.5" fill="#fff" />

        {hover !== null && (
          <g>
            <line
              x1={x(hover)}
              x2={x(hover)}
              y1={PAD.top}
              y2={floor}
              stroke="var(--foreground)"
              strokeOpacity="0.35"
              strokeDasharray="2 3"
            />
            <circle
              cx={x(hover)}
              cy={y(totals[hover]!)}
              r="5"
              fill="#fff"
              stroke="var(--cyan)"
              strokeWidth="2"
            />
          </g>
        )}

        {lit.map((i) => (
          <text
            key={`d-${i}`}
            x={x(i)}
            y={floor + 18}
            textAnchor="middle"
            className="fill-muted-foreground text-[10px]"
          >
            {shortDay(days[i]!)}
          </text>
        ))}
      </svg>
      {hover !== null && (
        <div
          role="status"
          className="pointer-events-none absolute top-6 rounded-lg border border-border bg-popover px-2.5 py-1.5 text-[11.5px] text-popover-foreground shadow-xl"
          style={hover > length / 2 ? { left: 44 } : { right: 8 }}
        >
          <div className="font-semibold">{formatDay(`${days[hover]}T12:00:00+05:30`)}</div>
          <div>
            Live: <b className="tabular-nums">{totals[hover]!.toLocaleString('en-IN')}</b>
            {' · '}
            Found: <b className="tabular-nums">{(found[hover] ?? 0).toLocaleString('en-IN')}</b>
          </div>
        </div>
      )}
    </div>
  )
}
