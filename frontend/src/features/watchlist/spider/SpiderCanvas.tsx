import { useState } from 'react'
import type { RefObject } from 'react'
import type { AlertCounts } from '../api'
import { RISK_COLOR, riskOf } from '../graph/layout'
import { cardDelay, columnTitle, legPath, moreText, SPIDER } from './layout'
import type { PendingColumn, Scene } from './scene'
import type { SpiderRound } from './spider-round'
import { MoreRow, PendingCards } from './SpiderCanvasParts'
import { SpiderHub } from './SpiderHub'
import { SpiderNodeCard } from './SpiderNodeCard'
import { SpiderWebBackdrop } from './SpiderWebBackdrop'
import type { WebSpec } from './web-geometry'

interface Hover {
  level: number
  key: string
}

/**
 * The SpiderMap web: the organisation hub on the left and one column per opened level (identifiers → hosts → IPs →
 * networks), every node tied to its parent by a curved leg. Hovering a node lights its whole strand back to the
 * hub and the legs to its children; the rest fades, and so does the background. Opening a node draws its legs out
 * and slides its children in. Behind it all, one spider spins its webs and keeps watch over the assets on show.
 */
export function SpiderCanvas({
  svgRef,
  organization,
  alerts,
  identifiersTotal,
  scene,
  webs,
  round,
  path,
  pending,
  fresh,
  motion,
  onToggle,
  onMore,
  onOpenAsset,
  onReset,
}: {
  svgRef: RefObject<SVGSVGElement | null>
  organization: string
  alerts: AlertCounts
  identifiersTotal: number
  scene: Scene
  webs: WebSpec[]
  round: SpiderRound
  path: string[]
  pending?: PendingColumn
  /** New hosts and IPs on show: the web shimmers when more appear. */
  fresh: number
  /** The user's background-animation switch. */
  motion: boolean
  onToggle: (level: number, key: string) => void
  onMore: (level: number) => void
  onOpenAsset: () => void
  onReset: () => void
}) {
  const [hover, setHover] = useState<Hover | null>(null)
  const { height, hubY, placed } = scene

  // The strand under the pointer: the opened nodes above it plus the hovered node itself.
  const strand = hover ? [...path.slice(0, hover.level - 1), hover.key] : null
  const hoveredIsOpen = hover !== null && path[hover.level - 1] === hover.key

  /** A leg into a node is lit when the node is on the hovered strand, or is a child of the hovered open node. */
  const legLit = (level: number, key: string) =>
    strand !== null &&
    (strand[level - 1] === key || (hoveredIsOpen && level === (hover?.level ?? 0) + 1))

  const tone = RISK_COLOR[riskOf(alerts)]

  return (
    <svg
      ref={svgRef}
      viewBox={`0 0 ${SPIDER.width} ${height}`}
      className="block h-auto w-full"
      role="group"
      aria-label={`SpiderMap of ${organization}`}
      onMouseLeave={() => setHover(null)}
    >
      <defs>
        <radialGradient id="spider-hub-glow">
          <stop offset="0%" stopColor={tone} stopOpacity="0.4" />
          <stop offset="100%" stopColor={tone} stopOpacity="0" />
        </radialGradient>
        <filter id="spider-glow" x="-20%" y="-60%" width="140%" height="220%">
          <feGaussianBlur stdDeviation="6" />
        </filter>
        {placed.map(({ column, spec, anchor }) => (
          <clipPath key={column.level} id={`spider-reveal-${column.level}`}>
            <rect
              key={column.parentKey}
              x={anchor.x}
              y={0}
              width={spec.x + spec.width - anchor.x}
              height={height}
              className="map-links-in"
              style={{ transformOrigin: `${anchor.x}px 0px` }}
            />
          </clipPath>
        ))}
      </defs>

      <SpiderWebBackdrop
        hub={{ x: SPIDER.hub.x, y: hubY }}
        webs={webs}
        round={round}
        targets={scene.patrol?.targets ?? []}
        tone={tone}
        motion={motion}
        calm={hover !== null}
        fresh={fresh}
      />

      {placed.map(({ column, spec }) => (
        <text
          key={`title-${column.level}`}
          x={spec.x}
          y={20}
          className="fill-muted-foreground text-[11.5px] font-semibold"
        >
          {`${columnTitle(column)} · ${(column.nodes.length + column.hiddenLoaded + column.hiddenOnServer).toLocaleString('en-IN')}`}
        </text>
      ))}

      {/* legs */}
      {placed.map(({ column, spec, tops, anchor }) => (
        <g
          key={`legs-${column.level}-${column.parentKey}`}
          clipPath={`url(#spider-reveal-${column.level})`}
        >
          {column.nodes.map((node, i) => {
            const y = tops[i]! + SPIDER.cardHeight / 2
            const lit = legLit(column.level, node.key)
            const open = path[column.level - 1] === node.key
            return (
              <path
                key={node.key}
                d={legPath(anchor.x, anchor.y, spec.x, y)}
                fill="none"
                stroke={RISK_COLOR[riskOf(node.alerts)]}
                strokeWidth={open || lit ? 2.2 : 1.3}
                strokeOpacity={strand && !lit ? 0.1 : open || lit ? 0.95 : 0.5}
                strokeDasharray="6 6"
                className={
                  open || lit
                    ? 'surface-flow transition-[stroke-opacity,stroke-width] duration-200'
                    : 'transition-[stroke-opacity,stroke-width] duration-200'
                }
              />
            )
          })}
        </g>
      ))}
      {pending && scene.pending && (
        <path
          d={legPath(
            scene.pending.anchor.x,
            scene.pending.anchor.y,
            scene.pending.spec.x,
            scene.pending.y,
          )}
          fill="none"
          stroke="var(--muted-foreground)"
          strokeOpacity={0.5}
          strokeDasharray="2 5"
          className="surface-flow"
        />
      )}

      <SpiderHub
        y={hubY}
        organization={organization}
        identifiers={identifiersTotal}
        alerts={alerts}
        onReset={onReset}
      />

      {/* nodes */}
      {placed.map(({ column, spec, tops }) => (
        <g key={`nodes-${column.level}-${column.parentKey}`}>
          {column.nodes.map((node, i) => (
            <SpiderNodeCard
              key={node.key}
              node={node}
              x={spec.x}
              y={tops[i]!}
              width={spec.width}
              open={path[column.level - 1] === node.key}
              lit={legLit(column.level, node.key)}
              dim={strand !== null && !legLit(column.level, node.key) && hover?.key !== node.key}
              delay={cardDelay(i)}
              onToggle={() => onToggle(column.level, node.key)}
              onHover={(on) =>
                setHover((now) =>
                  on ? { level: column.level, key: node.key } : now?.key === node.key ? null : now,
                )
              }
            />
          ))}
          {moreText(column) && (
            <MoreRow
              x={spec.x}
              y={tops[column.nodes.length]!}
              width={spec.width}
              text={moreText(column)!}
              delay={cardDelay(column.nodes.length)}
              onClick={() => (column.hiddenLoaded > 0 ? onMore(column.level) : onOpenAsset())}
            />
          )}
        </g>
      ))}

      {pending && scene.pending && (
        <PendingCards
          x={scene.pending.spec.x}
          y={scene.pending.y}
          width={scene.pending.spec.width}
          state={pending.state}
          onRetry={pending.onRetry}
        />
      )}
    </svg>
  )
}
