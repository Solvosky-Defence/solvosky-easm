import { describe, expect, it } from 'vitest'
import type { SpiderNode } from './api'
import { dwellFor, MAX_CHECKS, patrolTargets, riskWeight } from './patrol-targets'
import { SPIDER } from './layout'

const alerts = (critical: number, high: number, medium = 0, low = 0) => ({
  critical,
  high,
  medium,
  low,
  total: critical + high + medium + low,
})

const node = (key: string, a = alerts(0, 0)): SpiderNode => ({
  key,
  kind: 'subdomain',
  label: key,
  detail: null,
  alerts: a,
  childrenTotal: 0,
  children: [],
})

describe('patrol targets', () => {
  it('checks the riskiest assets first, keeping list order for ties, at most five', () => {
    const nodes = [
      node('clean-1'),
      node('high', alerts(0, 4)),
      node('critical', alerts(1, 0)),
      node('clean-2'),
      node('low', alerts(0, 0, 0, 9)),
      node('clean-3'),
      node('clean-4'),
    ]
    const tops = nodes.map((_, i) => 100 + i * 50)
    const targets = patrolTargets(nodes, tops, 500, 280)

    expect(targets).toHaveLength(MAX_CHECKS)
    expect(targets.map((t) => t.at.y - SPIDER.cardHeight / 2)).toEqual([200, 150, 300, 100, 250])
    expect(targets[0]).toMatchObject({
      at: { x: 490 },
      box: { x: 500, y: 200, width: 280, height: SPIDER.cardHeight },
      color: 'var(--critical)',
      dwell: 3,
    })
  })

  it('weighs one critical above any number of lower alerts and checks it longest', () => {
    expect(riskWeight(alerts(1, 0))).toBeGreaterThan(riskWeight(alerts(0, 999, 999, 999)))
    expect(dwellFor(alerts(1, 0))).toBeGreaterThan(dwellFor(alerts(0, 1)))
    expect(dwellFor(alerts(0, 1))).toBeGreaterThan(dwellFor(alerts(0, 0)))
  })
})
