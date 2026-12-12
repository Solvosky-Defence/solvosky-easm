import { describe, expect, it } from 'vitest'
import type { TrendPoint } from './overview-api'
import {
  dayAt,
  labelledDays,
  niceMax,
  openTotal,
  seriesPaths,
  seriousTotal,
  smoothPath,
} from './trend-chart'
import type { ChartBox } from './trend-chart'

const box: ChartBox = { width: 100, height: 50, left: 0, right: 0, top: 0, bottom: 0 }
const day = (critical: number, high: number, low: number): TrendPoint => ({
  day: '2026-12-12',
  opened: 0,
  resolved: 0,
  open: { critical, high, medium: 0, low, total: critical + high + low },
})

describe('open findings chart', () => {
  it('rounds the value axis up to a round number', () => {
    expect(niceMax(0)).toBe(4)
    expect(niceMax(592)).toBe(1000)
    expect(niceMax(126)).toBe(200)
    expect(niceMax(230)).toBe(250)
  })

  it('counts all open and the serious open findings of a day', () => {
    expect(openTotal(day(1, 2, 4))).toBe(7)
    expect(seriousTotal(day(1, 2, 4))).toBe(3)
  })

  it('draws a smooth line that stays flat where the counts do not change', () => {
    expect(smoothPath([])).toBe('')
    expect(smoothPath([[0, 10]])).toBe('M0.0,10.0')
    const flat = smoothPath([
      [0, 10],
      [50, 10],
      [100, 10],
    ])
    expect(flat).toBe('M0.0,10.0 C16.7,10.0 33.3,10.0 50.0,10.0 C66.7,10.0 83.3,10.0 100.0,10.0')
  })

  it('closes the area under the line on the base line', () => {
    const { line, area } = seriesPaths([0, 20], box, 20)
    expect(line.startsWith('M0.0,50.0')).toBe(true)
    expect(area.endsWith('L100.0,50.0 L0.0,50.0 Z')).toBe(true)
  })

  it('finds the day under the pointer and labels about one day a week', () => {
    expect(dayAt(0, box, 30)).toBe(0)
    expect(dayAt(100, box, 30)).toBe(29)
    expect(dayAt(-20, box, 30)).toBe(0)
    expect(labelledDays(30)).toEqual([0, 5, 10, 15, 20, 25, 29])
    expect(labelledDays(0)).toEqual([])
  })
})
