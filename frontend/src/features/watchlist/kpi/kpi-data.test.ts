import { describe, expect, it } from 'vitest'
import { sparkPoints } from './Sparkline'
import { deltaText } from './kpi-data'

describe('gauge card helpers', () => {
  it('describes the change over the range', () => {
    expect(deltaText([8, 10], 30)).toEqual({ text: '+2 in 30 days', direction: 'up' })
    expect(deltaText([12, 10], 7)).toEqual({ text: '−2 in 7 days', direction: 'down' })
    expect(deltaText([5, 5], 90)).toEqual({ text: 'No change in 90 days', direction: 'flat' })
    expect(deltaText([], 30).direction).toBe('flat')
  })

  it('scales sparkline points into the box', () => {
    const points = sparkPoints([0, 5, 10])
    expect(points[0]!.y).toBeGreaterThan(points[2]!.y) // higher values sit higher
    expect(sparkPoints([4, 4]).every((p) => p.y === 20)).toBe(true) // flat line in the middle
    expect(sparkPoints([])).toEqual([])
  })
})
