import { afterEach, describe, expect, it } from 'vitest'
import { formatLocal, formatUtc, setDisplayTimeZone, timeZoneLabel } from './datetime'

describe('datetime', () => {
  afterEach(() => setDisplayTimeZone(null))

  it('shows times in the zone chosen in Platform settings', () => {
    setDisplayTimeZone('Asia/Dubai')

    expect(formatLocal('2026-11-28T13:23:10Z')).toMatch(/5:23.*GMT\+4$/)
    expect(timeZoneLabel()).toBe('GMT+4')
  })

  it('keeps IST when the zone is unknown', () => {
    setDisplayTimeZone('Mars/Olympus')

    expect(formatLocal('2026-11-28T13:23:10Z')).toMatch(/6:53.*IST$/)
  })

  it('formats UTC timestamps in IST', () => {
    const text = formatLocal('2026-11-28T13:23:10Z')

    expect(text).toContain('2026')
    expect(text).toContain('IST')
    expect(text).toMatch(/6:53/)
  })

  it('formats UTC timestamps in UTC', () => {
    expect(formatUtc('2026-11-28T13:23:10Z')).toMatch(/13:23 UTC$/)
  })

  it('returns a dash for empty or invalid values', () => {
    expect(formatLocal(null)).toBe('—')
    expect(formatLocal('not-a-date')).toBe('—')
    expect(formatUtc(undefined)).toBe('—')
  })
})
