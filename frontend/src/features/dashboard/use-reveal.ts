import { useEffect, useState } from 'react'

/** True one frame after the first paint, so CSS transitions animate from their empty state (bars, arcs, charts). */
export function useReveal(): boolean {
  const [shown, setShown] = useState(false)
  useEffect(() => {
    if (typeof requestAnimationFrame === 'undefined') {
      setShown(true)
      return undefined
    }
    const frame = requestAnimationFrame(() => setShown(true))
    return () => cancelAnimationFrame(frame)
  }, [])
  return shown
}
