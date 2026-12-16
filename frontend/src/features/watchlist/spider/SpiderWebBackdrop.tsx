import { useEffect, useRef } from 'react'
import { cn } from '../../../lib/cn'
import { prefersReducedMotion } from '../../dashboard/use-count-up'
import { CheckPulse } from './CheckPulse'
import { PatrolSpider } from './PatrolSpider'
import type { PatrolTarget } from './patrol-targets'
import type { SpiderRound } from './spider-round'
import { usePauseWhenHidden } from './use-pause-when-hidden'
import { useShimmer } from './use-shimmer'
import type { Point, WebSpec } from './web-geometry'
import { WebSilk } from './WebSilk'

/**
 * Background of the SpiderMap: webs in the colour of the organisation's risk (the one around it sized by its attack
 * surface), and one dark-red spider that spins them and walks the map's links to check the assets on show, riskiest
 * first, each card lighting up while it is checked. The web shimmers when new hosts or IPs appear and dims while the
 * user hovers the map. Decorative only: hidden from screen readers and never catches the pointer. Drawn still when
 * the animation is off or reduced motion is preferred; paused while the tab is hidden or the map is off screen.
 */
export function SpiderWebBackdrop({
  hub,
  webs,
  round,
  targets,
  tone,
  motion,
  calm,
  fresh,
}: {
  hub: Point
  webs: WebSpec[]
  round: SpiderRound
  targets: PatrolTarget[]
  /** Colour of the webs: the organisation's highest open alert. */
  tone: string
  /** The user's animation switch. */
  motion: boolean
  /** The user is working on the map: step back. */
  calm: boolean
  /** New hosts and IPs on show. */
  fresh: number
}) {
  const ref = useRef<SVGGElement>(null)
  const paused = usePauseWhenHidden(ref)
  const shimmering = useShimmer(fresh)
  const still = !motion || prefersReducedMotion()

  // A new round (other assets on show) starts from the beginning, so the spider, silk and rings stay in step.
  useEffect(() => {
    ref.current?.ownerSVGElement?.setCurrentTime?.(0)
  }, [round.d])

  return (
    <g
      ref={ref}
      aria-hidden="true"
      pointerEvents="none"
      data-testid="spider-backdrop"
      className={cn(
        'spider-backdrop',
        paused && 'spider-paused',
        calm && 'spider-calm',
        shimmering && !still && 'spider-shimmer',
      )}
    >
      <defs>
        <filter id="spider-red-glow" x="-100%" y="-100%" width="300%" height="300%">
          <feGaussianBlur in="SourceGraphic" stdDeviation="2" result="blur" />
          <feMerge>
            <feMergeNode in="blur" />
            <feMergeNode in="SourceGraphic" />
          </feMerge>
        </filter>
      </defs>

      <g key={`${round.d}-${still}`}>
        <g className="spider-webs">
          {webs.map((spec, i) => (
            <WebSilk
              key={i}
              spec={spec}
              index={i}
              tone={tone}
              roundSeconds={round.seconds}
              spinning={round.spinning[i]}
              still={still}
            />
          ))}
        </g>
        {!still &&
          targets.map((target, i) => (
            <CheckPulse
              key={i}
              target={target}
              check={round.checks[i]!}
              roundSeconds={round.seconds}
            />
          ))}
        <PatrolSpider round={round} rest={hub} still={still} />
      </g>
    </g>
  )
}
