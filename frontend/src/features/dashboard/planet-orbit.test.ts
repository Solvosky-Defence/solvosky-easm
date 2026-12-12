import { describe, expect, it } from 'vitest'
import { PLANETS, planetAt } from './planet-orbit'

describe('planets around the globe', () => {
  it('has the seven other planets, inner ones faster', () => {
    expect(PLANETS.map((p) => p.name)).toEqual([
      'Mercury',
      'Venus',
      'Mars',
      'Jupiter',
      'Saturn',
      'Uranus',
      'Neptune',
    ])
    for (let i = 1; i < PLANETS.length; i++) {
      expect(PLANETS[i]!.period).toBeGreaterThan(PLANETS[i - 1]!.period)
      expect(PLANETS[i]!.orbit).toBeGreaterThan(PLANETS[i - 1]!.orbit)
    }
  })

  it('moves along a flat ellipse and passes behind the globe on the far half', () => {
    const planet = { ...PLANETS[0]!, phase: 0, period: 40 }
    const start = planetAt(planet, 0, 100, 100, 50)
    expect(start.x).toBeCloseTo(100 + 50 * planet.orbit)
    expect(start.y).toBeCloseTo(100)

    expect(planetAt(planet, 10, 100, 100, 50).front).toBe(true) // a quarter turn: near side, below the centre
    expect(planetAt(planet, 30, 100, 100, 50).front).toBe(false) // three quarters: far side
    expect(planetAt(planet, 40, 100, 100, 50).x).toBeCloseTo(start.x) // one full circle
  })
})
