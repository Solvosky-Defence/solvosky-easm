import { between, easeInOut } from './globe'
import type { Rotation } from './globe'

/** What the globe shows: which way it is turned and how far it is zoomed in. */
export interface GlobeView {
  rotation: Rotation
  zoom: number
}

/** A flight from one view to another, started at <start> (ms, animation-frame time). */
export interface Flight {
  from: GlobeView
  to: GlobeView
  start: number
  duration: number
}

/** A flight to a place takes this long; zooming alone takes ZOOM_MS. */
export const FLIGHT_MS = 1400
export const ZOOM_MS = 650

/** Frames are drawn at most this often (about 30 per second): smooth, and light on the computer. */
export const FRAME_MS = 33

/**
 * Zoom during a flight: out to the whole globe in the first half (when zoomed in), then in to the target in the
 * second half – like a plane climbing, crossing and landing, so the viewer sees where the next place is.
 */
export function flightZoom(from: number, to: number, t: number): number {
  const p = Math.min(1, Math.max(0, t))
  if (p < 0.5) return from + (1 - from) * easeInOut(p * 2)
  return 1 + (to - 1) * easeInOut((p - 0.5) * 2)
}

/** The view at <now> during a flight, and whether it has arrived. */
export function flightAt(flight: Flight, now: number): { view: GlobeView; done: boolean } {
  const t = Math.min(1, Math.max(0, (now - flight.start) / flight.duration))
  return {
    view: {
      rotation: between(flight.from.rotation, flight.to.rotation, t),
      zoom: flightZoom(flight.from.zoom, flight.to.zoom, t),
    },
    done: t >= 1,
  }
}

/** Zoom part way through a plain zoom (buttons, closing a place). */
export function zoomAt(
  from: number,
  to: number,
  start: number,
  now: number,
): { zoom: number; done: boolean } {
  const t = Math.min(1, Math.max(0, (now - start) / ZOOM_MS))
  return { zoom: from + (to - from) * easeInOut(t), done: t >= 1 }
}
