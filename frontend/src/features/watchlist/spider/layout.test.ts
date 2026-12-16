import { describe, expect, it } from 'vitest'
import type { SpiderNode } from './api'
import {
  buildColumns,
  cardDelay,
  childrenText,
  columnTitle,
  detailFacts,
  filterIdentifiers,
  kindText,
  moreText,
  nodeCaption,
  openedChain,
  PAGE_SIZE,
  rowTops,
  SPIDER,
  spiderHeight,
  togglePath,
  typeLabel,
} from './layout'

const none = { critical: 0, high: 0, medium: 0, low: 0, total: 0 }

const node = (
  key: string,
  kind: SpiderNode['kind'],
  extra: Partial<SpiderNode> = {},
): SpiderNode => ({
  key,
  kind,
  label: key,
  detail: null,
  alerts: none,
  childrenTotal: extra.children?.length ?? 0,
  children: [],
  ...extra,
})

const asn = node('asn:1', 'asn', { label: 'AS1', detail: 'Quad9 · Zurich' })
const ip = node('ip:9.9.9.9', 'ip', { detail: 'Switzerland', children: [asn] })
const host = node('host:www.bank.in', 'subdomain', { children: [ip] })
const branch = node('id-1', 'identifier', { detail: 'domain', children: [host], childrenTotal: 95 })
const identifiers = [
  node('id-1', 'identifier', { label: 'bank.in', detail: 'domain', childrenTotal: 95 }),
  node('id-2', 'identifier', { label: 'bank', detail: 'keyword' }),
]

describe('SpiderMap layout', () => {
  it('adds one column per opened level and stops where the path is not drawn', () => {
    expect(buildColumns(identifiers, branch, [], {}).map((c) => c.level)).toEqual([1])
    expect(buildColumns(identifiers, undefined, ['id-1'], {}).map((c) => c.level)).toEqual([1])

    const open = buildColumns(identifiers, branch, ['id-1', host.key, ip.key], {})
    expect(open.map((c) => c.level)).toEqual([1, 2, 3, 4])
    expect(open[1]!.hiddenOnServer).toBe(94) // 95 hosts, one sent
    expect(open[3]!.nodes[0]!.label).toBe('AS1')

    expect(
      buildColumns(identifiers, branch, ['id-1', 'host:gone'], {}).map((c) => c.level),
    ).toEqual([1, 2])
    expect(buildColumns([identifiers[1]!], branch, ['id-1'], {}).map((c) => c.level)).toEqual([1])
  })

  it('shows a page of nodes at a time and says how many more there are', () => {
    const many = Array.from({ length: PAGE_SIZE + 7 }, (_, i) => node(`n${i}`, 'identifier'))
    const [first] = buildColumns(many, undefined, [], {})
    expect(first!.nodes).toHaveLength(PAGE_SIZE)
    expect(moreText(first!)).toBe('Show 7 more of 7')
    expect(buildColumns(many, undefined, [], { 1: PAGE_SIZE * 2 })[0]!.hiddenLoaded).toBe(0)

    const hosts = buildColumns(identifiers, branch, ['id-1'], {})[1]!
    expect(moreText(hosts)).toBe('+94 more – open the asset page')
  })

  it('opens, switches and closes nodes level by level', () => {
    expect(togglePath([], 1, 'a')).toEqual(['a'])
    expect(togglePath(['a', 'h'], 1, 'b')).toEqual(['b'])
    expect(togglePath(['a', 'h'], 2, 'h')).toEqual(['a'])
    expect(togglePath(['a', 'h', 'i'], 2, 'g')).toEqual(['a', 'g'])
  })

  it('finds the opened chain and titles columns by what is in them', () => {
    const columns = buildColumns(identifiers, branch, ['id-1', host.key, ip.key, asn.key], {})
    expect(openedChain(columns, ['id-1', host.key, ip.key, asn.key]).map((n) => n.label)).toEqual([
      'bank.in',
      host.label,
      ip.label,
      'AS1',
    ])
    expect(columns.map(columnTitle)).toEqual([
      'Identifiers',
      'Hosts',
      'IP addresses',
      'Network (ASN)',
    ])
  })

  it('centres rows below the headers and keeps a minimum height', () => {
    expect(spiderHeight([])).toBe(SPIDER.minHeight)
    const tops = rowTops(2, 500)
    expect(tops[1]! - tops[0]!).toBe(SPIDER.row)
    expect(tops[0]!).toBeGreaterThanOrEqual(SPIDER.headerHeight)
  })

  it('describes nodes in plain words', () => {
    const alerted = {
      ...identifiers[0]!,
      alerts: { critical: 1, high: 2, medium: 0, low: 0, total: 3 },
    }
    expect(nodeCaption(alerted)).toBe('Domain · 1 C · 2 H')
    expect(nodeCaption(identifiers[1]!)).toBe('Keyword · No open alerts')
    expect(nodeCaption(ip)).toBe('Switzerland · No open alerts')
    expect(nodeCaption(asn)).toBe('Quad9 · Zurich')
    expect(childrenText(identifiers[0]!)).toBe('95 hosts')
    expect(childrenText(host)).toBe('1 IP')
    expect(childrenText(ip)).toBe('Network')
    expect(childrenText(identifiers[1]!)).toBe('')
    expect(typeLabel('vip-email')).toBe('VIP email')
    expect(typeLabel('new-thing')).toBe('New thing')
    expect(kindText(identifiers[0]!)).toBe('Identifier · Domain')
    expect(kindText(asn)).toBe('Network')
  })

  it('searches identifiers by name or type', () => {
    expect(filterIdentifiers(identifiers, ' KEYWORD ').map((n) => n.key)).toEqual(['id-2'])
    expect(filterIdentifiers(identifiers, '')).toHaveLength(2)
  })

  it('lists the facts of a node for the details strip', () => {
    expect(detailFacts({ ...ip, isNew: true })).toEqual([
      'Switzerland',
      'New since the last scan',
      'Opens Network',
    ])
    expect(detailFacts(identifiers[1]!)).toEqual(['Last scanned not yet'])
    expect(detailFacts({ ...identifiers[1]!, lastScannedAt: '2026-12-16T05:00:00Z' })[0]).toMatch(
      /^Last scanned .*2026.*10:30.*IST$/i,
    )
  })
})

describe('map entrance', () => {
  it('slides cards in one after another, capped for long lists', () => {
    expect(cardDelay(0)).toBe(300)
    expect(cardDelay(2)).toBe(370)
    expect(cardDelay(100)).toBe(900)
  })
})
