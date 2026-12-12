import { describe, expect, it } from 'vitest'
import { BANDS, bandOf, meterPosition, needleRotation } from './meter'

describe('rating meter', () => {
  it('gives every grade band the same width', () => {
    expect(meterPosition(0)).toBe(0)
    expect(meterPosition(30)).toBeCloseTo(0.1)
    expect(meterPosition(60)).toBeCloseTo(0.2)
    expect(meterPosition(85)).toBeCloseTo(0.7)
    expect(meterPosition(100)).toBe(1)
    expect(meterPosition(140)).toBe(1) // never past the end
  })

  it('turns the needle from the left (0) to the right (100)', () => {
    expect(needleRotation(0)).toBe(-180)
    expect(needleRotation(100)).toBe(0)
  })

  it('names the band of a score like the grade', () => {
    expect(bandOf(20).label).toBe('Poor')
    expect(bandOf(64).label).toBe('Weak')
    expect(bandOf(95).label).toBe('Excellent')
    expect(BANDS).toHaveLength(5)
  })
})
