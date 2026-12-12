import { geoDistance } from 'd3-geo'

/** Globe rotation as d3 uses it: [λ (turn east–west), φ (tilt north–south)] in degrees. */
export type Rotation = [number, number]

/** Most the globe tilts towards a pole, so the poles never turn to face the viewer upside down. */
export const MAX_TILT = 60

/** Degrees per second while the globe turns by itself. */
export const SPIN_SPEED = 6

/** Normalises a longitude-like angle to −180 … 180. */
export function wrap(angle: number): number {
  const a = ((((angle + 180) % 360) + 360) % 360) - 180
  return a === -180 ? 180 : a
}

/** The rotation that brings a place to the centre of the globe. */
export function rotationTo(longitude: number, latitude: number): Rotation {
  return [wrap(-longitude), clampTilt(-latitude)]
}

export function clampTilt(tilt: number): number {
  return Math.min(MAX_TILT, Math.max(-MAX_TILT, tilt))
}

/** True when the place is on the side of the globe facing the viewer (a little margin hides markers on the rim). */
export function isFacing(
  rotation: Rotation,
  longitude: number,
  latitude: number,
  margin = 0.08,
): boolean {
  return geoDistance([longitude, latitude], [-rotation[0], -rotation[1]]) < Math.PI / 2 - margin
}

/**
 * Rotation after dragging by (dx, dy) screen pixels from <start>: right turns the globe east, down tilts it towards
 * the north pole. Zoomed in, the same drag turns it less, so the place under the cursor keeps up.
 */
export function dragTo(start: Rotation, dx: number, dy: number, zoom: number): Rotation {
  const sensitivity = 0.28 / Math.max(1, zoom)
  return [wrap(start[0] + dx * sensitivity), clampTilt(start[1] - dy * sensitivity)]
}

/** Rotation after turning by itself for <seconds>. */
export function spin(rotation: Rotation, seconds: number): Rotation {
  return [wrap(rotation[0] + SPIN_SPEED * seconds), rotation[1]]
}

/** Smooth start and stop. */
export function easeInOut(t: number): number {
  const p = Math.min(1, Math.max(0, t))
  return p < 0.5 ? 4 * p * p * p : 1 - (-2 * p + 2) ** 3 / 2
}

/** In-between rotation on the way from <from> to <to>, taking the short way round. */
export function between(from: Rotation, to: Rotation, t: number): Rotation {
  const e = easeInOut(t)
  return [wrap(from[0] + wrap(to[0] - from[0]) * e), from[1] + (to[1] - from[1]) * e]
}

/** One star of the background. */
export interface Star {
  x: number
  y: number
  r: number
  opacity: number
}

/**
 * A fixed, evenly spread star field (a small seeded random generator, so the same stars appear on every render and
 * every visit).
 */
export function starField(count: number, width: number, height: number, seed = 7): Star[] {
  let state = seed >>> 0
  const next = () => {
    state = (Math.imul(state, 1664525) + 1013904223) >>> 0
    return state / 2 ** 32
  }
  return Array.from({ length: Math.max(0, count) }, () => ({
    x: Math.round(next() * width * 10) / 10,
    y: Math.round(next() * height * 10) / 10,
    r: 0.4 + Math.round(next() * 10) / 10,
    opacity: 0.25 + Math.round(next() * 55) / 100,
  }))
}
