import { describe, expect, it } from 'vitest'
import type { WatchListSummary } from '../api'
import type { AssetProfile } from './api'
import { buildAssetKpis } from './asset-kpis'

const profile = (type: string): AssetProfile => ({
  identifier: {
    id: 'a1',
    type,
    typeName: type,
    value: 'bank.in',
    status: 'Verified',
    submittedAt: '2026-12-10T00:00:00Z',
    subdomains: 20,
    addresses: 10,
    openAlerts: { critical: 1, high: 1, medium: 2, low: 0, total: 4 },
  },
  dns: { a: [], aaaa: [], cname: [], ns: [] },
  webHosts: 7,
  scanHealth: { scansLast30Days: 1 },
  alertsByCheck: [{ moduleCode: 'surfacewatch', subModuleCode: 'open-ports', count: 3 }],
})

const org = {
  subdomains: 100,
  addresses: 40,
  openAlerts: { critical: 2, high: 2, medium: 4, low: 2, total: 10 },
} as WatchListSummary

describe('asset overview cards', () => {
  it('compares a domain with the organisation and links each card to its tab', () => {
    const kpis = buildAssetKpis(profile('domain'), undefined, org)
    expect(kpis.map((k) => [k.label, k.value, k.percent, k.tab])).toEqual([
      ['Subdomains', 20, 20, 'subdomains'],
      ['IP Addresses', 10, 25, 'addresses'],
      ['Live websites', 7, 33, 'web'],
      ['Findings', 4, 50, 'findings'],
    ])
    expect(kpis[2]!.detail).toBe('7 of 21 hosts answer on the web')
  })

  it('gives other types alert cards only', () => {
    const kpis = buildAssetKpis(profile('bin-number'), undefined, org)
    expect(kpis.map((k) => k.label)).toEqual([
      'Findings',
      'Share of all alerts',
      'Checks with alerts',
    ])
    expect(kpis[1]!.percent).toBe(40)
    expect(kpis[2]!.detail).toBe('Most: open-ports (3)')
  })

  it('works before the organisation summary arrives', () => {
    expect(buildAssetKpis(profile('domain'), undefined, undefined)[0]!.percent).toBe(0)
  })
})
