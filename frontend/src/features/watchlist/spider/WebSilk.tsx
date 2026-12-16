import type { CSSProperties } from 'react'
import { silkTiming } from './spider-round'
import type { Window } from './spider-round'
import { spinPath, twinklePoints } from './web-geometry'
import type { WebSpec } from './web-geometry'

/**
 * One orb web in the colour of the organisation's risk: its threads brighten and dim, small lights twinkle along its
 * spiral, and when the spider comes to re-spin it the silk disappears and is laid again right behind the spider.
 * When still, the web is simply drawn (the CSS animations stop too).
 */
export function WebSilk({
  spec,
  index,
  tone,
  roundSeconds,
  spinning,
  still,
}: {
  spec: WebSpec
  /** Staggers the glow so the webs never brighten in step. */
  index: number
  /** Colour of the threads and lights. */
  tone: string
  roundSeconds: number
  spinning: Window | undefined
  still: boolean
}) {
  const timing = spinning && !still ? silkTiming(spinning) : undefined
  const colour = { '--web': tone } as CSSProperties

  return (
    <g style={colour}>
      <path
        d={spinPath(spec)}
        className="spider-web"
        style={{ animationDelay: `${-index * 2}s` }}
        fill="none"
        strokeWidth={0.9}
        strokeLinejoin="round"
        {...(timing ? { pathLength: 1, strokeDasharray: '1 1' } : {})}
      >
        {timing && (
          <animate
            attributeName="stroke-dashoffset"
            values={timing.values}
            keyTimes={timing.keyTimes}
            dur={`${roundSeconds}s`}
            repeatCount="indefinite"
          />
        )}
      </path>
      {twinklePoints(spec, 14).map((p, i) => (
        <circle
          key={i}
          cx={p.x}
          cy={p.y}
          r={1.8}
          className="spider-twinkle"
          style={{ animationDelay: `${((i * 7 + index * 3) % 11) * 0.4}s` }}
        />
      ))}
    </g>
  )
}
