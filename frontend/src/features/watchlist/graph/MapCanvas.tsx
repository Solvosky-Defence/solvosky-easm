import { useId, useState } from 'react'
import type { GraphNode } from './api'
import {
  alertShort,
  MAP,
  mapHeight,
  placeChildren,
  RISK_COLOR,
  RISK_LABEL,
  riskOf,
  shorten,
} from './layout'

/** When a card starts sliding in: after the links begin to draw, one after another, capped so long lists stay quick. */
export function cardDelay(index: number): number {
  return Math.min(300 + index * 35, 900)
}

const KIND_LABEL = { subdomain: 'Subdomain', ip: 'IP address', host: 'Linked host' } as const

/**
 * The fan of one identifier: a glowing hub on the left and a curved link to every subdomain, IP or linked host on
 * the right, coloured by its highest open-alert severity. Hovering or focusing a card highlights its link; the hub
 * opens the asset page. Links flow slowly (stops for reduced motion).
 *
 * Each time an identifier is opened the map plays in: the hub pops up, the radar rings widen, the links draw out from
 * the hub and the cards slide in one after another. The parent remounts the canvas per identifier (`key`), so the
 * entrance replays on every switch.
 */
export function MapCanvas({ node, onOpen }: { node: GraphNode; onOpen: (id: string) => void }) {
  const [active, setActive] = useState<number | null>(null)
  const uid = useId().replace(/[^a-zA-Z0-9]/g, '')
  const glowId = `glow-${uid}`
  const clipId = `reveal-${uid}`
  const more = node.childrenTotal - node.children.length
  const rows = node.children.length + (more > 0 ? 1 : 0)
  const height = mapHeight(rows)
  const placed = placeChildren(rows, height)
  const hubY = height / 2
  const hubRisk = riskOf(node.alerts)
  const found = node.childrenTotal

  return (
    <svg
      viewBox={`0 0 ${MAP.width} ${height}`}
      className="h-auto w-full"
      role="img"
      aria-label={`${node.value}: ${found} found, ${node.alerts.total} open alerts`}
      onMouseLeave={() => setActive(null)}
    >
      <defs>
        <radialGradient id={glowId}>
          <stop offset="0%" stopColor={RISK_COLOR[hubRisk]} stopOpacity="0.45" />
          <stop offset="100%" stopColor={RISK_COLOR[hubRisk]} stopOpacity="0" />
        </radialGradient>
        <clipPath id={clipId}>
          <rect
            x={MAP.hubX}
            y={0}
            width={MAP.width - MAP.hubX}
            height={height}
            className="map-links-in"
            style={{ transformOrigin: `${MAP.hubX}px 0px` }}
          />
        </clipPath>
      </defs>

      {/* radar rings around the hub */}
      {[64, 96, 128].map((r, i) => (
        <circle
          key={r}
          className="map-ring-in"
          style={{ animationDelay: `${i * 90}ms` }}
          cx={MAP.hubX}
          cy={hubY}
          r={r}
          fill="none"
          stroke="var(--border)"
          strokeDasharray="2 6"
          opacity={0.7}
        />
      ))}

      {/* links, drawn out from the hub on open */}
      <g clipPath={`url(#${clipId})`}>
        {node.children.map((child, i) => {
          const risk = riskOf(child.alerts)
          const dim = active !== null && active !== i
          return (
            <path
              key={`link-${child.name}`}
              d={placed[i]!.path}
              fill="none"
              stroke={RISK_COLOR[risk]}
              strokeWidth={active === i ? 2.4 : 1.4}
              strokeOpacity={dim ? 0.12 : risk === 'none' ? 0.45 : 0.8}
              strokeDasharray="6 6"
              className="surface-flow transition-[stroke-opacity,stroke-width] duration-200"
            />
          )
        })}
        {more > 0 && (
          <path
            d={placed[rows - 1]!.path}
            fill="none"
            stroke="var(--muted-foreground)"
            strokeOpacity={active === null ? 0.35 : 0.1}
            strokeWidth={1.2}
            strokeDasharray="2 5"
          />
        )}
      </g>

      {/* hub */}
      <g className="map-hub-in">
        <g
          role="button"
          tabIndex={0}
          aria-label={`Open ${node.value}`}
          className="cursor-pointer outline-none"
          onClick={() => onOpen(node.id)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' || e.key === ' ') {
              e.preventDefault()
              onOpen(node.id)
            }
          }}
        >
          <circle
            cx={MAP.hubX}
            cy={hubY}
            r={60}
            fill={`url(#${glowId})`}
            className="threat-pulse"
          />
          <circle
            cx={MAP.hubX}
            cy={hubY}
            r={36}
            fill="var(--card)"
            stroke={RISK_COLOR[hubRisk]}
            strokeWidth={2}
          />
          <text
            x={MAP.hubX}
            y={hubY - 3}
            textAnchor="middle"
            className="fill-foreground font-display text-[20px] font-bold"
          >
            {found.toLocaleString('en-IN')}
          </text>
          <text
            x={MAP.hubX}
            y={hubY + 14}
            textAnchor="middle"
            className="fill-muted-foreground text-[10px]"
          >
            found
          </text>
          <text
            x={MAP.hubX}
            y={hubY + 62}
            textAnchor="middle"
            className="fill-foreground font-mono text-[13px] font-semibold"
          >
            {shorten(node.value, 26)}
          </text>
          <text
            x={MAP.hubX}
            y={hubY + 80}
            textAnchor="middle"
            className="fill-muted-foreground text-[11px]"
          >
            {node.alerts.total > 0
              ? `${node.alerts.total.toLocaleString('en-IN')} open alerts · ${RISK_LABEL[hubRisk]}`
              : 'No open alerts'}
          </text>
        </g>
      </g>

      {/* cards */}
      {node.children.map((child, i) => {
        const risk = riskOf(child.alerts)
        const y = placed[i]!.y
        const short = alertShort(child.alerts)
        const dim = active !== null && active !== i
        return (
          <g
            key={child.name}
            className="map-card-in"
            style={{ animationDelay: `${cardDelay(i)}ms` }}
          >
            <g
              tabIndex={0}
              className="outline-none transition-opacity duration-200"
              opacity={dim ? 0.35 : 1}
              onMouseEnter={() => setActive(i)}
              onFocus={() => setActive(i)}
              onBlur={() => setActive(null)}
            >
              <title>{`${child.name} · ${KIND_LABEL[child.kind]} · ${short || RISK_LABEL.none}`}</title>
              <rect
                x={MAP.cardX}
                y={y}
                width={MAP.cardWidth}
                height={MAP.cardHeight}
                rx={8}
                fill="var(--card)"
                stroke={active === i ? RISK_COLOR[risk] : 'var(--border)'}
              />
              <circle
                cx={MAP.cardX + 14}
                cy={y + MAP.cardHeight / 2}
                r={4}
                fill={RISK_COLOR[risk]}
              />
              <text
                x={MAP.cardX + 26}
                y={y + MAP.cardHeight / 2 + 4}
                className="fill-foreground font-mono text-[11.5px]"
              >
                {shorten(child.name, 34)}
              </text>
              <text
                x={MAP.cardX + MAP.cardWidth - 10}
                y={y + MAP.cardHeight / 2 + 4}
                textAnchor="end"
                className={
                  short
                    ? 'fill-foreground text-[10.5px] font-semibold'
                    : 'fill-muted-foreground text-[10.5px]'
                }
              >
                {short || KIND_LABEL[child.kind]}
              </text>
            </g>
          </g>
        )
      })}
      {more > 0 && (
        <text
          x={MAP.cardX + 12}
          y={placed[rows - 1]!.y + MAP.cardHeight / 2 + 4}
          className="map-card-in fill-muted-foreground text-[11.5px]"
          style={{ animationDelay: `${cardDelay(node.children.length)}ms` }}
        >
          {`+${more.toLocaleString('en-IN')} more – open the asset for the full list`}
        </text>
      )}
      {node.children.length === 0 && (
        <text x={MAP.cardX} y={hubY + 4} className="fill-muted-foreground text-[12.5px]">
          Nothing found under this asset yet
        </text>
      )}
    </svg>
  )
}
