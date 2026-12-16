import { RISK_COLOR, riskOf, shorten } from '../graph/layout'
import type { SpiderNode } from './api'
import { childrenText, nodeCaption, SPIDER } from './layout'

/** Rough character widths of the card fonts (SVG units), to shorten text so it never runs off the card. */
const LABEL_CHAR = 7.3
const CAPTION_CHAR = 5.9

/**
 * One node of the web: risk bar, name, what it is and its open alerts, and – when it can be opened – how much is
 * under it with a chevron. The opened node glows in its risk colour. Click, Enter or Space opens or closes it.
 */
export function SpiderNodeCard({
  node,
  x,
  y,
  width,
  open,
  lit,
  dim,
  delay,
  onToggle,
  onHover,
}: {
  node: SpiderNode
  x: number
  y: number
  width: number
  open: boolean
  lit: boolean
  dim: boolean
  delay: number
  onToggle: () => void
  onHover: (on: boolean) => void
}) {
  const h = SPIDER.cardHeight
  const color = RISK_COLOR[riskOf(node.alerts)]
  const expandable = node.childrenTotal > 0
  const count = childrenText(node)
  const badge =
    node.kind === 'ip' || count === 'Network' ? 'ASN' : node.childrenTotal.toLocaleString('en-IN')
  const right = expandable ? 34 + badge.length * 6.2 : 10
  const textWidth = width - 16 - right
  const caption = nodeCaption(node)

  return (
    <g className="map-card-in" style={{ animationDelay: `${delay}ms` }}>
      <g
        role="button"
        tabIndex={0}
        aria-expanded={expandable ? open : undefined}
        aria-label={`${node.label}${node.isNew ? ' (new)' : ''}. ${caption}${count ? `. ${count}` : ''}`}
        className="cursor-pointer outline-none transition-opacity duration-200"
        opacity={dim ? 0.35 : 1}
        onClick={onToggle}
        onKeyDown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault()
            onToggle()
          }
        }}
        onMouseEnter={() => onHover(true)}
        onMouseLeave={() => onHover(false)}
        onFocus={() => onHover(true)}
        onBlur={() => onHover(false)}
      >
        <title>{`${node.label} – ${caption}`}</title>
        {open && (
          <rect
            x={x - 3}
            y={y - 3}
            width={width + 6}
            height={h + 6}
            rx={13}
            fill={color}
            opacity={0.18}
            filter="url(#spider-glow)"
          />
        )}
        <rect
          x={x}
          y={y}
          width={width}
          height={h}
          rx={10}
          fill="var(--card)"
          stroke={open ? color : lit ? 'var(--muted-foreground)' : 'var(--border)'}
          strokeWidth={open ? 1.8 : 1}
          className="transition-[stroke] duration-200"
        />
        <rect x={x + 6} y={y + 8} width={3} height={h - 16} rx={1.5} fill={color} />
        {node.isNew && (
          <g data-testid="new-badge">
            <rect
              x={x + width - 46}
              y={y - 7}
              width={34}
              height={14}
              rx={7}
              fill="var(--emerald)"
            />
            <text
              x={x + width - 29}
              y={y + 3}
              textAnchor="middle"
              className="fill-white text-[9px] font-bold"
            >
              New
            </text>
          </g>
        )}
        <text x={x + 16} y={y + 17} className="fill-foreground font-mono text-[12px] font-semibold">
          {shorten(node.label, Math.max(8, Math.floor(textWidth / LABEL_CHAR)))}
        </text>
        <text x={x + 16} y={y + 32} className="fill-muted-foreground text-[10.5px]">
          {shorten(caption, Math.max(8, Math.floor(textWidth / CAPTION_CHAR)))}
        </text>
        {expandable && (
          <>
            <text
              x={x + width - 30}
              y={y + h / 2 + 4}
              textAnchor="end"
              className="fill-foreground text-[11px] font-semibold tabular-nums"
            >
              {badge}
            </text>
            <circle
              cx={x + width - 16}
              cy={y + h / 2}
              r={9}
              fill={open ? color : 'var(--surface-2)'}
              fillOpacity={open ? 0.22 : 1}
            />
            <path
              d="M -2 -3.5 L 2 0 L -2 3.5"
              transform={`translate(${x + width - 16} ${y + h / 2}) rotate(${open ? 180 : 0})`}
              fill="none"
              stroke={open ? color : 'var(--muted-foreground)'}
              strokeWidth={1.6}
              strokeLinecap="round"
              strokeLinejoin="round"
            />
          </>
        )}
      </g>
    </g>
  )
}
