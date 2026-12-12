/** A planet circling the globe in the background (decoration only). */
export interface Planet {
  name: string
  /** Lit and shaded colour of its ball. */
  light: string
  dark: string
  /** Radius in viewBox units. */
  size: number
  /** Orbit size as a multiple of the globe's radius (horizontal half-axis). */
  orbit: number
  /** Seconds for one full circle. */
  period: number
  /** Start angle (radians), so they do not line up. */
  phase: number
  ring?: boolean
}

/** The seven other planets of the solar system, inner ones closer and faster, as in nature. */
export const PLANETS: Planet[] = [
  {
    name: 'Mercury',
    light: '#d6d3d1',
    dark: '#78716c',
    size: 3,
    orbit: 1.32,
    period: 34,
    phase: 0.4,
  },
  {
    name: 'Venus',
    light: '#fde68a',
    dark: '#b45309',
    size: 4.5,
    orbit: 1.5,
    period: 48,
    phase: 2.1,
  },
  {
    name: 'Mars',
    light: '#fca5a5',
    dark: '#b91c1c',
    size: 3.8,
    orbit: 1.7,
    period: 62,
    phase: 4.0,
  },
  {
    name: 'Jupiter',
    light: '#fed7aa',
    dark: '#9a3412',
    size: 9,
    orbit: 2.0,
    period: 90,
    phase: 5.3,
  },
  {
    name: 'Saturn',
    light: '#fef3c7',
    dark: '#a16207',
    size: 7.5,
    orbit: 2.3,
    period: 120,
    phase: 1.2,
    ring: true,
  },
  {
    name: 'Uranus',
    light: '#a5f3fc',
    dark: '#0e7490',
    size: 5.5,
    orbit: 2.55,
    period: 150,
    phase: 3.3,
  },
  {
    name: 'Neptune',
    light: '#93c5fd',
    dark: '#1d4ed8',
    size: 5.2,
    orbit: 2.8,
    period: 180,
    phase: 0.9,
  },
]

/** How flat the orbits look: the orbit plane is seen from slightly above. */
export const ORBIT_TILT = 0.26

/**
 * Where a planet is after <seconds>: on a tilted ellipse around the globe's centre. <front> is true on the near half
 * of the orbit (drawn over the globe); there the planet also looks a little bigger.
 */
export function planetAt(
  planet: Planet,
  seconds: number,
  cx: number,
  cy: number,
  globeRadius: number,
): { x: number; y: number; front: boolean; scale: number } {
  const angle = planet.phase + (seconds / planet.period) * Math.PI * 2
  const rx = globeRadius * planet.orbit
  const depth = Math.sin(angle)
  return {
    x: cx + Math.cos(angle) * rx,
    y: cy + depth * rx * ORBIT_TILT,
    front: depth > 0,
    scale: 0.85 + 0.25 * ((depth + 1) / 2),
  }
}
