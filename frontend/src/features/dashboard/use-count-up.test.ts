import { describe, expect, it } from 'vitest'
import { countAt, easeOut } from './use-count-up'

describe('count-up animation', () => {
  it('eases out from the start to the end', () => {
    expect(easeOut(0)).toBe(0)
    expect(easeOut(1)).toBe(1)
    expect(easeOut(0.5)).toBeGreaterThan(0.5) // fast at first
    expect(easeOut(2)).toBe(1) // never overshoots
  })

  it('shows whole numbers between the old and the new value', () => {
    expect(countAt(0, 64, 0)).toBe(0)
    expect(countAt(0, 64, 1)).toBe(64)
    expect(Number.isInteger(countAt(0, 64, 0.37))).toBe(true)
    expect(countAt(80, 60, 1)).toBe(60) // counts down too
  })
})
