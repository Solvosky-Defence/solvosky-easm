/** One coloured band of the rating meter (grade bands, worst on the left). */
export interface MeterBand {
  from: number
  to: number
  label: string
  color: string
}

export const BANDS: MeterBand[] = [
  { from: 0, to: 60, label: 'Poor', color: 'var(--sev-critical)' },
  { from: 60, to: 70, label: 'Weak', color: 'var(--sev-high)' },
  { from: 70, to: 80, label: 'Fair', color: 'var(--sev-medium)' },
  { from: 80, to: 90, label: 'Good', color: 'var(--emerald)' },
  { from: 90, to: 100, label: 'Excellent', color: 'var(--sev-low)' },
]

/**
 * Position of a score along the meter (0 = left end, 1 = right end). Every band gets the same width, so the
 * narrow upper bands (60–100) stay readable; inside a band the position is proportional.
 */
export function meterPosition(score: number): number {
  const value = Math.min(100, Math.max(0, score))
  const index = BANDS.findIndex((b) => value < b.to)
  const band = BANDS[index === -1 ? BANDS.length - 1 : index]!
  const at = index === -1 ? BANDS.length - 1 : index
  return (at + (value - band.from) / (band.to - band.from)) / BANDS.length
}

/** Needle rotation in degrees for an SVG needle drawn pointing right: −180 = score 0 (left), 0 = score 100 (right). */
export function needleRotation(score: number): number {
  return -180 + meterPosition(score) * 180
}

/** Point on the half circle at a position (0 left … 1 right). */
export function pointAt(
  cx: number,
  cy: number,
  radius: number,
  position: number,
): [number, number] {
  const angle = Math.PI * (1 - position)
  return [cx + Math.cos(angle) * radius, cy - Math.sin(angle) * radius]
}

/** SVG arc of one band, with a small gap on both sides. */
export function bandArc(
  cx: number,
  cy: number,
  radius: number,
  index: number,
  gap = 0.012,
): string {
  const start = index / BANDS.length + gap
  const end = (index + 1) / BANDS.length - gap
  const [x1, y1] = pointAt(cx, cy, radius, start)
  const [x2, y2] = pointAt(cx, cy, radius, end)
  return `M${x1.toFixed(2)} ${y1.toFixed(2)} A${radius} ${radius} 0 0 1 ${x2.toFixed(2)} ${y2.toFixed(2)}`
}

/** The band a score falls in. */
export function bandOf(score: number): MeterBand {
  return BANDS.find((b) => score < b.to) ?? BANDS[BANDS.length - 1]!
}
