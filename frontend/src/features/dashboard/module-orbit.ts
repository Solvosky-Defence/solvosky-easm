import { moduleAccent } from '../../config/module-icons'
import type { Accent } from '../../config/module-icons'
import type { ModuleDefinition } from '../catalog/api'

/** A security module circling the globe (decoration with its name; never takes a click). */
export interface OrbitingModule {
  code: string
  name: string
  iconKey: string
  /** Lit, middle and shaded colour of its planet, in the hue of its menu icon. */
  light: string
  color: string
  dark: string
  /** Radius of its planet in viewBox units (they differ, as planets do). */
  size: number
  /** A Saturn-like ring around it. */
  ring: boolean
  /** Orbit size as a multiple of the globe's radius (horizontal half-axis). */
  orbit: number
  /** Seconds for one full circle. */
  period: number
  /** Start angle (radians), spread by the golden angle so the modules do not bunch up. */
  phase: number
}

/** How flat the orbits look: the orbit plane is seen from slightly above. */
export const ORBIT_TILT = 0.26

const INNER_ORBIT = 1.35
const OUTER_ORBIT = 2.75
const INNER_PERIOD = 46
const PERIOD_STEP = 18
const GOLDEN_ANGLE = Math.PI * (3 - Math.sqrt(5))
const SIZES = [10, 11.5, 12.5, 10.5, 12, 11]
/** Every fourth module wears a ring. */
const RING_EVERY = 4

/** Planet colours per menu accent: lit side, body, shaded side. */
export const PLANET_COLOURS: Record<Accent, [string, string, string]> = {
  violet: ['#ede9fe', '#8b5cf6', '#3b0764'],
  cyan: ['#cffafe', '#06b6d4', '#164e63'],
  amber: ['#fef3c7', '#f59e0b', '#78350f'],
  emerald: ['#d1fae5', '#10b981', '#064e3b'],
  high: ['#ffedd5', '#f97316', '#7c2d12'],
  critical: ['#fee2e2', '#ef4444', '#7f1d1d'],
  info: ['#dbeafe', '#3b82f6', '#1e3a8a'],
  primary: ['#fee2e2', '#dc2626', '#7f1d1d'],
  muted: ['#f1f5f9', '#94a3b8', '#334155'],
}

/**
 * The organisation's modules (menu order, hidden ones left out) as orbiting tiles: first module on the inner,
 * fastest orbit, the last on the outer, slowest one, each starting at a different angle.
 */
export function orbitingModules(modules: readonly ModuleDefinition[]): OrbitingModule[] {
  const shown = [...modules]
    .filter((m) => m.status !== 'Hidden')
    .sort((a, b) => a.displayOrder - b.displayOrder)
  const step = shown.length > 1 ? (OUTER_ORBIT - INNER_ORBIT) / (shown.length - 1) : 0
  return shown.map((m, i) => {
    const [light, color, dark] = PLANET_COLOURS[moduleAccent(m.iconKey)]
    return {
      code: m.code,
      name: m.name,
      iconKey: m.iconKey,
      light,
      color,
      dark,
      size: SIZES[i % SIZES.length]!,
      ring: i % RING_EVERY === RING_EVERY - 1,
      orbit: INNER_ORBIT + step * i,
      period: INNER_PERIOD + PERIOD_STEP * i,
      phase: 0.5 + i * GOLDEN_ANGLE,
    }
  })
}

/**
 * Where a module is after <seconds>: on a tilted ellipse around the globe's centre. <front> is true on the near half
 * of the orbit (drawn over the globe); there the module also looks a little bigger.
 */
export function orbitAt(
  body: Pick<OrbitingModule, 'orbit' | 'period' | 'phase'>,
  seconds: number,
  cx: number,
  cy: number,
  globeRadius: number,
): { x: number; y: number; front: boolean; scale: number } {
  const angle = body.phase + (seconds / body.period) * Math.PI * 2
  const rx = globeRadius * body.orbit
  const depth = Math.sin(angle)
  return {
    x: cx + Math.cos(angle) * rx,
    y: cy + depth * rx * ORBIT_TILT,
    front: depth > 0,
    scale: 0.85 + 0.25 * ((depth + 1) / 2),
  }
}
