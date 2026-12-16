/** Geometry of the AssetScope speedometer gauge (pure, unit-tested). Positions run 0 (left) … 1 (right). */
export const GAUGE = { width: 160, height: 124, cx: 80, cy: 82, radius: 62, stroke: 11 } as const

/** Point on the upper half circle at a position 0 … 1. */
export function gaugePoint(radius: number, position: number): [number, number] {
  const angle = Math.PI * (1 - Math.min(1, Math.max(0, position)))
  return [GAUGE.cx + Math.cos(angle) * radius, GAUGE.cy - Math.sin(angle) * radius]
}

/** The whole half circle as one path (the progress arc uses pathLength 100 on it). */
export function gaugeArc(radius: number = GAUGE.radius): string {
  const [x1, y1] = gaugePoint(radius, 0)
  const [x2, y2] = gaugePoint(radius, 1)
  return `M${x1.toFixed(2)} ${y1.toFixed(2)} A${radius} ${radius} 0 0 1 ${x2.toFixed(2)} ${y2.toFixed(2)}`
}

/** Needle rotation for an SVG needle drawn pointing right: −180° at 0 %, 0° at 100 %. */
export function needleAngle(percent: number): number {
  return -180 + (Math.min(100, Math.max(0, percent)) / 100) * 180
}

export interface Tick {
  x1: number
  y1: number
  x2: number
  y2: number
  major: boolean
  /** The value has reached this tick (it lights up). */
  lit: boolean
}

/** 21 ticks (every 5 %), long ones every 25 %, lit up to the value. */
export function gaugeTicks(percent: number): Tick[] {
  const inner = GAUGE.radius + GAUGE.stroke / 2 + 3
  return Array.from({ length: 21 }, (_, i) => {
    const at = i / 20
    const major = i % 5 === 0
    const [x1, y1] = gaugePoint(inner, at)
    const [x2, y2] = gaugePoint(inner + (major ? 8 : 5), at)
    return { x1, y1, x2, y2, major, lit: percent > 0 && at * 100 <= percent + 0.001 }
  })
}
