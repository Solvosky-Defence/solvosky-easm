import { describe, expect, it } from 'vitest'
import { cardDelay } from './MapCanvas'
import { alertShort, MAP, mapHeight, placeChildren, riskOf, shorten } from './layout'

const counts = (critical = 0, high = 0, medium = 0, low = 0) => ({
  critical,
  high,
  medium,
  low,
  total: critical + high + medium + low,
})

describe('attack surface map layout', () => {
  it('takes the highest severity with open alerts', () => {
    expect(riskOf(counts(0, 2, 5))).toBe('high')
    expect(riskOf(counts(1))).toBe('critical')
    expect(riskOf(counts())).toBe('none')
    expect(riskOf(undefined)).toBe('none')
  })

  it('stacks the cards around the hub and links each with a curve', () => {
    const height = mapHeight(4)
    const placed = placeChildren(4, height)
    expect(placed).toHaveLength(4)
    expect(placed[1]!.y - placed[0]!.y).toBe(MAP.rowGap)
    const middle = (placed[0]!.y + placed[3]!.y + MAP.cardHeight) / 2
    expect(middle).toBeCloseTo(height / 2, 5)
    expect(placed[0]!.path.startsWith(`M${MAP.hubX + 38},`)).toBe(true)
    expect(
      placed[0]!.path.endsWith(`${MAP.cardX},${(placed[0]!.y + MAP.cardHeight / 2).toFixed(1)}`),
    ).toBe(true)
  })

  it('never gets smaller than the minimum height', () => {
    expect(mapHeight(0)).toBe(MAP.minHeight)
    expect(mapHeight(20)).toBe(MAP.padY * 2 + 20 * MAP.rowGap)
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

describe('map entrance', () => {
  it('slides cards in one after another, capped for long lists', () => {
    expect(cardDelay(0)).toBe(300)
    expect(cardDelay(2)).toBe(370)
    expect(cardDelay(100)).toBe(900)
  })
})
