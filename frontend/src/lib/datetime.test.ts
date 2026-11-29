import { describe, expect, it } from 'vitest'
import { formatIst, formatUtc } from './datetime'

describe('datetime', () => {
  it('formats UTC timestamps in IST', () => {
    const text = formatIst('2026-11-28T13:23:10Z')

    expect(text).toContain('2026')
    expect(text).toContain('IST')
    expect(text).toMatch(/6:53/)
  })

  it('formats UTC timestamps in UTC', () => {
    expect(formatUtc('2026-11-28T13:23:10Z')).toMatch(/13:23 UTC$/)
  })

  it('returns a dash for empty or invalid values', () => {
    expect(formatIst(null)).toBe('—')
    expect(formatIst('not-a-date')).toBe('—')
    expect(formatUtc(undefined)).toBe('—')
  })
})
