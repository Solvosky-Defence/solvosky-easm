import { describe, expect, it } from 'vitest'
import {
  addDays,
  inRange,
  MAX_RANGE_DAYS,
  monthGrid,
  pickDay,
  presets,
  rangeLabel,
  spanDays,
  toDay,
} from './date-range'

describe('activity date ranges', () => {
  it('works with local calendar days', () => {
    expect(toDay(new Date(2026, 11, 7))).toBe('2026-12-07')
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01')
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28')
    expect(spanDays('2026-12-01', '2026-12-17')).toBe(17)
  })

  it('offers quick ranges ending today', () => {
    const quick = Object.fromEntries(presets('2026-12-17').map((p) => [p.key, p.range]))
    expect(quick.today).toEqual({ from: '2026-12-17', to: '2026-12-17' })
    expect(quick.yesterday).toEqual({ from: '2026-12-16', to: '2026-12-16' })
    expect(quick['7']).toEqual({ from: '2026-12-11', to: '2026-12-17' })
    expect(quick.month).toEqual({ from: '2026-12-01', to: '2026-12-17' })
  })

  it('labels ranges in short readable words', () => {
    expect(rangeLabel({ from: '', to: '' })).toBe('Any date')
    expect(rangeLabel({ from: '2026-12-17', to: '2026-12-17' })).toBe('17 Dec 2026')
    expect(rangeLabel({ from: '2026-12-01', to: '2026-12-17' })).toBe('1 – 17 Dec 2026')
    expect(rangeLabel({ from: '2026-11-28', to: '2026-12-17' })).toBe('28 Nov – 17 Dec 2026')
    expect(rangeLabel({ from: '2025-12-28', to: '2026-01-03' })).toBe('28 Dec 2025 – 3 Jan 2026')
    expect(rangeLabel({ from: '2026-12-01', to: '' })).toBe('From 1 Dec 2026')
  })

  it('picks a first and a last day in either order, at most 366 days', () => {
    const first = pickDay({ from: '', to: '' }, '2026-12-10')
    expect(first).toEqual({ from: '2026-12-10', to: '' })
    expect(pickDay(first, '2026-12-03')).toEqual({ from: '2026-12-03', to: '2026-12-10' })
    expect(pickDay({ from: '2026-12-03', to: '2026-12-10' }, '2026-12-12')).toEqual({
      from: '2026-12-12',
      to: '',
    })
    const long = pickDay({ from: '2024-01-01', to: '' }, '2026-12-01')
    expect(spanDays(long.from, long.to)).toBe(MAX_RANGE_DAYS)
    expect(inRange('2026-12-05', { from: '2026-12-03', to: '2026-12-10' })).toBe(true)
    expect(inRange('2026-12-05', { from: '2026-12-03', to: '' })).toBe(false)
  })

  it('lays a month out in six Monday-first weeks', () => {
    const days = monthGrid(2026, 11) // December 2026 starts on a Tuesday
    expect(days).toHaveLength(42)
    expect(days[0]).toBe('2026-11-30')
    expect(days[1]).toBe('2026-12-01')
  })
})
