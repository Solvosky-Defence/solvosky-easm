import { describe, expect, it } from 'vitest'
import type { ModuleDefinition } from '../catalog/api'
import { orbitAt, orbitingModules, PLANET_COLOURS } from './module-orbit'

const mod = (code: string, displayOrder: number, extra: Partial<ModuleDefinition> = {}) =>
  ({
    code,
    name: code,
    iconKey: code,
    routeKey: code,
    status: 'Active',
    displayOrder,
    subModules: [],
    ...extra,
  }) as ModuleDefinition

describe('modules around the globe', () => {
  it('follows the menu order, leaves hidden modules out, inner ones closer and faster', () => {
    const list = orbitingModules([
      mod('mailshield', 3),
      mod('brandguard', 1),
      mod('secret', 2, { status: 'Hidden' }),
      mod('assetscope', 2),
      mod('vulnintel', 6),
    ])
    expect(list.map((m) => m.code)).toEqual(['brandguard', 'assetscope', 'mailshield', 'vulnintel'])
    for (let i = 1; i < list.length; i++) {
      expect(list[i]!.orbit).toBeGreaterThan(list[i - 1]!.orbit)
      expect(list[i]!.period).toBeGreaterThan(list[i - 1]!.period)
    }
  })

  it('colours each planet in the hue of its menu icon, some with a ring', () => {
    const list = orbitingModules([
      mod('brandguard', 1),
      mod('new-thing', 2),
      mod('mailshield', 3),
      mod('reputrac', 4),
    ])
    expect(list[0]!.color).toBe(PLANET_COLOURS.violet[1])
    expect(list[1]!.color).toBe(PLANET_COLOURS.primary[1])
    expect(list.map((m) => m.ring)).toEqual([false, false, false, true])
    expect(new Set(list.map((m) => m.size)).size).toBeGreaterThan(1)
  })

  it('handles an empty list and a single module', () => {
    expect(orbitingModules([])).toEqual([])
    expect(orbitingModules([mod('assetscope', 1)])[0]!.orbit).toBeCloseTo(1.35)
  })

  it('moves along a flat ellipse and passes behind the globe on the far half', () => {
    const body = { orbit: 1.5, period: 40, phase: 0 }
    const start = orbitAt(body, 0, 100, 100, 50)
    expect(start.x).toBeCloseTo(175)
    expect(start.y).toBeCloseTo(100)
    expect(orbitAt(body, 10, 100, 100, 50).front).toBe(true)
    expect(orbitAt(body, 30, 100, 100, 50).front).toBe(false)
    expect(orbitAt(body, 40, 100, 100, 50).x).toBeCloseTo(start.x)
  })
})
