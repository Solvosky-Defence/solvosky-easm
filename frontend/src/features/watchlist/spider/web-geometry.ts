/** Geometry of the orb webs behind the SpiderMap (pure, unit-tested). */

export interface Point {
  x: number
  y: number
}

export interface WebSpec {
  cx: number
  cy: number
  radius: number
  spokes: number
  /** Turns of the capture spiral. */
  turns: number
  /** Turn of the first spoke, in degrees. */
  turn?: number
}

export const fmt = (n: number) => n.toFixed(1)

function at(cx: number, cy: number, radius: number, degrees: number): Point {
  const rad = (degrees * Math.PI) / 180
  return { x: cx + radius * Math.cos(rad), y: cy + radius * Math.sin(rad) }
}

/**
 * The thread a spider lays while spinning an orb web, from the centre: out to the rim and back along every spoke,
 * then the capture spiral from near the centre outwards, crossing each spoke on the way.
 */
export function spinPoints({ cx, cy, radius, spokes, turns, turn = 0 }: WebSpec): Point[] {
  const step = 360 / spokes
  const centre = { x: cx, y: cy }
  const points: Point[] = [centre]
  for (let i = 0; i < spokes; i++) {
    points.push(at(cx, cy, radius, turn + step * i), centre)
  }

  const inner = radius * 0.12
  const steps = spokes * turns
  for (let i = 0; i <= steps; i++) {
    points.push(at(cx, cy, inner + ((radius - inner) * i) / steps, turn + step * i))
  }
  return points
}

/** Straight lines through points, as path segments (" L…") without the starting move. */
export function lineSegments(points: Point[]): string {
  return points.map((p) => ` L${fmt(p.x)},${fmt(p.y)}`).join('')
}

/** The whole web as one path, drawn in the order the spider spins it. */
export function spinPath(spec: WebSpec): string {
  const [first, ...rest] = spinPoints(spec)
  return `M${fmt(first!.x)},${fmt(first!.y)}${lineSegments(rest)}`
}

/** Length of a line through points. */
export function polylineLength(points: Point[]): number {
  let total = 0
  for (let i = 1; i < points.length; i++) {
    total += Math.hypot(points[i]!.x - points[i - 1]!.x, points[i]!.y - points[i - 1]!.y)
  }
  return total
}

/** Points on the capture spiral where small lights twinkle (spread evenly, never the centre). */
export function twinklePoints(spec: WebSpec, count: number): Point[] {
  const spiral = spinPoints(spec).slice(1 + spec.spokes * 2 + spec.spokes)
  return pickEvenly(spiral, count)
}

/** How big the organisation's attack surface is: identifiers and the hosts found under them. */
export interface Surface {
  identifiers: number
  hosts: number
}

const clamp = (n: number, low: number, high: number) => Math.min(high, Math.max(low, n))

/**
 * The web around the organisation grows with its attack surface: two spokes per identifier (8 to 24), one more ring
 * for every 15 hosts found (3 to 9), and a wider reach for more hosts.
 */
export function surfaceWeb(hub: Point, height: number, surface: Surface): WebSpec {
  return {
    cx: hub.x,
    cy: hub.y,
    radius: Math.max(200, height * (0.42 + Math.min(0.25, surface.hosts / 400))),
    spokes: clamp(8 + surface.identifiers * 2, 8, 24),
    turns: clamp(3 + Math.ceil(surface.hosts / 15), 3, 9),
    turn: 8,
  }
}

/** The webs on a canvas: the organisation's (sized by its surface), one in the top-right, one along the bottom. */
export function canvasWebs(width: number, height: number, hub: Point, surface: Surface): WebSpec[] {
  return [
    surfaceWeb(hub, height, surface),
    {
      cx: width - 110,
      cy: 30,
      radius: Math.max(240, height * 0.6),
      spokes: 12,
      turns: 5,
      turn: 20,
    },
    {
      cx: width * 0.56,
      cy: height + 30,
      radius: Math.max(200, height * 0.45),
      spokes: 12,
      turns: 4,
      turn: -5,
    },
  ]
}

/** Up to <max> items spread evenly over a list (always the first; the last when there is room). */
export function pickEvenly<T>(items: T[], max: number): T[] {
  if (items.length <= max) return items
  const step = (items.length - 1) / (max - 1)
  return Array.from({ length: max }, (_, i) => items[Math.round(i * step)]!)
}
