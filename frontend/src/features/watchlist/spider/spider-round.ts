/** The one spider's round behind the SpiderMap: spin, check the assets, spin again (pure, unit-tested). */
import type { PatrolTarget } from './patrol-targets'
import { fmt, lineSegments, polylineLength, spinPoints } from './web-geometry'
import type { Point, WebSpec } from './web-geometry'

export interface Patrol {
  /** Where the asset checks start: the hub or the opened node. */
  from: Point
  /** The identifiers or assets checked, riskiest first. */
  targets: PatrolTarget[]
}

/** When a web is being spun, as shares (0–1) of the whole round. */
export interface Window {
  start: number
  end: number
}

/** The spider's path, where it speeds up, slows down or stops (SMIL keyPoints/keyTimes), and its duration. */
export interface SpiderRound {
  d: string
  keyPoints: string
  keyTimes: string
  seconds: number
  /** One spinning window per web, in the order of the webs given. */
  spinning: Window[]
  /** When the spider stands at each asset checking it, in the order of the targets given. */
  checks: Window[]
}

/** How fast the spider moves, in map units per second. */
export interface Speeds {
  /** Walking between webs and along the map's links. */
  walk: number
  /** Laying silk while spinning a web. */
  spin: number
}

export const SPEEDS: Readonly<Speeds> = { walk: 90, spin: 320 }

const share = (n: number) => n.toFixed(4)

/** The same soft curve as the map's links, with sample points to measure it. */
function curve(a: Point, b: Point): { d: string; points: Point[] } {
  const mid = (a.x + b.x) / 2
  const c1 = { x: mid, y: a.y }
  const c2 = { x: mid, y: b.y }
  const points = Array.from({ length: 17 }, (_, i) => {
    const t = i / 16
    const u = 1 - t
    return {
      x: u * u * u * a.x + 3 * u * u * t * c1.x + 3 * u * t * t * c2.x + t * t * t * b.x,
      y: u * u * u * a.y + 3 * u * u * t * c1.y + 3 * u * t * t * c2.y + t * t * t * b.y,
    }
  })
  return {
    d: ` C${fmt(c1.x)},${fmt(c1.y)} ${fmt(c2.x)},${fmt(c2.y)} ${fmt(b.x)},${fmt(b.y)}`,
    points,
  }
}

/**
 * One full round: spin the first web (around the organisation), walk along the map's links to each asset on show
 * and stop there to check it, then walk over to spin each other web, and finally back to where it began.
 */
export function spiderRound(
  webs: WebSpec[],
  patrol?: Patrol,
  speeds: Readonly<Speeds> = SPEEDS,
): SpiderRound {
  const start = { x: webs[0]!.cx, y: webs[0]!.cy }
  let d = `M${fmt(start.x)},${fmt(start.y)}`
  let here = start
  let distance = 0
  let time = 0
  const stops = [{ distance: 0, time: 0 }]
  const spinTimes: Window[] = []
  const checkTimes: Window[] = []

  const move = (segment: string, length: number, speed: number, to: Point) => {
    if (length < 0.5) return
    d += segment
    distance += length
    time += length / speed
    stops.push({ distance, time })
    here = to
  }
  const walkTo = (to: Point) =>
    move(lineSegments([to]), polylineLength([here, to]), speeds.walk, to)

  webs.forEach((web, i) => {
    walkTo({ x: web.cx, y: web.cy })
    const thread = spinPoints(web)
    const began = time
    move(lineSegments(thread.slice(1)), polylineLength(thread), speeds.spin, thread.at(-1)!)
    spinTimes.push({ start: began, end: time })

    if (i === 0 && patrol && patrol.targets.length > 0) {
      walkTo(patrol.from)
      for (const target of patrol.targets) {
        const out = curve(patrol.from, target.at)
        move(out.d, polylineLength(out.points), speeds.walk, target.at)
        const arrived = time
        time += target.dwell
        stops.push({ distance, time })
        checkTimes.push({ start: arrived, end: time })
        const back = curve(target.at, patrol.from)
        move(back.d, polylineLength(back.points), speeds.walk, patrol.from)
      }
    }
  })
  walkTo(start)

  return {
    d,
    keyPoints: stops.map((s) => share(s.distance / distance)).join(';'),
    keyTimes: stops.map((s) => share(s.time / time)).join(';'),
    seconds: Math.round(time * 10) / 10,
    spinning: spinTimes.map((w) => ({ start: w.start / time, end: w.end / time })),
    checks: checkTimes.map((w) => ({ start: w.start / time, end: w.end / time })),
  }
}

/**
 * How a web's silk shows during the round (SMIL values/keyTimes for stroke-dashoffset with pathLength 1): whole
 * most of the time; when its spinning window starts it disappears and is laid again behind the spider.
 */
export function silkTiming({ start, end }: Window): { values: string; keyTimes: string } {
  if (start <= 0.0005) {
    return { values: '1;0;0', keyTimes: `0;${share(end)};1` }
  }
  return {
    values: '0;0;1;0;0',
    keyTimes: ['0', share(start), share(start + 0.0005), share(end), '1'].join(';'),
  }
}

/**
 * How the ring around a checked card shows during the round (SMIL opacity values/keyTimes): it lights up when the
 * spider arrives, stays while it checks, and fades soon after it leaves.
 */
export function pulseTiming({ start, end }: Window): { values: string; keyTimes: string } {
  const fade = Math.min(end + 0.02, 0.999)
  return {
    values: '0;0;1;0.75;0;0',
    keyTimes: [
      '0',
      share(start),
      share(Math.min(start + 0.003, end)),
      share(end),
      share(fade),
      '1',
    ].join(';'),
  }
}
