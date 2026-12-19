import { describe, expect, it } from 'vitest'
import { formatDay, readAddresses, readHostnames, readKind, readProfile } from './IpTrackingDetails'
import { moduleView } from './view-specs'

describe('IP Tracking details', () => {
  const evidence = {
    profile: {
      currentIp: '4.4.4.4',
      previousIp: '4.4.4.3',
      ipVersion: 'IPv4',
      asn: 'AS64496',
      network: 'Provider A',
      location: 'United States',
      firstSeen: '2026-08-01',
      lastChanged: '2026-12-04',
      totalIps: 3,
      edge: null,
    },
    addresses: [
      {
        ip: '4.4.4.4',
        status: 'Current',
        tone: 'good',
        firstSeen: '2026-12-04',
        sources: ['current DNS'],
      },
      { ip: '4.4.4.3', status: 'Historical', tone: 'neutral', lastSeen: '2026-12-03' },
      { ip: 42, status: 'bad row' },
      'not an object',
    ],
  }

  it('reads the profile and the address history, dropping malformed rows', () => {
    expect(readProfile(evidence)).toMatchObject({
      currentIp: '4.4.4.4',
      totalIps: 3,
      asn: 'AS64496',
    })
    const rows = readAddresses(evidence)
    expect(rows.map((r) => r.ip)).toEqual(['4.4.4.4', '4.4.4.3'])
    expect(rows[1].network).toBe('Unknown network')
  })

  it('reads the location tracking: previous location and the day it changed', () => {
    const moved = {
      profile: {
        ...evidence.profile,
        previousLocation: 'Frankfurt, Germany',
        locationChanged: '2026-12-10',
      },
    }
    expect(readProfile(moved)).toMatchObject({
      previousLocation: 'Frankfurt, Germany',
      locationChanged: '2026-12-10',
    })
    expect(readProfile(evidence)).toMatchObject({ previousLocation: null, locationChanged: null })
    expect(
      readProfile({ profile: { ...evidence.profile, previousLocation: 42 } })?.previousLocation,
    ).toBeNull()
  })

  it('has no profile before the first scan', () => {
    expect(readProfile({})).toBeNull()
    expect(readProfile({ profile: { currentIp: 7 } })).toBeNull()
    expect(readAddresses(null)).toEqual([])
  })

  it('formats calendar days and rejects anything else', () => {
    expect(formatDay('2026-12-04')).toBe('04 Dec 2026')
    expect(formatDay('2026-13-01')).toBe('—')
    expect(formatDay('<b>')).toBe('—')
    expect(formatDay(null)).toBe('—')
  })

  it('reads the host names of an IP address identifier', () => {
    const address = {
      kind: 'address',
      hostnames: [{ host: 'shop.example.com', firstSeen: '2026-01-02' }, { host: 5 }, null],
    }
    expect(readKind(address)).toBe('address')
    expect(readKind({ kind: '<script>' })).toBe('host')
    expect(readHostnames(address)).toEqual([
      { host: 'shop.example.com', firstSeen: '2026-01-02', lastSeen: null },
    ])
  })
})

describe('IP History columns', () => {
  it('shows a flag Location and a Changes column, without Severity or Status', () => {
    const view = moduleView('assetscope', 'historic-ip', undefined)
    const keys = view.table.columns.map((c) => c.key)
    expect(keys).toContain('changes')
    expect(keys).not.toContain('severity')
    expect(keys).not.toContain('status')
    expect(view.table.columns.find((c) => c.key === 'location')?.look).toBe('flag')
  })
})
