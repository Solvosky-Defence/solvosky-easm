import { describe, expect, it } from 'vitest'
import type { WatchListSummary } from '../api'
import { sparkPoints } from './Sparkline'
import { buildKpis, deltaText } from './kpi-data'
import type { WatchListTrends } from './api'

const summary: WatchListSummary = {
  identifiers: 10,
  verified: 8,
  pending: 1,
  rejected: 1,
  subdomains: 30,
  newSubdomains: 2,
  inactiveSubdomains: 10,
  addresses: 20,
  subdomainsListed: 40,
  groups: { domains: 4, 'ip-addresses': 2, keywords: 3, bin: 1 },
  openAlerts: { critical: 1, high: 3, medium: 4, low: 2, total: 10 },
  discovery: [],
  networks: [{ name: 'Google LLC', count: 5 }],
  countries: [{ name: 'India', count: 15 }],
}

const trends: WatchListTrends = {
  days: ['2026-12-15', '2026-12-16'],
  assets: [8, 10],
  verified: [6, 8],
  groups: { domains: [3, 4], 'ip-addresses': [2, 2], keywords: [1, 3] },
  subdomains: [25, 30],
  addresses: [20, 20],
  openAlerts: [12, 10],
  urgentAlerts: [4, 4],
  newSubdomains: [3, 5],
}

describe('AssetScope cards', () => {
  it('builds eight cards with rings, details, trends and click actions', () => {
    const kpis = buildKpis(summary, trends)
    expect(kpis.map((k) => k.label)).toEqual([
      'Total assets',
      'Domains & IPs',
      'Brand & Social',
      'Identity & BIN',
      'Subdomains found',
      'Public IP addresses',
      'Open alerts',
      'Monitoring coverage',
    ])
    const [total, domains, brand, identity, subdomains, ips, alerts, coverage] = kpis
    expect(total).toMatchObject({ value: 10, percent: 80, series: [8, 10] })
    expect(domains).toMatchObject({
      value: 6,
      percent: 60,
      series: [5, 6],
      action: { kind: 'tab', group: 'domains' },
    })
    expect(brand).toMatchObject({
      value: 3,
      series: [1, 3],
      action: { kind: 'tab', group: 'app-urls' },
    })
    expect(identity).toMatchObject({ value: 1, series: [0, 0] })
    expect(subdomains).toMatchObject({ value: 30, percent: 75, ringLabel: 'live' })
    expect(ips).toMatchObject({
      percent: 75,
      ringLabel: 'located',
      action: { kind: 'tab', group: 'ip-addresses' },
    })
    expect(alerts).toMatchObject({ percent: 40, color: 'var(--critical)', action: { kind: 'map' } })
    expect(alerts?.detail).toBe('4 critical or high need attention')
    expect(coverage).toMatchObject({ display: '80%', series: [75, 80], action: { kind: 'none' } })
  })

  it('still builds the cards before the trends arrive', () => {
    expect(buildKpis(summary, undefined).every((k) => k.series.length === 0)).toBe(true)
  })

  it('describes the change over the range', () => {
    expect(deltaText([8, 10], 30)).toEqual({ text: '+2 in 30 days', direction: 'up' })
    expect(deltaText([12, 10], 7)).toEqual({ text: '−2 in 7 days', direction: 'down' })
    expect(deltaText([5, 5], 90)).toEqual({ text: 'No change in 90 days', direction: 'flat' })
    expect(deltaText([], 30).direction).toBe('flat')
  })

  it('scales sparkline points into the box', () => {
    const points = sparkPoints([0, 5, 10])
    expect(points[0]!.y).toBeGreaterThan(points[2]!.y) // higher values sit higher
    expect(sparkPoints([4, 4]).every((p) => p.y === 20)).toBe(true) // flat line in the middle
    expect(sparkPoints([])).toEqual([])
  })
})
