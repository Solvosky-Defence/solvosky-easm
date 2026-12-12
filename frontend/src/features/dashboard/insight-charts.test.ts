import { describe, expect, it } from 'vitest'
import type { SurfaceChange } from './insights-api'
import {
  axisTicks,
  barSegments,
  chartMax,
  daysFromChanges,
  percentOf,
  runwayWidth,
} from './insight-charts'

const change = (at: string, severity: SurfaceChange['severity'], fixed = false): SurfaceChange => ({
  findingId: at,
  reference: 'R',
  title: 't',
  severity,
  fixed,
  at,
  moduleCode: 'm',
  subModuleCode: 's',
  subModuleName: 'S',
  asset: 'a',
})

describe('insight charts', () => {
  it('sizes a renewal bar by the days left', () => {
    expect(runwayWidth(15, 60)).toBe(25)
    expect(runwayWidth(90, 60)).toBe(100)
    expect(runwayWidth(-3, 60)).toBe(0)
    expect(runwayWidth(5, 0)).toBe(0)
  })

  it('scales each host bar and leaves out empty severities', () => {
    const segments = barSegments({ critical: 2, high: 0, medium: 3, low: 5, total: 10 }, 20)
    expect(segments).toEqual([
      { key: 'critical', width: 10 },
      { key: 'medium', width: 15 },
      { key: 'low', width: 25 },
    ])
    expect(barSegments({ critical: 0, high: 0, medium: 0, low: 0, total: 0 }, 0)).toEqual([])
  })

  it('spaces five axis values from 0 to the top', () => {
    expect(axisTicks(200)).toEqual([0, 50, 100, 150, 200])
    expect(axisTicks(4)).toEqual([0, 1, 2, 3, 4])
  })

  it('picks a round axis top just above the biggest value', () => {
    expect(chartMax(131)).toBe(160)
    expect(chartMax(592)).toBe(600)
    expect(chartMax(47)).toBe(60)
    expect(chartMax(3)).toBe(4)
    expect(chartMax(100)).toBe(100)
  })

  it('gives whole percents and 0 for an empty total', () => {
    expect(percentOf(1, 3)).toBe(33)
    expect(percentOf(5, 0)).toBe(0)
  })

  it('builds the last 7 India-time days from the latest changes', () => {
    const now = new Date('2026-12-12T10:00:00Z')
    const days = daysFromChanges(
      [
        change('2026-12-12T09:00:00Z', 'High'),
        change('2026-12-11T20:00:00Z', 'Critical'), // 01:30 on 12 Dec in India
        change('2026-12-10T08:00:00Z', 'Low', true),
        change('2026-11-01T08:00:00Z', 'Low'), // older than a week
      ],
      now,
    )
    expect(days.map((d) => d.day)).toEqual([
      '2026-12-06',
      '2026-12-07',
      '2026-12-08',
      '2026-12-09',
      '2026-12-10',
      '2026-12-11',
      '2026-12-12',
    ])
    expect(days[6]!.found).toEqual({ critical: 1, high: 1, medium: 0, low: 0, total: 2 })
    expect(days[4]!.fixed).toBe(1)
    expect(days.reduce((s, d) => s + d.found.total, 0)).toBe(2)
  })
})
