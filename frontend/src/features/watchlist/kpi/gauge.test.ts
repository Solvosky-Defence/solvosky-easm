import { describe, expect, it } from 'vitest'
import { GAUGE, gaugeArc, gaugePoint, gaugeTicks, needleAngle } from './gauge'

describe('AssetScope gauge geometry', () => {
  it('maps 0 % to the left end and 100 % to the right end of the half circle', () => {
    const [lx, ly] = gaugePoint(GAUGE.radius, 0)
    const [rx, ry] = gaugePoint(GAUGE.radius, 1)
    const [tx, ty] = gaugePoint(GAUGE.radius, 0.5)
    expect(lx).toBeCloseTo(GAUGE.cx - GAUGE.radius)
    expect(rx).toBeCloseTo(GAUGE.cx + GAUGE.radius)
    expect(ly).toBeCloseTo(GAUGE.cy)
    expect(ry).toBeCloseTo(GAUGE.cy)
    expect(tx).toBeCloseTo(GAUGE.cx)
    expect(ty).toBeCloseTo(GAUGE.cy - GAUGE.radius)
  })

  it('turns the needle from −180° to 0° and clamps out-of-range values', () => {
    expect(needleAngle(0)).toBe(-180)
    expect(needleAngle(50)).toBe(-90)
    expect(needleAngle(100)).toBe(0)
    expect(needleAngle(150)).toBe(0)
    expect(needleAngle(-5)).toBe(-180)
  })

  it('lights the ticks up to the value, with a long tick every 25 %', () => {
    const ticks = gaugeTicks(50)
    expect(ticks).toHaveLength(21)
    expect(ticks.filter((t) => t.major)).toHaveLength(5)
    expect(ticks.filter((t) => t.lit)).toHaveLength(11) // 0, 5 … 50
    expect(gaugeTicks(0).some((t) => t.lit)).toBe(false)
  })

  it('draws the arc as one upper half circle', () => {
    expect(gaugeArc()).toMatch(/^M18\.00 82\.00 A62 62 0 0 1 142\.00 82\.00$/)
  })
})
