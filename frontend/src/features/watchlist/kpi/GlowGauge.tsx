import { useEffect, useId, useState } from 'react'
import { prefersReducedMotion, useCountUp } from '../../dashboard/use-count-up'
import { GAUGE, gaugeArc, gaugeTicks, needleAngle } from './gauge'

/** How long each needle swing takes (ms), same feel as the dashboard meters. */
export const SWEEP_MS = 550
export const SETTLE_MS = 1200

/**
 * Speedometer gauge with a glowing arc, lit ticks and a needle. On first view the needle swings from 0 to the value;
 * each time `replay` changes (hovering the card) it sweeps to the end and settles back with a small spring, and the
 * number follows it. Motion stops for users who prefer reduced motion.
 */
export function GlowGauge({
  percent,
  color,
  label,
  replay = 0,
}: {
  percent: number
  color: string
  label: string
  replay?: number
}) {
  const target = Math.min(100, Math.max(0, Math.round(percent)))
  const [needle, setNeedle] = useState({ value: 0, duration: 0, spring: false })
  const shown = useCountUp(needle.value, needle.duration || SETTLE_MS)
  const id = useId().replace(/[^a-zA-Z0-9]/g, '')

  useEffect(() => {
    if (prefersReducedMotion() || typeof requestAnimationFrame === 'undefined') {
      setNeedle({ value: target, duration: 0, spring: false })
      return undefined
    }
    const frame = requestAnimationFrame(() =>
      setNeedle({ value: target, duration: SETTLE_MS, spring: true }),
    )
    return () => cancelAnimationFrame(frame)
  }, [target])

  useEffect(() => {
    if (replay === 0 || prefersReducedMotion()) return undefined
    // Swing away from the value (to the far end) and back, so every gauge visibly moves – even at 0 % or 100 %.
    setNeedle({ value: target >= 50 ? 0 : 100, duration: SWEEP_MS, spring: false })
    const back = setTimeout(
      () => setNeedle({ value: target, duration: SETTLE_MS, spring: true }),
      SWEEP_MS,
    )
    return () => clearTimeout(back)
  }, [replay, target])

  const easing = needle.spring
    ? 'cubic-bezier(0.34, 1.45, 0.64, 1)'
    : 'cubic-bezier(0.4, 0, 0.2, 1)'
  const transition = needle.duration === 0 ? 'none' : `${needle.duration}ms ${easing}`
  const tip = GAUGE.radius - 12

  return (
    <svg
      viewBox={`0 0 ${GAUGE.width} ${GAUGE.height}`}
      className="w-full overflow-visible"
      role="img"
      aria-label={`${label}: ${target}%`}
    >
      <defs>
        <linearGradient id={`arc-${id}`} x1="0" x2="1" y1="0" y2="0">
          <stop offset="0%" stopColor={color} stopOpacity="0.25" />
          <stop offset="100%" stopColor={color} stopOpacity="1" />
        </linearGradient>
        <filter id={`glow-${id}`} x="-30%" y="-30%" width="160%" height="160%">
          <feGaussianBlur stdDeviation="3.2" result="blur" />
          <feMerge>
            <feMergeNode in="blur" />
            <feMergeNode in="SourceGraphic" />
          </feMerge>
        </filter>
        <radialGradient id={`hub-${id}`}>
          <stop offset="0%" stopColor={color} stopOpacity="0.35" />
          <stop offset="100%" stopColor={color} stopOpacity="0" />
        </radialGradient>
      </defs>

      {gaugeTicks(needle.value).map((t, i) => (
        <line
          key={i}
          x1={t.x1}
          y1={t.y1}
          x2={t.x2}
          y2={t.y2}
          stroke={t.lit ? color : 'var(--border)'}
          strokeWidth={t.major ? 2 : 1.2}
          strokeLinecap="round"
          opacity={t.lit ? 0.9 : 0.6}
          className="transition-[stroke,opacity] duration-300"
        />
      ))}

      <path
        d={gaugeArc()}
        fill="none"
        stroke="var(--surface-2)"
        strokeWidth={GAUGE.stroke}
        strokeLinecap="round"
      />
      <path
        d={gaugeArc()}
        pathLength={100}
        fill="none"
        stroke={`url(#arc-${id})`}
        strokeWidth={GAUGE.stroke}
        strokeLinecap="round"
        strokeDasharray={`${needle.value} 100`}
        filter={`url(#glow-${id})`}
        style={{ transition: transition === 'none' ? 'none' : `stroke-dasharray ${transition}` }}
      />

      <circle cx={GAUGE.cx} cy={GAUGE.cy} r="22" fill={`url(#hub-${id})`} />
      <g
        style={{
          transform: `rotate(${needleAngle(needle.value)}deg)`,
          transformOrigin: `${GAUGE.cx}px ${GAUGE.cy}px`,
          transition: transition === 'none' ? 'none' : `transform ${transition}`,
        }}
      >
        <polygon
          points={`${GAUGE.cx},${GAUGE.cy - 3.5} ${GAUGE.cx + tip},${GAUGE.cy} ${GAUGE.cx},${GAUGE.cy + 3.5}`}
          fill="var(--foreground)"
          opacity="0.9"
        />
        {target > 0 && (
          <circle
            cx={GAUGE.cx + tip}
            cy={GAUGE.cy}
            r="3"
            fill={color}
            filter={`url(#glow-${id})`}
            className="threat-core"
          />
        )}
      </g>
      <circle cx={GAUGE.cx} cy={GAUGE.cy} r="7" fill="var(--card)" stroke={color} strokeWidth="2" />

      <text
        x={GAUGE.cx}
        y={GAUGE.cy + 24}
        textAnchor="middle"
        className="fill-foreground font-display text-[16px] font-bold tabular-nums"
      >
        {`${shown}%`}
      </text>
      <text
        x={GAUGE.cx}
        y={GAUGE.cy + 37}
        textAnchor="middle"
        className="fill-muted-foreground text-[8.5px] font-semibold uppercase tracking-[0.14em]"
      >
        {label}
      </text>
    </svg>
  )
}
