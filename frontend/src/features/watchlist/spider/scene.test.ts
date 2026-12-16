import { describe, expect, it } from 'vitest'
import type { SpiderNode } from './api'
import { buildColumns, SPIDER } from './layout'
import { buildScene } from './scene'

const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }
const node = (key: string, extra: Partial<SpiderNode> = {}): SpiderNode => ({
  key,
  kind: 'subdomain',
  label: key,
  detail: null,
  alerts: none,
  childrenTotal: 0,
  children: [],
  ...extra,
})

const hosts = [node('a'), node('b', { alerts: { ...none, critical: 1, total: 1 } })]
const branch = node('id-1', { kind: 'identifier', children: hosts, childrenTotal: 2 })
const identifiers = [
  node('id-1', { kind: 'identifier', childrenTotal: 2 }),
  node('id-2', { kind: 'identifier' }),
]

describe('SpiderMap scene', () => {
  it('ties each column to the hub or to the opened node before it', () => {
    const scene = buildScene(buildColumns(identifiers, branch, ['id-1'], {}), ['id-1'])
    const [first, second] = scene.placed
    expect(first!.anchor).toEqual({ x: SPIDER.hub.x + SPIDER.hub.r, y: scene.hubY })
    expect(second!.anchor.x).toBe(SPIDER.columns[0].x + SPIDER.columns[0].width)
    expect(second!.anchor.y).toBe(first!.tops[0]! + SPIDER.cardHeight / 2)
  })

  it('sends the spider to the newest column, riskiest first', () => {
    const scene = buildScene(buildColumns(identifiers, branch, ['id-1'], {}), ['id-1'])
    expect(scene.patrol?.targets.map((t) => t.label)).toEqual(['b', 'a'])
    expect(scene.patrol?.from).toEqual(scene.placed[1]!.anchor)
  })

  it('places a loading column level with the opened node', () => {
    const scene = buildScene(buildColumns(identifiers, undefined, ['id-1'], {}), ['id-1'], 2)
    expect(scene.pending?.spec).toBe(SPIDER.columns[1])
    expect(scene.pending?.anchor.y).toBe(scene.placed[0]!.tops[0]! + SPIDER.cardHeight / 2)
    expect(buildScene([], [], undefined).pending).toBeUndefined()
  })
})
