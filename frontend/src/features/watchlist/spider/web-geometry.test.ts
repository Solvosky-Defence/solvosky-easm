import { describe, expect, it } from 'vitest'
import {
  canvasWebs,
  pickEvenly,
  polylineLength,
  spinPath,
  surfaceWeb,
  twinklePoints,
} from './web-geometry'

const web = { cx: 100, cy: 100, radius: 50, spokes: 4, turns: 2 }

describe('spider web geometry', () => {
  it('spins out and back along every spoke, then the spiral outwards', () => {
    const d = spinPath(web)
    expect(d.startsWith('M100.0,100.0 L150.0,100.0 L100.0,100.0')).toBe(true) // first spoke out and back
    expect(d.match(/L/g)).toHaveLength(4 * 2 + 4 * 2 + 1) // spokes there and back, then the spiral points
    expect(d.endsWith('L150.0,100.0')).toBe(true) // the spiral ends on the rim
  })

  it('twinkles on the spiral, away from the centre', () => {
    const lights = twinklePoints(web, 3)
    expect(lights).toHaveLength(3)
    expect(lights.every((p) => Math.hypot(p.x - 100, p.y - 100) > 10)).toBe(true)
  })

  it('places a web around the hub and two more on the canvas', () => {
    const webs = canvasWebs(1400, 500, { x: 84, y: 250 }, { identifiers: 3, hosts: 20 })
    expect(webs).toHaveLength(3)
    expect([webs[0]!.cx, webs[0]!.cy]).toEqual([84, 250])
    expect(webs[1]!.cx).toBe(1290)
  })

  it('grows the organisation web with its attack surface, within limits', () => {
    const hub = { x: 0, y: 0 }
    const small = surfaceWeb(hub, 500, { identifiers: 1, hosts: 0 })
    const big = surfaceWeb(hub, 500, { identifiers: 7, hosts: 60 })
    expect([small.spokes, small.turns]).toEqual([10, 3])
    expect([big.spokes, big.turns]).toEqual([22, 7])
    expect(big.radius).toBeGreaterThan(small.radius)
    const huge = surfaceWeb(hub, 500, { identifiers: 400, hosts: 9000 })
    expect([huge.spokes, huge.turns]).toEqual([24, 9])
  })

  it('measures lines and picks a few items spread over a list', () => {
    expect(
      polylineLength([
        { x: 0, y: 0 },
        { x: 3, y: 4 },
        { x: 3, y: 10 },
      ]),
    ).toBe(11)
    expect(pickEvenly([1, 2, 3], 5)).toEqual([1, 2, 3])
    expect(pickEvenly([1, 2, 3, 4, 5, 6, 7, 8, 9], 3)).toEqual([1, 5, 9])
  })
})
