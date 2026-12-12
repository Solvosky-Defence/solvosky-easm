import { useEffect, useRef, useState } from 'react'

/** Ease-out: fast at first, gently settling on the final value. */
export function easeOut(progress: number): number {
  const p = Math.min(1, Math.max(0, progress))
  return 1 - (1 - p) ** 3
}

/** The value shown at a moment of the count (whole numbers only). */
export function countAt(from: number, to: number, progress: number): number {
  return Math.round(from + (to - from) * easeOut(progress))
}

/** The person asked their system for less motion: animations show their end state at once. */
export function prefersReducedMotion(): boolean {
  return (
    typeof window !== 'undefined' &&
    !!window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  )
}

/**
 * Counts up from the last shown value to <target> (from 0 when it first appears, and again from 0 whenever
 * <restart> changes – e.g. hovering a module card), so numbers are noticed. With reduced motion the final value shows at once.
 */
export function useCountUp(target: number, duration = 900, restart: unknown = undefined): number {
  const [value, setValue] = useState(() => (prefersReducedMotion() ? target : 0))
  const shown = useRef(value)
  const lastRestart = useRef(restart)

  useEffect(() => {
    if (prefersReducedMotion() || typeof requestAnimationFrame === 'undefined') {
      shown.current = target
      setValue(target)
      return undefined
    }

    if (lastRestart.current !== restart) {
      lastRestart.current = restart
      shown.current = 0
    }

    const from = shown.current
    let frame = 0
    let start: number | undefined
    const step = (time: number) => {
      start ??= time
      const progress = (time - start) / duration
      const next = countAt(from, target, progress)
      shown.current = next
      setValue(next)
      if (progress < 1) frame = requestAnimationFrame(step)
    }
    frame = requestAnimationFrame(step)
    return () => cancelAnimationFrame(frame)
  }, [target, duration, restart])

  return value
}
