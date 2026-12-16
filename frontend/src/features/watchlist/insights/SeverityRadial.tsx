import { useState } from 'react'
import { useReveal } from '../../dashboard/use-reveal'
import type { AlertCounts } from '../api'

const LEVELS = [
  { key: 'critical', label: 'Critical', color: 'var(--critical)' },
  { key: 'high', label: 'High', color: 'var(--high)' },
  { key: 'medium', label: 'Medium', color: 'var(--medium)' },
  { key: 'low', label: 'Low', color: 'var(--low)' },
] as const

type LevelKey = (typeof LEVELS)[number]['key']

const CX = 120
const CY = 110
const R = 80
const STROKE = 14
const GAP = 3
const MIN_SPAN = 6
const ROWS = [38, 86, 134, 182]
const ELBOW_X = 236
const LABEL_X = 252

export interface ArcSpan {
  start: number
  end: number
}

/**
 * Splits the right half-circle (0° at the top, 180° at the bottom) between the levels by their share of all alerts.
 * Every level with alerts gets at least a small visible span, so a few critical alerts never disappear. Exported for
 * tests.
 */
export function arcSpans(alerts: AlertCounts): (ArcSpan | null)[] {
  const present = LEVELS.filter((l) => alerts[l.key] > 0)
  if (present.length === 0) return LEVELS.map(() => null)
  const free = 180 - GAP * (present.length - 1) - MIN_SPAN * present.length
  const sum = present.reduce((total, l) => total + alerts[l.key], 0)
  let at = 0
  return LEVELS.map((l) => {
    if (alerts[l.key] <= 0) return null
    const span = MIN_SPAN + (alerts[l.key] / sum) * free
    const arc = { start: at, end: at + span }
    at += span + GAP
    return arc
  })
}

/** Share of all open alerts as text: "<1%" for a real count that rounds to zero. Exported for tests. */
export function shareText(alerts: AlertCounts, key: LevelKey): string {
  if (alerts.total <= 0) return '0%'
  const share = (alerts[key] / alerts.total) * 100
  return alerts[key] > 0 && share < 1 ? '<1%' : `${Math.round(share)}%`
}

function point(deg: number, r: number): [number, number] {
  const rad = (deg * Math.PI) / 180
  return [CX + r * Math.sin(rad), CY - r * Math.cos(rad)]
}

function arcPath(start: number, end: number, r: number): string {
  const [x1, y1] = point(start, r)
  const [x2, y2] = point(end, r)
  return `M ${x1} ${y1} A ${r} ${r} 0 ${end - start > 180 ? 1 : 0} 1 ${x2} ${y2}`
}

/**
 * Open alerts as a radial HUD: the right half-ring is split by severity and glows in each level's colour, thin rings
 * and ticks fill the left half, and leader lines run from each arc to its label. Hovering an arc or a label shows that
 * level in the centre and fades the others.
 */
export function SeverityRadial({ alerts }: { alerts: AlertCounts }) {
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)
  const spans = arcSpans(alerts)
  const focus = hover !== null ? LEVELS[hover] : undefined
  const ticks = Array.from({ length: 19 }, (_, i) => 180 + i * 10)

  return (
    <svg
      viewBox="0 0 400 220"
      className="h-auto w-full max-w-[460px]"
      role="img"
      aria-label={`Open alerts: ${LEVELS.map((l) => `${l.label} ${alerts[l.key]}`).join(', ')}`}
      onMouseLeave={() => setHover(null)}
    >
      <defs>
        <filter id="severity-glow" x="-30%" y="-30%" width="160%" height="160%">
          <feGaussianBlur stdDeviation="3" result="blur" />
          <feMerge>
            <feMergeNode in="blur" />
            <feMergeNode in="SourceGraphic" />
          </feMerge>
        </filter>
        <radialGradient id="severity-core">
          <stop offset="0%" stopColor="var(--cyan)" stopOpacity="0.22" />
          <stop offset="100%" stopColor="var(--cyan)" stopOpacity="0" />
        </radialGradient>
      </defs>

      <circle cx={CX} cy={CY} r={R - 18} fill="url(#severity-core)" />
      <path d={arcPath(180, 360, R)} fill="none" stroke="var(--surface-2)" strokeWidth={4} />
      <path d={arcPath(0, 180, R)} fill="none" stroke="var(--surface-2)" strokeWidth={STROKE} />
      {ticks.map((deg) => {
        const [x1, y1] = point(deg, R + 8)
        const [x2, y2] = point(deg, R + (deg % 30 === 0 ? 15 : 11))
        return (
          <line key={deg} x1={x1} y1={y1} x2={x2} y2={y2} stroke="var(--border)" strokeWidth={1} />
        )
      })}
      <circle
        cx={CX}
        cy={CY}
        r={R - 16}
        fill="none"
        stroke="var(--cyan)"
        strokeOpacity={0.35}
        strokeWidth={1}
        strokeDasharray="2 5"
        className="animate-[spin_30s_linear_infinite] motion-reduce:animate-none"
        style={{ transformOrigin: `${CX}px ${CY}px` }}
      />
      <circle cx={CX} cy={CY} r={R - 28} fill="none" stroke="var(--border)" strokeWidth={1} />

      {LEVELS.map((level, i) => {
        const span = spans[i]
        const dim = hover !== null && hover !== i
        const rowY = ROWS[i]!
        const [sx, sy] = span ? point((span.start + span.end) / 2, R + STROKE / 2 + 2) : [0, 0]
        return (
          <g
            key={level.key}
            onMouseEnter={() => setHover(i)}
            opacity={dim ? 0.3 : 1}
            className="cursor-default transition-opacity"
          >
            {span && (
              <>
                <path
                  d={arcPath(span.start, span.end, R)}
                  fill="none"
                  stroke={level.color}
                  strokeWidth={hover === i ? STROKE + 4 : STROKE}
                  pathLength={100}
                  strokeDasharray="100"
                  strokeDashoffset={shown ? 0 : 100}
                  filter="url(#severity-glow)"
                  className="transition-all duration-1000 ease-out motion-reduce:transition-none"
                  style={{ transitionDelay: `${i * 150}ms` }}
                />
                <path
                  d={`M ${sx} ${sy} L ${ELBOW_X} ${rowY} L ${LABEL_X - 6} ${rowY}`}
                  fill="none"
                  stroke={level.color}
                  strokeOpacity={0.6}
                  strokeWidth={1}
                />
                <circle cx={sx} cy={sy} r={2.5} fill={level.color} />
              </>
            )}
            <rect x={LABEL_X - 4} y={rowY - 16} width={150} height={32} fill="transparent" />
            <circle
              cx={LABEL_X + 2}
              cy={rowY}
              r={4}
              fill={level.color}
              filter="url(#severity-glow)"
            />
            <text x={LABEL_X + 12} y={rowY - 3} className="fill-foreground text-[12px] font-medium">
              {level.label}
            </text>
            <text
              x={LABEL_X + 12}
              y={rowY + 11}
              className="fill-muted-foreground text-[10px] tabular-nums"
            >
              {shareText(alerts, level.key)} of open
            </text>
            <text
              x={396}
              y={rowY + 4}
              textAnchor="end"
              className="fill-foreground font-display text-[14px] font-bold tabular-nums"
            >
              {alerts[level.key].toLocaleString('en-IN')}
            </text>
          </g>
        )
      })}

      <text
        x={CX}
        y={CY + 4}
        textAnchor="middle"
        className="fill-foreground font-display text-[24px] font-bold tabular-nums"
      >
        {(focus ? alerts[focus.key] : alerts.total).toLocaleString('en-IN')}
      </text>
      <text
        x={CX}
        y={CY + 20}
        textAnchor="middle"
        className="fill-muted-foreground text-[9px] font-semibold uppercase tracking-[0.14em]"
      >
        {focus ? focus.label : alerts.total > 0 ? 'Open alerts' : 'No open alerts'}
      </text>
    </svg>
  )
}
