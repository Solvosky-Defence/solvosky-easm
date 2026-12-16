import { useEffect, useState } from 'react'
import type { RefObject } from 'react'

/**
 * Pauses the SMIL animations of the SVG that holds <ref> while the browser tab is hidden or the map is scrolled out
 * of view, and resumes them when it is back. Returns whether it is paused, so CSS animations can pause too. Saves
 * battery and CPU when nobody is looking.
 */
export function usePauseWhenHidden(ref: RefObject<SVGGElement | null>): boolean {
  const [tabHidden, setTabHidden] = useState(() => document.visibilityState === 'hidden')
  const [offScreen, setOffScreen] = useState(false)

  useEffect(() => {
    const onVisibility = () => setTabHidden(document.visibilityState === 'hidden')
    document.addEventListener('visibilitychange', onVisibility)
    return () => document.removeEventListener('visibilitychange', onVisibility)
  }, [])

  useEffect(() => {
    const svg = ref.current?.ownerSVGElement
    if (!svg || typeof IntersectionObserver === 'undefined') return
    const observer = new IntersectionObserver(([entry]) => setOffScreen(!entry?.isIntersecting))
    observer.observe(svg)
    return () => observer.disconnect()
  }, [ref])

  const paused = tabHidden || offScreen

  useEffect(() => {
    const svg = ref.current?.ownerSVGElement
    if (paused) svg?.pauseAnimations?.()
    else svg?.unpauseAnimations?.()
  }, [paused, ref])

  return paused
}
