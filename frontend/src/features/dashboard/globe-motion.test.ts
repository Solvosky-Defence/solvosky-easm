import { describe, expect, it } from 'vitest'
import { flightAt, flightZoom, zoomAt, ZOOM_MS } from './globe-motion'

describe('globe flights', () => {
  it('zooms out to the whole globe half way, then in to the next city', () => {
    expect(flightZoom(2.2, 2.2, 0)).toBe(2.2)
    expect(flightZoom(2.2, 2.2, 0.5)).toBe(1)
    expect(flightZoom(2.2, 2.2, 1)).toBeCloseTo(2.2)
    expect(flightZoom(1, 2.2, 0.25)).toBe(1) // not zoomed in yet: stays out while turning
  })

  it('turns and zooms together and says when it has arrived', () => {
    const flight = {
      from: { rotation: [0, 0] as [number, number], zoom: 1 },
      to: { rotation: [-72, -19] as [number, number], zoom: 2.2 },
      start: 1000,
      duration: 1400,
    }
    const start = flightAt(flight, 1000).view
    expect(start.rotation[0]).toBeCloseTo(0)
    expect(start.zoom).toBe(1)
    const end = flightAt(flight, 2400)
    expect(end.done).toBe(true)
    expect(end.view.rotation[0]).toBeCloseTo(-72)
    expect(end.view.zoom).toBeCloseTo(2.2)
    expect(flightAt(flight, 1700).done).toBe(false)
  })

  it('zooms out smoothly when a place is closed', () => {
    expect(zoomAt(2.2, 1, 0, 0).zoom).toBeCloseTo(2.2)
    expect(zoomAt(2.2, 1, 0, 0).done).toBe(false)
    const end = zoomAt(2.2, 1, 0, ZOOM_MS)
    expect(end.zoom).toBeCloseTo(1)
    expect(end.done).toBe(true)
  })
})
