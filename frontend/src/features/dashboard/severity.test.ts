import { describe, expect, it } from 'vitest'
import { gradeColor, shares, timeAgo } from './severity'

describe('dashboard severity helpers', () => {
  it('works out each severity share, and zero when nothing is open', () => {
    expect(shares({ critical: 1, high: 1, medium: 2, low: 0, total: 4 })).toEqual({
      critical: 25,
      high: 25,
      medium: 50,
      low: 0,
    })
    expect(shares({ critical: 0, high: 0, medium: 0, low: 0, total: 0 }).critical).toBe(0)
  })

  it('colours a grade by how good it is', () => {
    expect(gradeColor('A')).toBe('var(--emerald)')
    expect(gradeColor('C')).toBe('var(--sev-medium)')
    expect(gradeColor('F')).toBe('var(--sev-critical)')
  })

  it('says how long ago something happened', () => {
    const now = new Date('2026-12-12T06:00:00Z')
    expect(timeAgo('2026-12-12T05:59:40Z', now)).toBe('just now')
    expect(timeAgo('2026-12-12T05:45:00Z', now)).toBe('15 min ago')
    expect(timeAgo('2026-12-12T03:00:00Z', now)).toBe('3 h ago')
    expect(timeAgo('2026-12-11T06:00:00Z', now)).toBe('1 day ago')
    expect(timeAgo(null, now)).toBe('never')
  })
})
