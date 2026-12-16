/** Zoom steps of the SpiderMap viewport (pure, unit-tested). */

export const ZOOM_STEPS = [0.6, 0.8, 1, 1.25, 1.5, 2, 2.5] as const

/** The next step in or out from the current zoom (stays at the ends). */
export function nextZoom(current: number, direction: 1 | -1): number {
  if (direction > 0) return ZOOM_STEPS.find((z) => z > current + 0.001) ?? ZOOM_STEPS.at(-1)!
  return [...ZOOM_STEPS].reverse().find((z) => z < current - 0.001) ?? ZOOM_STEPS[0]
}

/**
 * Scroll position that keeps the same point in the middle of the view after zooming from <from> to <to>.
 * <scroll> and <view> are the scroll offset and visible size along one axis.
 */
export function keepCentre(scroll: number, view: number, from: number, to: number): number {
  const centre = (scroll + view / 2) / from
  return Math.max(0, centre * to - view / 2)
}
