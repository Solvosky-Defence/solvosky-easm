import type { AlertCounts } from '../api'
import { RISK_COLOR, riskOf, shorten } from '../graph/layout'
import { SPIDER } from './layout'

/**
 * The organisation at the centre of the web: how many identifiers it has and its open alerts. Clicking it closes
 * everything that was opened.
 */
export function SpiderHub({
  y,
  organization,
  identifiers,
  alerts,
  onReset,
}: {
  y: number
  organization: string
  identifiers: number
  alerts: AlertCounts
  onReset: () => void
}) {
  const { x, r } = SPIDER.hub
  const color = RISK_COLOR[riskOf(alerts)]

  return (
    <g
      role="button"
      tabIndex={0}
      aria-label={`${organization}: ${identifiers} identifiers, ${alerts.total} open alerts. Close everything`}
      className="map-hub-in cursor-pointer outline-none"
      onClick={onReset}
      onKeyDown={(e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault()
          onReset()
        }
      }}
    >
      <circle cx={x} cy={y} r={r + 26} fill="url(#spider-hub-glow)" className="threat-pulse" />
      {[r + 14, r + 30].map((ring) => (
        <circle
          key={ring}
          cx={x}
          cy={y}
          r={ring}
          fill="none"
          stroke="var(--border)"
          strokeDasharray="2 6"
        />
      ))}
      <circle cx={x} cy={y} r={r} fill="var(--card)" stroke={color} strokeWidth={2.2} />
      <text
        x={x}
        y={y - 2}
        textAnchor="middle"
        className="fill-foreground font-display text-[22px] font-bold tabular-nums"
      >
        {identifiers.toLocaleString('en-IN')}
      </text>
      <text x={x} y={y + 15} textAnchor="middle" className="fill-muted-foreground text-[10px]">
        identifiers
      </text>
      <text
        x={x}
        y={y + r + 50}
        textAnchor="middle"
        className="fill-foreground text-[12.5px] font-semibold"
      >
        {shorten(organization, 22)}
      </text>
      <text
        x={x}
        y={y + r + 66}
        textAnchor="middle"
        className="fill-muted-foreground text-[10.5px] tabular-nums"
      >
        {alerts.total > 0
          ? `${alerts.total.toLocaleString('en-IN')} open alerts`
          : 'No open alerts'}
      </text>
    </g>
  )
}
