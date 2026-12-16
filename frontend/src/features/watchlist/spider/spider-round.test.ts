import { describe, expect, it } from 'vitest'
import { pulseTiming, silkTiming, spiderRound } from './spider-round'

const webs = [
  { cx: 0, cy: 0, radius: 20, spokes: 4, turns: 1 },
  { cx: 300, cy: 0, radius: 20, spokes: 4, turns: 1 },
]
const speeds = { walk: 100, spin: 100 }
const box = { x: 0, y: 0, width: 10, height: 10 }
const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }
const target = (x: number, y: number, dwell = 2) => ({
  label: `asset-${x}-${y}`,
  alerts: none,
  at: { x, y },
  box,
  color: 'red',
  dwell,
})

const numbers = (list: string) => list.split(';').map(Number)

describe('the spider round', () => {
  it('spins each web, walking between them and back to the start', () => {
    const round = spiderRound(webs, undefined, speeds)
    expect(round.d.startsWith('M0.0,0.0 L20.0,0.0 L0.0,0.0')).toBe(true) // spins the first web first
    expect(round.d.endsWith('L0.0,0.0')).toBe(true) // and ends where it began
    expect(round.spinning).toHaveLength(2)
    expect(round.spinning[0]!.start).toBe(0)
    expect(round.spinning[1]!.start).toBeGreaterThan(round.spinning[0]!.end) // walked over in between
    expect(round.spinning[1]!.end).toBeLessThan(1)
  })

  it('checks each asset between spinning the first and the second web, stopping at each', () => {
    const patrol = { from: { x: 0, y: 0 }, targets: [target(100, 0, 3), target(100, 50)] }
    const round = spiderRound(webs, patrol, speeds)
    expect(round.d).toContain('C50.0,0.0 50.0,0.0 100.0,0.0') // along a link to the first asset

    const points = numbers(round.keyPoints)
    const times = numbers(round.keyTimes)
    expect(points[0]).toBe(0)
    expect(points.at(-1)).toBe(1)
    expect(times.at(-1)).toBe(1)
    expect(times.every((t, i) => i === 0 || t > times[i - 1]!)).toBe(true)
    // a stop: the spider stays at the same point while time goes on
    expect(points.some((p, i) => i > 0 && p === points[i - 1])).toBe(true)
    expect(round.seconds).toBeGreaterThan(5)

    // one check window per asset, between spinning the first and the second web, the first one longer
    expect(round.checks).toHaveLength(2)
    expect(round.checks[0]!.start).toBeGreaterThan(round.spinning[0]!.end)
    expect(round.checks[1]!.end).toBeLessThan(round.spinning[1]!.start)
    const length = (w: { start: number; end: number }) => w.end - w.start
    expect(length(round.checks[0]!)).toBeCloseTo((length(round.checks[1]!) * 3) / 2)
  })

  it('lights the ring when the spider arrives and fades it after it leaves', () => {
    expect(pulseTiming({ start: 0.4, end: 0.45 })).toEqual({
      values: '0;0;1;0.75;0;0',
      keyTimes: '0;0.4000;0.4030;0.4500;0.4700;1',
    })
  })

  it('shows the silk whole and lays it again during its spinning window', () => {
    expect(silkTiming({ start: 0, end: 0.3 })).toEqual({ values: '1;0;0', keyTimes: '0;0.3000;1' })
    expect(silkTiming({ start: 0.5, end: 0.7 })).toEqual({
      values: '0;0;1;0;0',
      keyTimes: '0;0.5000;0.5005;0.7000;1',
    })
  })
})
