import { describe, expect, it } from 'vitest'
import { dayOf, istEnd, istStart, rangeParams } from './date-range'

describe('CPanel history date range', () => {
  it('sends whole India days to the API', () => {
    expect(istStart('2026-06-01')).toBe('2026-06-01T00:00:00+05:30')
    expect(istEnd('2026-06-30')).toBe('2026-06-30T23:59:59.999+05:30')
    expect(rangeParams({ from: '2026-06-01', to: '2026-06-30' })).toEqual({
      from: '2026-06-01T00:00:00+05:30',
      to: '2026-06-30T23:59:59.999+05:30',
    })
  })

  it('ignores empty or invalid values and swaps a reversed range', () => {
    expect(istStart('')).toBeUndefined()
    expect(istEnd('30/06/2026')).toBeUndefined()
    expect(rangeParams({})).toEqual({ from: undefined, to: undefined })
    expect(rangeParams({ from: '2026-07-01', to: '2026-06-01' })).toEqual({
      from: '2026-06-01T00:00:00+05:30',
      to: '2026-07-01T23:59:59.999+05:30',
    })
  })

  it('reads the day back for the date inputs', () => {
    expect(dayOf('2026-06-01T00:00:00+05:30')).toBe('2026-06-01')
    expect(dayOf(undefined)).toBeUndefined()
    expect(dayOf('garbage')).toBeUndefined()
  })
})
