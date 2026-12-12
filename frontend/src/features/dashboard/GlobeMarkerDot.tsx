import { cn } from '../../lib/cn'
import { placeName } from './map-shared'
import type { GlobeMarker } from './ThreatGlobe'

/** A marker as drawn this frame: base on the globe's surface and the tip of its beam. */
export interface PlacedMarker extends GlobeMarker {
  x: number
  y: number
  tipX: number
  tipY: number
}

/**
 * One hosting location on the globe: a glow, a beam whose height grows with the number of assets, a pulsing ring
 * and the dot itself. Hover or focus shows its details; click or Enter opens them (Escape closes).
 */
export function GlobeMarkerDot({
  marker: m,
  active,
  onHover,
  onChoose,
  onClose,
}: {
  marker: PlacedMarker
  active: boolean
  onHover: (index: number | null) => void
  onChoose: (index: number | null) => void
  onClose: () => void
}) {
  const size = 3.2 + Math.min(3, Math.log2(m.point.assets + 1) * 0.9)
  const toggle = () => onChoose(active ? null : m.index)
  return (
    <g
      role="button"
      tabIndex={0}
      aria-label={`${placeName(m.point)}: ${m.point.assets} assets, ${m.point.openFindings} open findings`}
      className="globe-marker cursor-pointer outline-none"
      style={{ color: m.color }}
      onPointerDown={(e) => e.stopPropagation()}
      onMouseEnter={() => onHover(m.index)}
      onMouseLeave={() => onHover(null)}
      onFocus={() => onHover(m.index)}
      onBlur={() => onHover(null)}
      onClick={toggle}
      onKeyDown={(e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault()
          toggle()
        }
        if (e.key === 'Escape') onClose()
      }}
    >
      <circle cx={m.x} cy={m.y} r={size * 4} fill="url(#globe-marker-glow)" />
      <line
        x1={m.x}
        y1={m.y}
        x2={m.tipX}
        y2={m.tipY}
        stroke="currentColor"
        strokeWidth={1.6}
        strokeLinecap="round"
        className="globe-beam"
      />
      <circle cx={m.tipX} cy={m.tipY} r={size * 0.55} fill="currentColor" />
      <circle
        cx={m.x}
        cy={m.y}
        r={size * 1.5}
        fill="none"
        stroke="currentColor"
        strokeWidth={size * 0.35}
        className="threat-pulse"
        style={{ animationDelay: `${(m.index % 8) * 0.28}s` }}
      />
      <circle
        cx={m.x}
        cy={m.y}
        r={size}
        fill="currentColor"
        stroke="var(--map-ocean)"
        strokeWidth={size * 0.35}
        className={cn('threat-core', active && 'threat-core-active')}
      />
      {m.point.assets > 1 && (
        <text
          x={m.tipX}
          y={m.tipY - size * 1.4}
          textAnchor="middle"
          className="map-badge"
          fontSize={10}
        >
          {m.point.assets}
        </text>
      )}
      <circle cx={m.x} cy={m.y} r={Math.max(10, size * 2.5)} fill="transparent" />
    </g>
  )
}
