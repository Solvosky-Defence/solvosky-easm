import { describe, expect, it } from 'vitest'
import { alertShort, riskOf, shorten } from './layout'

const counts = (critical = 0, high = 0, medium = 0, low = 0) => ({
  critical,
  high,
  medium,
  low,
  total: critical + high + medium + low,
})

describe('risk helpers', () => {
  it('takes the highest severity with open alerts', () => {
    expect(riskOf(counts(0, 2, 5))).toBe('high')
    expect(riskOf(counts(1))).toBe('critical')
    expect(riskOf(counts())).toBe('none')
    expect(riskOf(undefined)).toBe('none')
  })

  it('writes short alert chips and shortens long names in the middle', () => {
    expect(alertShort(counts(2, 0, 1, 0))).toBe('2 C · 1 M')
    expect(alertShort(counts())).toBe('')
    const long = 'very-long-subdomain-name-for-testing.example-bank.co.in'
    const short = shorten(long, 20)
    expect(short).toHaveLength(20)
    expect(short.endsWith('.co.in')).toBe(true)
    expect(shorten('bank.in')).toBe('bank.in')
  })
})
