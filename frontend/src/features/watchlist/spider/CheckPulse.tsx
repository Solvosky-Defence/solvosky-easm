import { pulseTiming } from './spider-round'
import type { Window } from './spider-round'
import type { PatrolTarget } from './patrol-targets'

/**
 * A ring in the asset's risk colour that lights up around its card while the spider checks it, in step with the
 * spider's round (same SMIL timeline).
 */
export function CheckPulse({
  target,
  check,
  roundSeconds,
}: {
  target: PatrolTarget
  check: Window
  roundSeconds: number
}) {
  const { box, color } = target
  const timing = pulseTiming(check)

  return (
    <rect
      x={box.x - 5}
      y={box.y - 5}
      width={box.width + 10}
      height={box.height + 10}
      rx={14}
      fill={color}
      fillOpacity={0.08}
      stroke={color}
      strokeWidth={2}
      opacity={0}
      filter="url(#spider-red-glow)"
      data-testid="check-pulse"
    >
      <animate
        attributeName="opacity"
        values={timing.values}
        keyTimes={timing.keyTimes}
        dur={`${roundSeconds}s`}
        repeatCount="indefinite"
      />
    </rect>
  )
}
