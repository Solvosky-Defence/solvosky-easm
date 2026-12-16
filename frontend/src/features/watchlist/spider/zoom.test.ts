import { describe, expect, it } from 'vitest'
import { keepCentre, nextZoom, ZOOM_STEPS } from './zoom'

describe('map zoom', () => {
  it('steps in and out and stops at the ends', () => {
    expect(nextZoom(1, 1)).toBe(1.25)
    expect(nextZoom(1, -1)).toBe(0.8)
    expect(nextZoom(ZOOM_STEPS.at(-1)!, 1)).toBe(ZOOM_STEPS.at(-1))
    expect(nextZoom(ZOOM_STEPS[0], -1)).toBe(ZOOM_STEPS[0])
  })

  it('keeps the same point in the middle of the view', () => {
    // 1000 wide view scrolled to 500: the middle is at 1000; at double zoom it is at 2000, so scroll to 1500
    expect(keepCentre(500, 1000, 1, 2)).toBe(1500)
    expect(keepCentre(0, 1000, 2, 1)).toBe(0) // never scrolls before the start
  })
})
