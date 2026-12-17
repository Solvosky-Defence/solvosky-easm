import { useEffect, useRef, useState } from 'react'
import type { RefObject } from 'react'
import { rotationTo, spin } from './globe'
import type { Rotation } from './globe'
import { FLIGHT_MS, FRAME_MS, flightAt, zoomAt } from './globe-motion'
import type { Flight, GlobeView } from './globe-motion'
import { prefersReducedMotion } from './use-count-up'

/** A place to fly to; a new object starts a new flight. */
export interface GlobeFocus {
  longitude: number
  latitude: number
  zoom: number
}

/**
 * All the globe's movement in ONE animation loop (at most ~30 frames per second, and none while the globe is off
 * screen or the tab is hidden): turning by itself, flights to a place, zooming, and the orbiting modules' clock. One state
 * update per frame keeps the page responsive. With reduced motion everything jumps to its end state.
 */
export function useGlobeMotion({
  frame,
  zoom,
  focus,
  spinning,
}: {
  frame: RefObject<Element | null>
  zoom: number
  focus: GlobeFocus | null
  spinning: boolean
}) {
  const reduced = prefersReducedMotion()
  const [state, setState] = useState<{ view: GlobeView; seconds: number }>({
    view: { rotation: [-78, -18], zoom }, // starts over South Asia
    seconds: 0,
  })
  const view = useRef<GlobeView>(state.view)
  const flight = useRef<Flight | null>(null)
  const zoomTween = useRef<{ from: number; to: number; start: number } | null>(null)
  const spinRef = useRef(spinning)
  const idleUntil = useRef(0)
  const inView = useRef(true)
  const dirty = useRef(false)

  useEffect(() => {
    spinRef.current = spinning
  }, [spinning])

  // Off screen: no frames at all.
  useEffect(() => {
    const element = frame.current
    if (!element || typeof IntersectionObserver === 'undefined') return undefined
    const observer = new IntersectionObserver(([entry]) => {
      inView.current = entry?.isIntersecting ?? true
    })
    observer.observe(element)
    return () => observer.disconnect()
  }, [frame])

  /** Shows a view now (drag, reduced motion). */
  const show = (next: GlobeView) => {
    view.current = next
    dirty.current = true
    if (reduced) setState((s) => ({ ...s, view: next }))
  }

  // A new place: fly there (out, across, in).
  useEffect(() => {
    if (!focus) return
    const to: GlobeView = {
      rotation: rotationTo(focus.longitude, focus.latitude),
      zoom: focus.zoom,
    }
    zoomTween.current = null
    if (reduced || typeof performance === 'undefined') {
      flight.current = null
      view.current = to
      setState((s) => ({ ...s, view: to }))
      return
    }
    flight.current = { from: view.current, to, start: performance.now(), duration: FLIGHT_MS }
  }, [focus, reduced])

  // A new zoom from the buttons or from closing a place (a flight already carries its own zoom).
  useEffect(() => {
    if (flight.current || Math.abs(view.current.zoom - zoom) < 0.001) return
    if (reduced || typeof performance === 'undefined') {
      view.current = { ...view.current, zoom }
      setState((s) => ({ ...s, view: view.current }))
      return
    }
    zoomTween.current = { from: view.current.zoom, to: zoom, start: performance.now() }
  }, [zoom, reduced])

  // The one loop.
  useEffect(() => {
    if (reduced || typeof requestAnimationFrame === 'undefined') return undefined
    let id = 0
    let last = 0
    let drawn = 0
    const step = (now: number) => {
      id = requestAnimationFrame(step)
      const elapsed = last === 0 ? 0 : now - last
      last = now
      if (!inView.current) return

      const f = flight.current
      if (f) {
        const at = flightAt(f, now)
        view.current = at.view
        if (at.done) flight.current = null
      } else if (zoomTween.current) {
        const z = zoomTween.current
        const at = zoomAt(z.from, z.to, z.start, now)
        view.current = { ...view.current, zoom: at.zoom }
        if (at.done) zoomTween.current = null
      } else if (spinRef.current && Date.now() >= idleUntil.current) {
        view.current = { ...view.current, rotation: spin(view.current.rotation, elapsed / 1000) }
      }

      if (now - drawn < FRAME_MS && !dirty.current) return
      drawn = now
      dirty.current = false
      setState({ view: view.current, seconds: now / 1000 })
    }
    id = requestAnimationFrame(step)
    return () => cancelAnimationFrame(id)
  }, [reduced])

  return {
    view: state.view,
    seconds: state.seconds,
    /** Current view at this moment (for starting a drag). */
    now: () => view.current,
    /** Turns the globe to a rotation at once (dragging) and stops any flight. */
    turnTo: (rotation: Rotation) => {
      flight.current = null
      show({ ...view.current, rotation })
    },
    /** Keeps the globe still for a moment after a drag. */
    restFor: (ms: number) => {
      idleUntil.current = Date.now() + ms
    },
  }
}
