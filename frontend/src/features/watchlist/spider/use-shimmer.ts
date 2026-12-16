import { useEffect, useState } from 'react'

/** How long the web shimmers after new things appear. */
export const SHIMMER_MS = 4000

/**
 * True for a few seconds whenever <count> goes up (new hosts or IPs came onto the map, including the first time
 * some are shown), like a web shaking when something lands on it.
 */
export function useShimmer(count: number): boolean {
  const [seen, setSeen] = useState(0)
  const [shimmering, setShimmering] = useState(false)

  if (count !== seen) {
    setSeen(count)
    if (count > seen) setShimmering(true)
  }

  useEffect(() => {
    if (!shimmering) return
    const timer = window.setTimeout(() => setShimmering(false), SHIMMER_MS)
    return () => window.clearTimeout(timer)
  }, [shimmering, seen])

  return shimmering
}
