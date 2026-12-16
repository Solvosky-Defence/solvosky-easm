import { SPIDER } from './layout'
import type { PendingColumn } from './scene'

// Small pieces of the SpiderMap canvas: the "more" row under a long column, and a column that is loading or failed.

export function MoreRow({
  x,
  y,
  width,
  text,
  delay,
  onClick,
}: {
  x: number
  y: number
  width: number
  text: string
  delay: number
  onClick: () => void
}) {
  return (
    <g className="map-card-in" style={{ animationDelay: `${delay}ms` }}>
      <g
        role="button"
        tabIndex={0}
        aria-label={text}
        className="cursor-pointer outline-none"
        onClick={onClick}
        onKeyDown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault()
            onClick()
          }
        }}
      >
        <rect
          x={x}
          y={y + 4}
          width={width}
          height={SPIDER.cardHeight - 8}
          rx={9}
          fill="transparent"
          stroke="var(--border)"
          strokeDasharray="4 4"
        />
        <text
          x={x + width / 2}
          y={y + SPIDER.cardHeight / 2 + 4}
          textAnchor="middle"
          className="fill-primary text-[11px] font-medium"
        >
          {text}
        </text>
      </g>
    </g>
  )
}

export function PendingCards({
  x,
  y,
  width,
  state,
  onRetry,
}: {
  x: number
  y: number
  width: number
  state: PendingColumn['state']
  onRetry?: () => void
}) {
  if (state === 'error') {
    return (
      <g
        role="button"
        tabIndex={0}
        aria-label="This branch could not be loaded. Try again"
        className="cursor-pointer outline-none"
        onClick={onRetry}
        onKeyDown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault()
            onRetry?.()
          }
        }}
      >
        <rect
          x={x}
          y={y - 24}
          width={width}
          height={48}
          rx={10}
          fill="var(--card)"
          stroke="var(--critical)"
          strokeOpacity={0.6}
        />
        <text x={x + 14} y={y - 3} className="fill-foreground text-[11.5px] font-semibold">
          This branch could not be loaded
        </text>
        <text x={x + 14} y={y + 13} className="fill-primary text-[10.5px]">
          Try again
        </text>
      </g>
    )
  }

  return (
    <g role="status" aria-label="Loading what was found">
      {[-1, 0, 1].map((i) => (
        <rect
          key={i}
          x={x}
          y={y - SPIDER.cardHeight / 2 + i * SPIDER.row}
          width={width}
          height={SPIDER.cardHeight}
          rx={10}
          fill="var(--surface-2)"
          className="animate-pulse motion-reduce:animate-none"
        />
      ))}
    </g>
  )
}
