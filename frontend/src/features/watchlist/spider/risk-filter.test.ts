import { describe, expect, it } from 'vitest'
import type { SpiderNode } from './api'
import { isUrgent, urgentBranch, urgentOnly } from './risk-filter'

const counts = (critical: number, high: number, low = 0) => ({
  critical,
  high,
  medium: 0,
  low,
  total: critical + high + low,
})

const node = (
  key: string,
  kind: SpiderNode['kind'],
  alerts = counts(0, 0),
  children: SpiderNode[] = [],
): SpiderNode => ({
  key,
  kind,
  label: key,
  detail: null,
  alerts,
  childrenTotal: children.length,
  children,
})

describe('Critical and High only', () => {
  it('keeps nodes with critical or high alerts at every level and recounts their children', () => {
    const asn = node('asn', 'asn')
    const urgentIp = node('ip-1', 'ip', counts(1, 0), [asn])
    const quietIp = node('ip-2', 'ip', counts(0, 0, 4))
    const host = node('www', 'subdomain', counts(0, 2), [urgentIp, quietIp])
    const quietHost = node('old', 'subdomain', counts(0, 0, 1))
    const identifier = node('id', 'identifier', counts(1, 2), [host, quietHost])

    const branch = urgentBranch(identifier)
    expect(branch.children.map((n) => n.key)).toEqual(['www'])
    expect(branch.childrenTotal).toBe(1)
    expect(branch.children[0]!.children.map((n) => n.key)).toEqual(['ip-1'])
    expect(branch.children[0]!.children[0]!.children).toEqual([asn]) // the network stays
  })

  it('keeps the server count for identifiers whose branch is not loaded yet', () => {
    const listed = { ...node('id', 'identifier', counts(0, 1)), childrenTotal: 25 }
    expect(urgentOnly([listed, node('quiet', 'identifier')])).toEqual([listed])
    expect(isUrgent(node('low', 'subdomain', counts(0, 0, 3)))).toBe(false)
  })
})
