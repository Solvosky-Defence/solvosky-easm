import { describe, expect, it } from 'vitest'
import { MAX_TILT, between, dragTo, isFacing, rotationTo, spin, starField, wrap } from './globe'

describe('threat globe', () => {
  it('keeps turn angles between −180 and 180', () => {
    expect(wrap(190)).toBe(-170)
    expect(wrap(-190)).toBe(170)
    expect(wrap(540)).toBe(180)
  })

  it('turns a place to the centre, never tilting past the limit', () => {
    expect(rotationTo(72.88, 19.07)).toEqual([-72.88, -19.07]) // Mumbai
    expect(rotationTo(0, 89)[1]).toBe(-MAX_TILT)
  })

  it('shows only places on the side facing the viewer', () => {
    const overIndia = rotationTo(78, 20)
    expect(isFacing(overIndia, 72.88, 19.07)).toBe(true) // Mumbai
    expect(isFacing(overIndia, -94.58, 39.1)).toBe(false) // Kansas City is behind
  })

  it('follows a drag, more slowly when zoomed in', () => {
    expect(dragTo([0, 0], 100, 0, 1)[0]).toBeCloseTo(28)
    expect(dragTo([0, 0], 100, 0, 2)[0]).toBeCloseTo(14)
    expect(dragTo([0, 0], 0, -1000, 1)[1]).toBe(MAX_TILT)
  })

  it('turns by itself and moves to a place the short way round', () => {
    expect(spin([0, -10], 2)).toEqual([12, -10])
    expect(between([170, 0], [-170, 0], 1)[0]).toBeCloseTo(-170)
    expect(between([170, 0], [-170, 0], 0.5)[0]).toBeCloseTo(180) // through 180, not back through 0
  })

  it('draws the same stars every time, inside the frame', () => {
    const stars = starField(50, 960, 480)
    expect(stars).toHaveLength(50)
    expect(starField(50, 960, 480)).toEqual(stars)
    expect(stars.every((s) => s.x >= 0 && s.x <= 960 && s.y >= 0 && s.y <= 480)).toBe(true)
  })
})
