import { useEffect, useState } from 'react'
import { cn } from '../../lib/cn'
import { BANDS, bandArc, bandOf, needleRotation, pointAt } from './meter'
import { prefersReducedMotion, useCountUp } from './use-count-up'

const SIZES = {
  lg: { width: 240, cx: 120, cy: 118, radius: 92, stroke: 18, hub: 22, font: 18, labels: true },
  sm: { width: 160, cx: 80, cy: 78, radius: 60, stroke: 12, hub: 15, font: 13, labels: false },
} as const

/** How long each needle swing takes (ms). */
export const SWEEP_UP_MS = 550
export const SETTLE_MS = 1100

/**
 * Speedometer-style rating meter: five coloured grade bands, a needle and the score in the hub. When the meter
 * appears the needle swings from 0 to the score; each time <replay> changes (hovering a card) it sweeps to the end of
 * the scale and comes back to the score, and the number in the hub follows it. Without a score (not scanned yet) the
 * bands are grey and the hub shows a dash.
 */
export function RiskMeter({
  score,
  size = 'sm',
  replay = 0,
  className,
}: {
  score: number | null | undefined
  size?: keyof typeof SIZES
  /** Change it to sweep the needle to the end and back to the score. */
  replay?: number
  className?: string
}) {
  const s = SIZES[size]
  const hasScore = score !== null && score !== undefined
  const target = hasScore ? Math.min(100, Math.max(0, score)) : 0
  const [needle, setNeedle] = useState({ value: 0, duration: 0, spring: false })
  const shown = useCountUp(needle.value, needle.duration || SETTLE_MS)

  // First appearance: from 0 up to the score.
  useEffect(() => {
    if (!hasScore) return undefined
    if (prefersReducedMotion() || typeof requestAnimationFrame === 'undefined') {
      setNeedle({ value: target, duration: 0, spring: false })
      return undefined
    }
    let second = 0
    const first = requestAnimationFrame(() => {
      second = requestAnimationFrame(() =>
        setNeedle({ value: target, duration: SETTLE_MS, spring: true }),
      )
    })
    return () => {
      cancelAnimationFrame(first)
      cancelAnimationFrame(second)
    }
  }, [hasScore, target])

  // Hover: up to the end of the scale, then back down to the score.
  useEffect(() => {
    if (!hasScore || replay === 0 || prefersReducedMotion()) return undefined
    setNeedle({ value: 100, duration: SWEEP_UP_MS, spring: false })
    const back = setTimeout(
      () => setNeedle({ value: target, duration: SETTLE_MS, spring: true }),
      SWEEP_UP_MS,
    )
    return () => clearTimeout(back)
  }, [hasScore, replay, target])

  const height = s.cy + s.hub + 6
  const tip = s.radius - s.stroke / 2 - 4

  return (
    <svg
      viewBox={`0 0 ${s.width} ${height}`}
      className={cn('w-full', className)}
      role="img"
      aria-label={
        hasScore ? `Rating ${target} out of 100 (${bandOf(target).label})` : 'Not rated yet'
      }
    >
      {BANDS.map((band, i) => (
        <path
          key={band.label}
          d={bandArc(s.cx, s.cy, s.radius, i)}
          fill="none"
          stroke={hasScore ? band.color : 'var(--surface-2)'}
          strokeWidth={s.stroke}
          strokeOpacity={hasScore && bandOf(target) !== band ? 0.55 : 1}
        />
      ))}
      {s.labels &&
        [60, 70, 80, 90].map((mark, i) => {
          const [x, y] = pointAt(s.cx, s.cy, s.radius + s.stroke / 2 + 9, (i + 1) / BANDS.length)
          return (
            <text
              key={mark}
              x={x}
              y={y}
              textAnchor="middle"
              dominantBaseline="middle"
              className="fill-muted-foreground text-[9px]"
            >
              {mark}
            </text>
          )
        })}
      {hasScore && (
        <g
          style={{
            transform: `rotate(${needleRotation(needle.value)}deg)`,
            transformOrigin: `${s.cx}px ${s.cy}px`,
            transition:
              needle.duration === 0
                ? 'none'
                : `transform ${needle.duration}ms ${needle.spring ? 'cubic-bezier(0.34, 1.35, 0.64, 1)' : 'cubic-bezier(0.4, 0, 0.2, 1)'}`,
          }}
        >
          <polygon
            points={`${s.cx},${s.cy - s.hub * 0.32} ${s.cx + tip},${s.cy} ${s.cx},${s.cy + s.hub * 0.32}`}
            fill="var(--foreground)"
            opacity="0.85"
          />
        </g>
      )}
      <circle
        cx={s.cx}
        cy={s.cy}
        r={s.hub}
        fill="var(--card)"
        stroke="var(--border)"
        strokeWidth="1.5"
      />
      <text
        x={s.cx}
        y={s.cy}
        textAnchor="middle"
        dominantBaseline="central"
        className="fill-foreground font-display font-bold tabular-nums"
        style={{ fontSize: s.font }}
      >
        {hasScore ? shown : '—'}
      </text>
    </svg>
  )
}

/** The five bands with their names, under the large meter. */
export function MeterLegend() {
  return (
    <ul className="flex flex-wrap justify-center gap-x-3 gap-y-1 text-[10.5px] text-muted-foreground">
      {BANDS.map((band) => (
        <li key={band.label} className="inline-flex items-center gap-1">
          <span
            className="size-2 rounded-full"
            style={{ backgroundColor: band.color }}
            aria-hidden="true"
          />
          {band.label}
        </li>
      ))}
    </ul>
  )
}
