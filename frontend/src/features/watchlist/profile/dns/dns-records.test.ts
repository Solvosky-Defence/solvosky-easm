import { describe, expect, it } from 'vitest'
import type { AssetProfile } from '../api'
import { dnsCounts, dnsRows, recordLine } from './dns-records'

const basic = {
  dns: {
    a: ['203.0.113.10'],
    aaaa: ['2001:db8::10'],
    cname: [],
    ns: ['ns1.bank.in', 'ns2.bank.in'],
  },
} as unknown as AssetProfile

describe('DNS records tab', () => {
  it('shows everything the last scan collected', () => {
    const profile = {
      ...basic,
      dnsRecords: {
        checkedAt: '2026-12-16T05:00:00Z',
        records: [{ type: 'MX', name: '@', value: '10 mail.bank.in', ttl: 3600 }],
      },
    } as AssetProfile
    const rows = dnsRows(profile)
    expect(rows.complete).toBe(true)
    expect(rows.records).toHaveLength(1)
    expect(rows.checkedAt).toBe('2026-12-16T05:00:00Z')
  })

  it('falls back to the basic records known so far, without TTLs', () => {
    const rows = dnsRows(basic)
    expect(rows.complete).toBe(false)
    expect(rows.records.map((r) => `${r.type} ${r.value}`)).toEqual([
      'A 203.0.113.10',
      'AAAA 2001:db8::10',
      'NS ns1.bank.in',
      'NS ns2.bank.in',
    ])
    expect(rows.records.every((r) => r.name === '@' && r.ttl === null)).toBe(true)
  })

  it('counts records, IP records, mail records and name servers', () => {
    const counts = dnsCounts([
      { type: 'A', name: '@', value: '1', ttl: 1 },
      { type: 'AAAA', name: '@', value: '2', ttl: 1 },
      { type: 'MX', name: '@', value: '3', ttl: 1 },
      { type: 'NS', name: '@', value: '4', ttl: 1 },
      { type: 'NS', name: '@', value: '5', ttl: 1 },
    ])
    expect(counts).toMatchObject({ total: 5, ip: 2, mail: 1, nameServers: 2 })
    expect(counts.byType.NS).toBe(2)
  })

  it('copies a record as a zone-file line', () => {
    expect(recordLine({ type: 'A', name: 'www', value: '203.0.113.10', ttl: 3600 })).toBe(
      'www 3600 IN A 203.0.113.10',
    )
    expect(recordLine({ type: 'NS', name: '@', value: 'ns1.bank.in', ttl: null })).toBe(
      '@ IN NS ns1.bank.in',
    )
  })
})
