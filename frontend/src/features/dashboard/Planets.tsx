import { memo } from 'react'
import { ORBIT_TILT, PLANETS, planetAt } from './planet-orbit'

/** The faint orbit lines of the planets (behind everything; they never change, so they are drawn once). */
export const PlanetOrbits = memo(function PlanetOrbits({
  cx,
  cy,
  radius,
}: {
  cx: number
  cy: number
  radius: number
}) {
  return (
    <g className="planet-orbits" aria-hidden="true">
      {PLANETS.map((p) => (
        <ellipse
          key={p.name}
          cx={cx}
          cy={cy}
          rx={radius * p.orbit}
          ry={radius * p.orbit * ORBIT_TILT}
          fill="none"
        />
      ))}
    </g>
  )
})

/** Shaded colour of every planet, defined once. */
export const PlanetGradients = memo(function PlanetGradients() {
  return (
    <>
      {PLANETS.map((p) => (
        <radialGradient
          key={p.name}
          id={`planet-${p.name.toLowerCase()}`}
          cx="35%"
          cy="35%"
          r="70%"
        >
          <stop offset="0%" stopColor={p.light} />
          <stop offset="100%" stopColor={p.dark} />
        </radialGradient>
      ))}
    </>
  )
})

/**
 * The seven planets circling the globe at <seconds> on the globe's clock. Drawn twice around the globe – <layer>
 * "back" before it and "front" after it – so a planet passes behind the globe on the far half of its orbit.
 * Decoration only: hidden from screen readers and never takes a click.
 */
export function Planets({
  cx,
  cy,
  radius,
  layer,
  seconds,
}: {
  cx: number
  cy: number
  radius: number
  layer: 'back' | 'front'
  seconds: number
}) {
  return (
    <g aria-hidden="true" className="planets">
      {PLANETS.map((p) => {
        const at = planetAt(p, seconds, cx, cy, radius)
        if (at.front !== (layer === 'front')) return null
        const size = p.size * at.scale
        return (
          <g key={p.name}>
            {p.ring && (
              <ellipse
                cx={at.x}
                cy={at.y}
                rx={size * 2.1}
                ry={size * 0.6}
                fill="none"
                stroke={p.light}
                strokeOpacity="0.7"
                strokeWidth={size * 0.35}
                transform={`rotate(-18 ${at.x} ${at.y})`}
              />
            )}
            <circle cx={at.x} cy={at.y} r={size} fill={`url(#planet-${p.name.toLowerCase()})`} />
          </g>
        )
      })}
    </g>
  )
}
