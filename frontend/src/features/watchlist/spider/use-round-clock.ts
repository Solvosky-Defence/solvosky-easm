import { useEffect, useState } from 'react'
import type { RefObject } from 'react'

/** How often the status line looks at the spider's clock. */
const TICK_MS = 400

/**
 * Where the spider is in its round (0–1), read from the SVG's own animation clock so the status line always matches
 * what is drawn, also after a pause. Null when there is no running animation (animation off, or no SMIL support).
 */
export function useRoundClock(
  svgRef: RefObject<SVGSVGElement | null>,
  seconds: number,
  running: boolean,
): number | null {
  const [fraction, setFraction] = useState<number | null>(null)

  useEffect(() => {
    if (!running || seconds <= 0) return
    const read = () => {
      const now = svgRef.current?.getCurrentTime?.()
      setFraction(typeof now === 'number' ? (now % seconds) / seconds : null)
    }
    read()
    const timer = window.setInterval(read, TICK_MS)
    return () => window.clearInterval(timer)
  }, [svgRef, seconds, running])

  return running ? fraction : null
}
