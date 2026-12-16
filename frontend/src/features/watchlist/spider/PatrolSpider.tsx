import { SpiderShape } from './SpiderShape'
import type { SpiderRound } from './spider-round'
import type { Point } from './web-geometry'

/**
 * The SpiderMap's one spider, doing its round: spinning the webs and walking the map's links out to check the
 * identifiers and assets on show, over and over. With reduced motion it rests at the centre of its first web.
 */
export function PatrolSpider({
  round,
  rest,
  still,
}: {
  round: SpiderRound
  rest: Point
  still: boolean
}) {
  if (still) {
    return (
      <g transform={`translate(${rest.x} ${rest.y})`} data-testid="patrol-spider">
        <SpiderShape />
      </g>
    )
  }

  return (
    <g data-testid="patrol-spider">
      <SpiderShape />
      <animateMotion
        path={round.d}
        dur={`${round.seconds}s`}
        rotate="auto"
        calcMode="linear"
        keyPoints={round.keyPoints}
        keyTimes={round.keyTimes}
        repeatCount="indefinite"
      />
    </g>
  )
}
