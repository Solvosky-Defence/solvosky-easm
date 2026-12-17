import { memo } from 'react'
import { moduleIcon } from '../../config/module-icons'
import { ORBIT_TILT, orbitAt } from './module-orbit'
import type { OrbitingModule } from './module-orbit'

/** The faint orbit lines of the modules (behind everything; drawn once per module list). */
export const ModuleOrbitLines = memo(function ModuleOrbitLines({
  modules,
  cx,
  cy,
  radius,
}: {
  modules: OrbitingModule[]
  cx: number
  cy: number
  radius: number
}) {
  return (
    <g className="module-orbit-lines" aria-hidden="true">
      {modules.map((m) => (
        <ellipse
          key={m.code}
          cx={cx}
          cy={cy}
          rx={radius * m.orbit}
          ry={radius * m.orbit * ORBIT_TILT}
          fill="none"
        />
      ))}
    </g>
  )
})

/** Sphere shading of every module planet plus the shared night-side shadow and shine, defined once. */
export const ModuleGradients = memo(function ModuleGradients({
  modules,
}: {
  modules: OrbitingModule[]
}) {
  return (
    <>
      {modules.map((m) => (
        <radialGradient key={m.code} id={`orbit-${m.code}`} cx="34%" cy="30%" r="78%">
          <stop offset="0%" stopColor={m.light} />
          <stop offset="45%" stopColor={m.color} />
          <stop offset="100%" stopColor={m.dark} />
        </radialGradient>
      ))}
      <radialGradient id="orbit-night" cx="30%" cy="28%" r="90%">
        <stop offset="55%" stopColor="#000" stopOpacity="0" />
        <stop offset="100%" stopColor="#000" stopOpacity="0.45" />
      </radialGradient>
      <radialGradient id="orbit-shine" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stopColor="#fff" stopOpacity="0.7" />
        <stop offset="100%" stopColor="#fff" stopOpacity="0" />
      </radialGradient>
    </>
  )
})

/** Upper (behind the planet) or lower (in front of it) half of a tilted ring. */
function ringArc(x: number, y: number, rx: number, ry: number, half: 'back' | 'front') {
  const sweep = half === 'front' ? 0 : 1
  return `M ${x - rx} ${y} A ${rx} ${ry} 0 0 ${sweep} ${x + rx} ${y}`
}

/**
 * The modules circling the globe at <seconds> on the globe's clock, each drawn as a small shaded planet in its menu
 * colour with the module's icon on it and its name below. Drawn twice around the globe – <layer> "back" before it
 * and "front" after it – so a planet passes behind the globe on the far half of its orbit. Hidden from screen
 * readers and never takes a click.
 */
export function ModuleOrbits({
  modules,
  cx,
  cy,
  radius,
  layer,
  seconds,
}: {
  modules: OrbitingModule[]
  cx: number
  cy: number
  radius: number
  layer: 'back' | 'front'
  seconds: number
}) {
  return (
    <g aria-hidden="true" className="orbit-modules">
      {modules.map((m) => {
        const at = orbitAt(m, seconds, cx, cy, radius)
        if (at.front !== (layer === 'front')) return null
        const r = m.size * at.scale
        const Icon = moduleIcon(m.iconKey)
        const ring = m.ring && {
          rx: r * 2,
          ry: r * 0.55,
          transform: `rotate(-16 ${at.x} ${at.y})`,
        }
        return (
          <g key={m.code} className={at.front ? undefined : 'orbit-far'}>
            <circle cx={at.x} cy={at.y} r={r * 1.9} fill={m.color} opacity="0.14" />
            {ring && (
              <path
                d={ringArc(at.x, at.y, ring.rx, ring.ry, 'back')}
                transform={ring.transform}
                fill="none"
                stroke={m.light}
                strokeOpacity="0.55"
                strokeWidth={r * 0.28}
              />
            )}
            <circle cx={at.x} cy={at.y} r={r} fill={`url(#orbit-${m.code})`} />
            <circle cx={at.x} cy={at.y} r={r} fill="url(#orbit-night)" />
            <circle
              cx={at.x}
              cy={at.y}
              r={r - 0.4}
              fill="none"
              stroke={m.light}
              strokeOpacity="0.45"
              strokeWidth="0.8"
            />
            <ellipse
              cx={at.x - r * 0.38}
              cy={at.y - r * 0.42}
              rx={r * 0.38}
              ry={r * 0.24}
              fill="url(#orbit-shine)"
              transform={`rotate(-30 ${at.x - r * 0.38} ${at.y - r * 0.42})`}
            />
            <Icon
              x={at.x - r * 0.48}
              y={at.y - r * 0.48}
              width={r * 0.96}
              height={r * 0.96}
              color="#fff"
              strokeWidth={2.4}
              opacity={0.92}
            />
            {ring && (
              <path
                d={ringArc(at.x, at.y, ring.rx, ring.ry, 'front')}
                transform={ring.transform}
                fill="none"
                stroke={m.light}
                strokeOpacity="0.8"
                strokeWidth={r * 0.28}
              />
            )}
            <text
              x={at.x}
              y={at.y + r + (ring ? 12 : 10)}
              textAnchor="middle"
              className="orbit-module-name"
              fontSize={8.5 * at.scale}
            >
              {m.name}
            </text>
          </g>
        )
      })}
    </g>
  )
}
