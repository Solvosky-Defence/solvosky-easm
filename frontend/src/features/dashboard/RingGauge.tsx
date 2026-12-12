import { useState } from 'react'
import { ChartTip, TipRow } from './ChartTip'
import { ringSegments } from './insight-charts'
import { useReveal } from './use-reveal'

export interface RingPart {
  label: string
  value: number
  color: string
}

const R = 46
const C = 2 * Math.PI * R

/**
 * A ring split into coloured arcs with a big number in the middle, like a status gauge. Hover an arc (or its legend
 * entry) for its count; the other arcs fade.
 */
export function RingGauge({
  parts,
  value,
  caption,
  badge,
}: {
  parts: RingPart[]
  value: number
  caption: string
  badge?: { text: string; color: string }
}) {
  const shown = useReveal()
  const [hover, setHover] = useState<number | null>(null)
  const segments = ringSegments(parts.map((p) => p.value))
  const point = hover !== null ? parts[hover] : undefined

  return (
    <div className="flex flex-col items-center gap-3">
      <div className="relative size-40" onMouseLeave={() => setHover(null)}>
        <svg
          viewBox="0 0 120 120"
          className="size-full -rotate-90"
          role="img"
          aria-label={`${caption}: ${parts.map((p) => `${p.label} ${p.value}`).join(', ')}`}
        >
          <circle cx="60" cy="60" r={R} fill="none" stroke="var(--surface-2)" strokeWidth="11" />
          {segments.map((s) => (
            <circle
              key={s.index}
              cx="60"
              cy="60"
              r={R}
              fill="none"
              stroke={parts[s.index]!.color}
              strokeWidth={hover === s.index ? 13 : 11}
              strokeLinecap="round"
              strokeDasharray={`${shown ? s.length * C : 0} ${C}`}
              strokeDashoffset={-s.start * C}
              opacity={hover !== null && hover !== s.index ? 0.35 : 1}
              onMouseEnter={() => setHover(s.index)}
              className="cursor-default transition-all duration-700 ease-out motion-reduce:transition-none"
            />
          ))}
        </svg>
        <div className="pointer-events-none absolute inset-0 grid place-content-center text-center">
          <span className="font-display text-4xl font-bold leading-none tabular-nums">{value}</span>
          <span className="mt-1 text-[11px] text-muted-foreground">{caption}</span>
        </div>
        {badge && (
          <span
            className="absolute -left-1 top-2 rounded-full border bg-card px-2 py-0.5 text-[10.5px] font-semibold shadow-sm"
            style={{ borderColor: badge.color, color: badge.color }}
          >
            {badge.text}
          </span>
        )}
        {point && (
          <ChartTip style={{ left: '50%', bottom: '100%', transform: 'translateX(-50%)' }}>
            <TipRow label={point.label} value={point.value} color={point.color} />
          </ChartTip>
        )}
      </div>
      <ul className="flex flex-wrap justify-center gap-x-3 gap-y-1 text-[11px]">
        {parts.map((p, i) => (
          <li
            key={p.label}
            onMouseEnter={() => setHover(i)}
            onMouseLeave={() => setHover(null)}
            className="inline-flex cursor-default items-center gap-1.5 text-muted-foreground"
          >
            <span
              className="size-2 rounded-full"
              style={{ backgroundColor: p.color }}
              aria-hidden="true"
            />
            <span>{p.label}</span>
            <span className="font-semibold tabular-nums text-foreground">{p.value}</span>
          </li>
        ))}
      </ul>
    </div>
  )
}
