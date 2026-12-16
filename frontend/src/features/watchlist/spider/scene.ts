/** Where everything sits on the SpiderMap canvas for the opened path (pure, unit-tested). */
import { columnRows, rowTops, SPIDER, spiderHeight } from './layout'
import type { SpiderColumn } from './layout'
import { patrolTargets } from './patrol-targets'
import type { Patrol } from './spider-round'
import type { Point } from './web-geometry'

/** A column that is still loading (skeleton cards) or failed (message with retry). */
export interface PendingColumn {
  level: number
  state: 'loading' | 'error'
  onRetry?: () => void
}

export interface PlacedColumn {
  column: SpiderColumn
  spec: (typeof SPIDER.columns)[number]
  /** Top of each row (nodes, then the "more" row). */
  tops: number[]
  /** Where this column's legs start: the hub, or the right edge of the opened node in the column before. */
  anchor: Point
}

export interface Scene {
  height: number
  hubY: number
  placed: PlacedColumn[]
  /** What the spider checks: the newest column, riskiest first. */
  patrol: Patrol | undefined
  /** Where a column that is still loading (or failed) goes. */
  pending: { spec: (typeof SPIDER.columns)[number]; anchor: Point; y: number } | undefined
}

export function buildScene(columns: SpiderColumn[], path: string[], pendingLevel?: number): Scene {
  const height = spiderHeight(columns)
  const hubY = SPIDER.headerHeight + (height - SPIDER.headerHeight) / 2
  const centres: Point[] = [{ x: SPIDER.hub.x + SPIDER.hub.r, y: hubY }]

  const placed = columns.map((column) => {
    const spec = SPIDER.columns[column.level - 1]!
    const tops = rowTops(columnRows(column), height)
    const anchor = centres[column.level - 1] ?? centres[0]!
    const open = column.nodes.findIndex((n) => n.key === path[column.level - 1])
    if (open >= 0) {
      centres[column.level] = { x: spec.x + spec.width, y: tops[open]! + SPIDER.cardHeight / 2 }
    }
    return { column, spec, tops, anchor }
  })

  const deepest = placed.at(-1)
  const patrol = deepest && {
    from: deepest.anchor,
    targets: patrolTargets(deepest.column.nodes, deepest.tops, deepest.spec.x, deepest.spec.width),
  }

  const pendingSpec = pendingLevel ? SPIDER.columns[pendingLevel - 1] : undefined
  const pendingAnchor = pendingLevel ? centres[pendingLevel - 1] : undefined
  const pending =
    pendingSpec && pendingAnchor
      ? {
          spec: pendingSpec,
          anchor: pendingAnchor,
          // Skeleton cards sit level with the node that was opened, kept inside the canvas.
          y: Math.min(
            height - SPIDER.row - SPIDER.pad,
            Math.max(SPIDER.headerHeight + SPIDER.row + SPIDER.pad, pendingAnchor.y),
          ),
        }
      : undefined

  return { height, hubY, placed, patrol, pending }
}
